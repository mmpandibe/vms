using Vms.Security;

namespace Vms.Billing.Data;

/// <summary>An invoice of a vendor for a customer, service and period. RateSource: sow, person or empty.</summary>
public sealed class Invoice
{
    public Guid Id { get; set; }

    public required string RecordKey { get; set; }

    public Guid VendorId { get; set; }

    public Guid SubjectId { get; set; }

    public Guid CustomerId { get; set; }

    public Guid BusinessUnitId { get; set; }

    public Guid PmUserId { get; set; }

    public required string ServiceCode { get; set; }

    public required string UnitCode { get; set; }

    public DateOnly PeriodFrom { get; set; }

    public DateOnly PeriodTo { get; set; }

    public int AlertDays { get; set; }

    public string? RateSource { get; set; }

    public string? CurrencyCode { get; set; }

    public string? PaymentTermCode { get; set; }

    [Pii(DataGroup.Finance)]
    public EncryptedValue? RateEnc { get; set; }

    public required string State { get; set; }

    public DateTime StateSince { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime? DueAt { get; set; }

    public Guid? ApprovedByUserId { get; set; }

    public DateTime? ApprovedAt { get; set; }

    public DateOnly? PayBy { get; set; }

    public byte[] RowVersion { get; set; } = [];
}
