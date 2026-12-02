using Vms.Security;

namespace Vms.Vendors.Data;

/// <summary>A registration that is not sent yet. Removed after 90 days without activity.</summary>
public sealed class RegistrationDraft
{
    public Guid Id { get; set; }

    public Guid UserId { get; set; }

    public Guid SubjectId { get; set; }

    /// <summary>resume, review or submit.</summary>
    public required string StepCode { get; set; }

    [Pii(DataGroup.Profile)]
    public required EncryptedValue DraftEnc { get; set; }

    /// <summary>PAN, masked Aadhaar and GSTIN, under another key than the rest.</summary>
    [Pii(DataGroup.IdentityDocuments)]
    public EncryptedValue? TaxEnc { get; set; }

    public DateTime UpdatedAt { get; set; }

    public DateTime ExpiresAt { get; set; }

    public byte[] RowVersion { get; set; } = [];
}
