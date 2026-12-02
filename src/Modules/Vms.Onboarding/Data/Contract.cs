using Vms.Security;

namespace Vms.Onboarding.Data;

/// <summary>An NDA or MSA of a vendor, or the SOW of one service. States: Proposed, Sent, Returned, Signed, Cancelled.</summary>
public sealed class Contract
{
    public Guid Id { get; set; }

    public Guid VendorId { get; set; }

    public Guid SubjectId { get; set; }

    public required string Kind { get; set; }

    public required string TemplateVersion { get; set; }

    /// <summary>Set for a SOW.</summary>
    public Guid? ApplicationId { get; set; }

    public Guid? ProposedByUserId { get; set; }

    public Guid? SentByUserId { get; set; }

    public DateTime? SentAt { get; set; }

    public Guid? DocumentId { get; set; }

    public required string State { get; set; }

    public DateTime? SignedAt { get; set; }

    [Pii(DataGroup.Contracts)]
    public EncryptedValue? SignerIpEnc { get; set; }

    public Guid? SignatureDocumentId { get; set; }

    public DateOnly? ValidFrom { get; set; }

    public DateOnly? ValidTo { get; set; }
}
