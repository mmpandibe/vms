using Vms.Security;

namespace Vms.Identity.Data;

/// <summary>Server-side sessions.</summary>
public sealed class Session
{
    public Guid Id { get; set; }

    public Guid UserId { get; set; }

    public Guid SubjectId { get; set; }

    public required byte[] TokenHash { get; set; }

    /// <summary>full, mfa (second factor still needed) or setup (a second factor must be added first).</summary>
    public required string StageCode { get; set; }

    /// <summary>When the person last proved who they are. Sensitive actions need a recent time.</summary>
    public DateTime StrongAt { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime LastSeenAt { get; set; }

    public DateTime EndsAt { get; set; }

    public string? EndReason { get; set; }

    [Pii(DataGroup.Communication)]
    public EncryptedValue? IpEnc { get; set; }
}
