using Microsoft.EntityFrameworkCore;
using Vms.Contracts;
using Vms.Documents.Data;
using Vms.Security;
using Vms.Security.Data;
using Vms.Security.Keys;
using Vms.Shared;

namespace Vms.Documents.Application;

internal sealed class DocumentStore(DocumentsDbContext db, DbSession session, IPiiProtector pii, IFileVault vault, IFingerprints fingerprints, IAuditLog audit, IMalwareScanner scanner, FileStore files, IEnumerable<ITextReader> readers, TimeProvider clock) : IDocuments
{
    private const int Megabyte = 1024 * 1024;

    /// <summary>What may be uploaded, how large, and whose key group protects it.</summary>
    private static readonly Dictionary<string, Rule> Rules = new()
    {
        [DocumentKind.Resume] = new(10 * Megabyte, DataGroup.Profile, [FileTypes.Pdf, FileTypes.Docx]),
        [DocumentKind.Photo] = new(2 * Megabyte, DataGroup.Profile, [FileTypes.Jpeg, FileTypes.Png]),
        [DocumentKind.PanPhoto] = new(2 * Megabyte, DataGroup.IdentityDocuments, [FileTypes.Jpeg, FileTypes.Png]),
        [DocumentKind.Signature] = new(Megabyte / 4, DataGroup.Contracts, [FileTypes.Png]),
        [DocumentKind.TestFile] = new(10 * Megabyte, DataGroup.Communication, [FileTypes.Pdf, FileTypes.Docx, FileTypes.Xlsx]),
        [DocumentKind.TestResult] = new(10 * Megabyte, DataGroup.Communication, [FileTypes.Pdf, FileTypes.Docx, FileTypes.Xlsx]),
        [DocumentKind.Corrections] = new(5 * Megabyte, DataGroup.Communication, [FileTypes.Xlsx]),
        [DocumentKind.JobFile] = new(100 * Megabyte, DataGroup.Communication, [FileTypes.Pdf, FileTypes.Docx, FileTypes.Xlsx, FileTypes.Pptx, FileTypes.Xml, FileTypes.Tex, FileTypes.Epub, FileTypes.Zip, FileTypes.Jpeg, FileTypes.Png]),
        [DocumentKind.Nda] = new(Megabyte, DataGroup.Contracts, []),
        [DocumentKind.Msa] = new(Megabyte, DataGroup.Contracts, []),
        [DocumentKind.Sow] = new(Megabyte, DataGroup.Contracts, []),
    };

    private const int MaxTextLength = 60_000;
    private static readonly TimeSpan ReadLimit = TimeSpan.FromSeconds(20);
    private static readonly SemaphoreSlim Busy = new(4);
    private static readonly SemaphoreSlim Reading = new(2);

    public async Task<SavedDocument> SaveAsync(NewDocument document, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (!Rules.TryGetValue(document.Kind, out var rule) || rule.Types.Count == 0)
        {
            throw new ArgumentException("Unknown kind of document.", nameof(document));
        }

        var name = CleanName(document.FileName);
        if (name is null)
        {
            return new SavedDocument(null, "file-name");
        }

        if (document.Content.Length == 0)
        {
            return new SavedDocument(null, "file-empty");
        }

        if (document.Content.Length > rule.MaxBytes)
        {
            return new SavedDocument(null, "file-too-large");
        }

        await Busy.WaitAsync(ct);
        try
        {
            if ((document.Kind == DocumentKind.JobFile ? FileTypes.FindJobFile(name, document.Content) : FileTypes.Find(name, document.Content)) is not { } type || !rule.Types.Contains(type))
            {
                return new SavedDocument(null, "file-type");
            }

            var scan = Scan(type, document.Content);
            if (scan != ScanResult.Clean)
            {
                await session.RunAsync(
                    t => audit.WriteAsync(new AuditEvent("document.blocked", document.OwnerRecordType, document.OwnerRecordId) { ActorUserId = document.UserId, Purpose = document.Kind, Result = scan == ScanResult.Unsafe ? "unsafe" : "no-scanner" }, t),
                    ct);
                return new SavedDocument(null, scan == ScanResult.Unsafe ? "file-unsafe" : "scan-unavailable");
            }

            if (type is FileTypes.Jpeg or FileTypes.Png && document.Kind != DocumentKind.JobFile)
            {
                if (Pictures.Clean(document.Content) is not { } clean)
                {
                    return new SavedDocument(null, "file-type");
                }

                document = document with { Content = clean };
            }

            return new SavedDocument(await StoreAsync(document, name, type, rule.Group, ct), null);
        }
        finally
        {
            Busy.Release();
        }
    }

    public Task<Guid> SaveTextAsync(NewDocument document, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(document);
        return StoreAsync(document, CleanName(document.FileName)!, FileTypes.Text, Rules[document.Kind].Group, ct);
    }

    public async Task MoveAsync(Guid id, Guid subjectId, string ownerRecordType, Guid ownerRecordId, CancellationToken ct)
    {
        await session.JoinAsync(db, ct);
        await db.Documents.Where(d => d.Id == id && d.SubjectId == subjectId)
            .ExecuteUpdateAsync(u => u.SetProperty(d => d.OwnerRecordType, ownerRecordType).SetProperty(d => d.OwnerRecordId, ownerRecordId), ct);
    }

    public async Task<IReadOnlyList<(string Kind, Guid Id)>> ListAsync(string ownerRecordType, Guid ownerRecordId, CancellationToken ct) =>
        [.. (await db.Documents.AsNoTracking().Where(d => d.OwnerRecordType == ownerRecordType && d.OwnerRecordId == ownerRecordId).OrderBy(d => d.CreatedAt).Select(d => new { d.Kind, d.Id }).ToListAsync(ct)).Select(d => (d.Kind, d.Id))];

    public async Task<DocumentInfo?> FindAsync(Guid id, Guid subjectId, CancellationToken ct)
    {
        var d = await db.Documents.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id && x.SubjectId == subjectId, ct);
        return d is null ? null : new DocumentInfo(d.Id, await pii.UnprotectAsync(d.FileNameEnc, NamePlace(d.Id, d.SubjectId), ct), d.ContentType, d.SizeBytes);
    }

    public async Task<byte[]?> OpenAsync(Guid id, Guid subjectId, Guid userId, string purpose, CancellationToken ct)
    {
        var d = await db.Documents.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id && x.SubjectId == subjectId, ct);
        if (d is null || await files.ReadAsync(d.StorageName, ct) is not { } content)
        {
            return null;
        }

        await session.RunAsync(t => audit.WriteAsync(new AuditEvent("document.open", "documents.Document", id) { ActorUserId = userId, FieldGroups = d.GroupCode, Purpose = purpose }, t), ct);
        return await vault.DecryptAsync(content, d.Id, d.SubjectId, Enum.Parse<DataGroup>(d.GroupCode), ct);
    }

    public async Task<string?> TextAsync(Guid id, Guid subjectId, Guid userId, string purpose, CancellationToken ct)
    {
        var type = await db.Documents.AsNoTracking().Where(x => x.Id == id && x.SubjectId == subjectId).Select(x => x.ContentType).SingleOrDefaultAsync(ct);
        var reader = readers.SingleOrDefault(r => r.ContentType == type);
        if (reader is null || await OpenAsync(id, subjectId, userId, purpose, ct) is not { } content)
        {
            return null;
        }

        // A damaged file may take very long. Its turn ends only when the work really ends.
        if (!await Reading.WaitAsync(ReadLimit, ct))
        {
            return null;
        }

        var work = Task.Run(
            () =>
            {
                try
                {
                    return reader.Read(content, MaxTextLength);
                }
                finally
                {
                    Reading.Release();
                }
            },
            CancellationToken.None);
        try
        {
            var text = await work.WaitAsync(ReadLimit, ct);
            return string.IsNullOrWhiteSpace(text) ? null : text;
        }
        catch (TimeoutException)
        {
            return null;
        }
    }

    public async Task RemoveAsync(Guid id, Guid subjectId, Guid userId, CancellationToken ct)
    {
        Document? d = null;
        await session.RunAsync(
            async token =>
            {
                await session.JoinAsync(db, token);
                d = await db.Documents.SingleOrDefaultAsync(x => x.Id == id && x.SubjectId == subjectId, token);
                if (d is not null)
                {
                    db.Documents.Remove(d);
                    await db.SaveChangesAsync(token);
                    await audit.WriteAsync(new AuditEvent("document.remove", "documents.Document", id) { ActorUserId = userId, FieldGroups = d.GroupCode }, token);
                }
            },
            ct);
        if (d is not null)
        {
            // Without its key the file is unreadable, even if removing the file itself failed.
            await vault.DestroyAsync(d.FileKeyId, CancellationToken.None);
            files.Remove(d.StorageName);
        }
    }

    internal static string? CleanName(string? fileName)
    {
        var name = Path.GetFileName((fileName ?? string.Empty).Replace('\\', '/').Trim());
        name = string.Concat(name.Where(c => !char.IsControl(c) && !"<>:\"|?*".Contains(c, StringComparison.Ordinal) && char.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.Format));
        return name.Length is 0 or > 200 || name.StartsWith('.') ? null : name;
    }

    private static PiiLocation NamePlace(Guid id, Guid subject) => new("documents.Document", "FileNameEnc", id, subject, DataGroup.Profile);

    private ScanResult Scan(string type, byte[] content)
    {
        var result = scanner.Scan(content);
        if (result == ScanResult.Clean && FileTypes.IsArchive(type))
        {
            // A scanner may not look inside the archive, so each part is scanned as well.
            foreach (var part in FileTypes.Parts(content)!.Values.Where(p => p.Length > 0))
            {
                result = scanner.Scan(part);
                if (result != ScanResult.Clean)
                {
                    break;
                }
            }
        }

        return result;
    }

    private async Task<Guid> StoreAsync(NewDocument n, string name, string type, DataGroup group, CancellationToken ct)
    {
        var id = SequentialId.Create(clock.GetUtcNow());
        var storage = Guid.NewGuid();
        var (keyId, encrypted) = await vault.EncryptAsync(n.Content, id, n.SubjectId, group, ct);
        try
        {
            await files.WriteAsync(storage, encrypted, ct);
            await session.RunAsync(
                async token =>
                {
                    await session.JoinAsync(db, token);
                    db.Documents.Add(new Document
                    {
                        Id = id,
                        SubjectId = n.SubjectId,
                        OwnerRecordType = n.OwnerRecordType,
                        OwnerRecordId = n.OwnerRecordId,
                        Kind = n.Kind,
                        GroupCode = group.ToString(),
                        StorageName = storage,
                        FileNameEnc = await pii.ProtectAsync(name, NamePlace(id, n.SubjectId), token),
                        ContentType = type,
                        SizeBytes = n.Content.Length,
                        ContentMac = await fingerprints.ComputeRawAsync(FingerprintField.File, n.Content, token),
                        ScanState = "Clean",
                        ScannedAt = clock.GetUtcNow().UtcDateTime,
                        FileKeyId = keyId,
                        UploadedByUserId = n.UserId,
                        CreatedAt = clock.GetUtcNow().UtcDateTime,
                    });
                    await db.SaveChangesAsync(token);
                    await audit.WriteAsync(new AuditEvent("document.upload", "documents.Document", id) { ActorUserId = n.UserId, FieldGroups = group.ToString(), Purpose = n.Kind }, token);
                },
                ct);
            return id;
        }
        catch
        {
            await vault.DestroyAsync(keyId, CancellationToken.None);
            files.Remove(storage);
            throw;
        }
    }

    private sealed record Rule(int MaxBytes, DataGroup Group, IReadOnlyCollection<string> Types);
}
