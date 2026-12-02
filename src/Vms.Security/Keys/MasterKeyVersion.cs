namespace Vms.Security.Keys;

/// <summary>Versions of the master key; the key itself is outside.</summary>
public sealed class MasterKeyVersion
{
    public Guid Id { get; set; }

    public int VersionNo { get; set; }

    public required string StoreCode { get; set; }

    public required string StoreReference { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime? RetiredAt { get; set; }
}
