using Vms.Security;

namespace Vms.Integration.Data;

/// <summary>A connected system. After a renewal the old secret stays valid for some days.</summary>
public sealed class Client
{
    public Guid Id { get; set; }

    public required string Name { get; set; }

    public required string KeyId { get; set; }

    public Guid SubjectId { get; set; }

    [Pii(DataGroup.Communication)]
    public required EncryptedValue SecretEnc { get; set; }

    [Pii(DataGroup.Communication)]
    public EncryptedValue? OldSecretEnc { get; set; }

    public DateTime? OldSecretUntil { get; set; }

    public required string AllowedOperations { get; set; }

    /// <summary>An unknown service: refuse, or manual for a person.</summary>
    public required string UnknownServiceCode { get; set; }

    public int RatePerMinute { get; set; }

    public string? EventUrl { get; set; }

    public required string State { get; set; }

    public DateTime CreatedAt { get; set; }

    public byte[] RowVersion { get; set; } = [];
}
