using Vms.Security;

namespace Vms.Vendors.Data;

/// <summary>An invitation to register, on the invited or the direct route.</summary>
public sealed class Invitation
{
    public Guid Id { get; set; }

    public Guid SubjectId { get; set; }

    public required string Route { get; set; }

    public required string VendorKind { get; set; }

    [Pii(DataGroup.Profile)]
    public required EncryptedValue NameEnc { get; set; }

    [Pii(DataGroup.Profile)]
    public required EncryptedValue EmailEnc { get; set; }

    public required byte[] EmailFp { get; set; }

    public Guid InviterUserId { get; set; }

    public required byte[] TokenHash { get; set; }

    public required string ServiceCode { get; set; }

    public Guid BusinessUnitId { get; set; }

    public bool IsShortForm { get; set; }

    public bool NeedsContract { get; set; }

    public bool NeedsBank { get; set; }

    /// <summary>Sent, Accepted, Declined, Cancelled or Used. Expired follows from the time.</summary>
    public required string State { get; set; }

    public DateTime SentAt { get; set; }

    public DateTime ExpiresAt { get; set; }

    public DateTime? RespondedAt { get; set; }
}
