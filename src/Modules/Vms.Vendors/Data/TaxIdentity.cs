using Vms.Security;

namespace Vms.Vendors.Data;

/// <summary>Tax details. Of Aadhaar only the masked form exists anywhere.</summary>
public sealed class TaxIdentity
{
    public Guid VendorId { get; set; }

    public Guid SubjectId { get; set; }

    [Pii(DataGroup.IdentityDocuments)]
    public EncryptedValue? PanEnc { get; set; }

    public byte[]? PanFp { get; set; }

    public string? PanTypeCode { get; set; }

    public Guid? PanDocumentId { get; set; }

    [Pii(DataGroup.IdentityDocuments)]
    public EncryptedValue? AadhaarMaskedEnc { get; set; }

    [Pii(DataGroup.IdentityDocuments)]
    public EncryptedValue? GstinEnc { get; set; }

    public Guid? VerifiedByUserId { get; set; }

    public DateTime? VerifiedAt { get; set; }
}
