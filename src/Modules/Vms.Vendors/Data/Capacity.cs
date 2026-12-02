namespace Vms.Vendors.Data;

/// <summary>How much of a service a vendor takes in a day. The row without an end is the current one.</summary>
public sealed class Capacity
{
    public Guid Id { get; set; }

    public Guid VendorServiceId { get; set; }

    public required string UnitCode { get; set; }

    public decimal UnitsPerDay { get; set; }

    public DateOnly EffectiveFrom { get; set; }

    public DateOnly? EffectiveTo { get; set; }
}
