using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Vms.Shared;

namespace Vms.Security.Keys;

internal sealed class FileVault(KeysDbContext db, IMasterKey master, MasterKeyVersions versions, TimeProvider clock) : IFileVault
{
    public async Task<(Guid KeyId, byte[] Content)> EncryptAsync(byte[] content, Guid documentId, Guid subjectId, DataGroup group, CancellationToken ct)
    {
        var code = group.ToString();
        if (await db.DestroyLogs.AnyAsync(d => d.SubjectId == subjectId && d.GroupCode == code, ct))
        {
            throw new PiiUnavailableException("The keys of this person and group were destroyed.") { KeyDestroyed = true };
        }

        var id = SequentialId.Create(clock.GetUtcNow());
        var key = RandomNumberGenerator.GetBytes(32);
        try
        {
            db.FileKeys.Add(new FileKey
            {
                Id = id,
                SubjectId = subjectId,
                GroupCode = code,
                WrappedKey = master.Wrap(key, id),
                MasterKeyVersionId = await versions.CurrentIdAsync(db, ct),
                CreatedAt = clock.GetUtcNow().UtcDateTime,
            });
            await db.SaveChangesAsync(ct);
            return (id, ValueCipher.Encrypt(key, id, content, Bind(id, documentId, subjectId, group)));
        }
        finally
        {
            CryptographicOperations.ZeroMemory(key);
        }
    }

    public async Task<byte[]> DecryptAsync(byte[] content, Guid documentId, Guid subjectId, DataGroup group, CancellationToken ct)
    {
        var id = ValueCipher.KeyId(content);
        var code = group.ToString();
        var row = await (from k in db.FileKeys.AsNoTracking()
                         join v in db.MasterKeyVersions.AsNoTracking() on k.MasterKeyVersionId equals v.Id
                         where k.Id == id && k.SubjectId == subjectId && k.GroupCode == code
                         select new { k.WrappedKey, v.VersionNo }).SingleOrDefaultAsync(ct)
            ?? throw new PiiUnavailableException("The key no longer exists.") { KeyDestroyed = true };
        var key = master.Unwrap(row.WrappedKey, id, row.VersionNo);
        try
        {
            return ValueCipher.Decrypt(key, content, Bind(id, documentId, subjectId, group));
        }
        finally
        {
            CryptographicOperations.ZeroMemory(key);
        }
    }

    public Task DestroyAsync(Guid keyId, CancellationToken ct) => db.FileKeys.Where(k => k.Id == keyId).ExecuteDeleteAsync(ct);

    private static byte[] Bind(Guid keyId, Guid documentId, Guid subjectId, DataGroup group) =>
        ValueCipher.Bind(keyId, "documents.Document", "Content", documentId.ToString("N"), subjectId.ToString("N"), group.ToString());
}
