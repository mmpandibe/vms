namespace Vms.Contracts;

public static class DocumentKind
{
    public const string Resume = "resume";
    public const string Photo = "photo";
    public const string PanPhoto = "pan-photo";
    public const string Signature = "signature";
    public const string TestFile = "test-file";
    public const string TestResult = "test-result";
    public const string Corrections = "corrections";

    /// <summary>A file of a job. More types are allowed, and the content stays as it is.</summary>
    public const string JobFile = "job-file";

    /// <summary>A signed agreement that VMS itself writes.</summary>
    public const string Nda = "nda";
    public const string Msa = "msa";
    public const string Sow = "sow";
}

public sealed record NewDocument(string OwnerRecordType, Guid OwnerRecordId, Guid SubjectId, string Kind, string FileName, byte[] Content, Guid UserId);

public sealed record SavedDocument(Guid? Id, string? Problem);

public sealed record DocumentInfo(Guid Id, string FileName, string ContentType, long SizeBytes);

/// <summary>Files of people: checked, scanned, encrypted and served only to those who may see them. The caller checks who that is.</summary>
public interface IDocuments
{
    /// <summary>Problems: file-empty, file-too-large, file-type, file-name, file-unsafe, scan-unavailable.</summary>
    Task<SavedDocument> SaveAsync(NewDocument document, CancellationToken ct);

    /// <summary>For texts that VMS itself writes, such as a signed agreement.</summary>
    Task<Guid> SaveTextAsync(NewDocument document, CancellationToken ct);

    /// <summary>Gives the file to another record of the same person, in the running transaction.</summary>
    Task MoveAsync(Guid id, Guid subjectId, string ownerRecordType, Guid ownerRecordId, CancellationToken ct);

    Task<IReadOnlyList<(string Kind, Guid Id)>> ListAsync(string ownerRecordType, Guid ownerRecordId, CancellationToken ct);

    Task<DocumentInfo?> FindAsync(Guid id, Guid subjectId, CancellationToken ct);

    Task<byte[]?> OpenAsync(Guid id, Guid subjectId, Guid userId, string purpose, CancellationToken ct);

    /// <summary>The plain text, or null when it cannot be read.</summary>
    Task<string?> TextAsync(Guid id, Guid subjectId, Guid userId, string purpose, CancellationToken ct);

    Task RemoveAsync(Guid id, Guid subjectId, Guid userId, CancellationToken ct);
}
