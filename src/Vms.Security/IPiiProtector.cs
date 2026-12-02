namespace Vms.Security;

/// <summary>Encrypts and opens PII. Callers check permissions and write the audit entry first.</summary>
public interface IPiiProtector
{
    Task<EncryptedValue> ProtectAsync(string value, PiiLocation location, CancellationToken ct);

    Task<string> UnprotectAsync(EncryptedValue value, PiiLocation location, CancellationToken ct);
}
