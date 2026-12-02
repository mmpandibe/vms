namespace Vms.Security.Keys;

public enum FingerprintField
{
    Email = 1,
    Phone = 2,
    Pan = 3,
    AuditChain = 4,
    OneTimeCode = 5,
    File = 6,
}

/// <summary>Keyed fingerprints for exact search. Equal values give equal fingerprints.</summary>
public interface IFingerprints
{
    Task<byte[]> ComputeAsync(FingerprintField field, string value, CancellationToken ct);

    /// <summary>For the audit log: a keyed hash of bytes that are already in a fixed form.</summary>
    Task<byte[]> ComputeRawAsync(FingerprintField field, byte[] value, CancellationToken ct);
}
