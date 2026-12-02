namespace Vms.Security.Keys;

/// <summary>Locked keys for exact search.</summary>
public sealed class FingerprintKey
{
    public Guid Id { get; set; }

    public required string FieldType { get; set; }

    public int VersionNo { get; set; }

    public required byte[] WrappedKey { get; set; }

    public Guid MasterKeyVersionId { get; set; }

    public DateTime CreatedAt { get; set; }
}
