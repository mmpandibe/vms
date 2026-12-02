using Vms.Security;

namespace Vms.Vendors.Data;

/// <summary>A contact person of a company, with an own subject and own keys.</summary>
public sealed class Contact
{
    public Guid Id { get; set; }

    public Guid VendorId { get; set; }

    public Guid SubjectId { get; set; }

    /// <summary>primary or secondary.</summary>
    public required string PositionCode { get; set; }

    [Pii(DataGroup.Profile)]
    public required EncryptedValue NameEnc { get; set; }

    [Pii(DataGroup.Profile)]
    public required EncryptedValue EmailEnc { get; set; }

    public required byte[] EmailFp { get; set; }

    [Pii(DataGroup.Profile)]
    public required EncryptedValue MobileEnc { get; set; }
}
