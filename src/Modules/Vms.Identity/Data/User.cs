using Vms.Security;

namespace Vms.Identity.Data;

/// <summary>One sign-in account.</summary>
public sealed class User
{
    public Guid Id { get; set; }

    public Guid SubjectId { get; set; }

    /// <summary>Vendor or staff.</summary>
    public required string UserType { get; set; }

    public required string State { get; set; }

    [Pii(DataGroup.Profile)]
    public required EncryptedValue EmailEnc { get; set; }

    public required byte[] EmailFp { get; set; }

    /// <summary>What the person gave at sign-up, until the vendor record takes it over in Stage 7.</summary>
    [Pii(DataGroup.Profile)]
    public EncryptedValue? SignUpDetailsEnc { get; set; }

    /// <summary>hashed, never encrypted or shown.</summary>
    public required string PasswordHash { get; set; }

    public required string SecurityStamp { get; set; }

    public bool IsMfaRequired { get; set; }

    public int FailedCount { get; set; }

    public DateTime? LockedUntil { get; set; }

    public DateTime? LastSignInAt { get; set; }

    public DateTime CreatedAt { get; set; }

    public byte[] RowVersion { get; set; } = [];
}
