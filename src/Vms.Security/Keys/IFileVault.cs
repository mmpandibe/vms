namespace Vms.Security.Keys;

/// <summary>Encrypts files, each with its own key. Destroying a person's keys also destroys these.</summary>
public interface IFileVault
{
    Task<(Guid KeyId, byte[] Content)> EncryptAsync(byte[] content, Guid documentId, Guid subjectId, DataGroup group, CancellationToken ct);

    Task<byte[]> DecryptAsync(byte[] content, Guid documentId, Guid subjectId, DataGroup group, CancellationToken ct);

    Task DestroyAsync(Guid keyId, CancellationToken ct);
}
