using Vms.Security;

namespace Vms.Vendors.Data;

/// <summary>Platforms, specializations, languages and style manuals. OTHER comes with its text.</summary>
public sealed class VendorSkill
{
    public Guid Id { get; set; }

    public Guid VendorId { get; set; }

    public Guid SubjectId { get; set; }

    public required string ListCode { get; set; }

    public required string ItemCode { get; set; }

    [Pii(DataGroup.Profile)]
    public EncryptedValue? OtherTextEnc { get; set; }
}
