using Vms.Security;

namespace Vms.Vendors.Data;

/// <summary>Bank details. States: Waiting (Finance checks), Active, Rejected, Replaced.</summary>
public sealed class BankAccount
{
    public Guid Id { get; set; }

    public Guid VendorId { get; set; }

    public Guid SubjectId { get; set; }

    [Pii(DataGroup.Finance)]
    public required EncryptedValue HolderNameEnc { get; set; }

    [Pii(DataGroup.Finance)]
    public EncryptedValue? BankNameEnc { get; set; }

    [Pii(DataGroup.Finance)]
    public EncryptedValue? AccountNoEnc { get; set; }

    [Pii(DataGroup.Finance)]
    public EncryptedValue? IfscEnc { get; set; }

    [Pii(DataGroup.Finance)]
    public EncryptedValue? IbanEnc { get; set; }

    [Pii(DataGroup.Finance)]
    public EncryptedValue? SwiftBicEnc { get; set; }

    [Pii(DataGroup.Finance)]
    public EncryptedValue? RoutingNoEnc { get; set; }

    [Pii(DataGroup.Finance)]
    public EncryptedValue? AbaNoEnc { get; set; }

    [Pii(DataGroup.Finance)]
    public EncryptedValue? SortCodeEnc { get; set; }

    public required string CurrencyCode { get; set; }

    public required string State { get; set; }

    public Guid RequestedByUserId { get; set; }

    public DateTime RequestedAt { get; set; }

    public Guid? ApprovedByUserId { get; set; }

    public DateTime? DecidedAt { get; set; }

    [Pii(DataGroup.Finance)]
    public EncryptedValue? ReasonEnc { get; set; }

    public DateTime? EffectiveFrom { get; set; }

    public DateTime? EffectiveTo { get; set; }
}
