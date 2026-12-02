namespace Vms.Catalog.Data;

/// <summary>Where a vendor may be used (ALC-09).</summary>
public sealed class VendorCustomerScope
{
    public Guid Id { get; set; }

    public Guid VendorId { get; set; }

    public Guid CustomerId { get; set; }

    public required string ServiceCode { get; set; }

    public Guid AddedByUserId { get; set; }

    public DateTime AddedAt { get; set; }
}
