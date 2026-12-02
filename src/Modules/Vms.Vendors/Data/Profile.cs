using Vms.Security;

namespace Vms.Vendors.Data;

/// <summary>Personal or company details.</summary>
public sealed class Profile
{
    public Guid VendorId { get; set; }

    public Guid SubjectId { get; set; }

    [Pii(DataGroup.Profile)]
    public EncryptedValue? FirstNameEnc { get; set; }

    [Pii(DataGroup.Profile)]
    public EncryptedValue? MiddleNameEnc { get; set; }

    [Pii(DataGroup.Profile)]
    public EncryptedValue? LastNameEnc { get; set; }

    [Pii(DataGroup.Profile)]
    public EncryptedValue? CompanyNameEnc { get; set; }

    [Pii(DataGroup.Profile)]
    public EncryptedValue? WebsiteEnc { get; set; }

    [Pii(DataGroup.Profile)]
    public EncryptedValue? AlternateEmailEnc { get; set; }

    [Pii(DataGroup.Profile)]
    public EncryptedValue? MobileEnc { get; set; }

    public byte[]? MobileFp { get; set; }

    [Pii(DataGroup.Profile)]
    public EncryptedValue? AddressEnc { get; set; }

    [Pii(DataGroup.Profile)]
    public EncryptedValue? StateEnc { get; set; }

    [Pii(DataGroup.Profile)]
    public EncryptedValue? CityEnc { get; set; }

    [Pii(DataGroup.Profile)]
    public EncryptedValue? PinCodeEnc { get; set; }

    [Pii(DataGroup.Profile)]
    public EncryptedValue? BirthDateEnc { get; set; }

    [Pii(DataGroup.Profile)]
    public EncryptedValue? GenderEnc { get; set; }

    [Pii(DataGroup.Profile)]
    public EncryptedValue? GenderSelfEnc { get; set; }

    public Guid? PhotoDocumentId { get; set; }

    [Pii(DataGroup.Profile)]
    public EncryptedValue? TeamsIdEnc { get; set; }

    [Pii(DataGroup.Profile)]
    public EncryptedValue? EducationEnc { get; set; }

    [Pii(DataGroup.Profile)]
    public EncryptedValue? SummaryEnc { get; set; }

    [Pii(DataGroup.Profile)]
    public EncryptedValue? AdditionalInfoEnc { get; set; }

    public DateTime UpdatedAt { get; set; }

    public byte[] RowVersion { get; set; } = [];
}
