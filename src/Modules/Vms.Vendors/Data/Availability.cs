namespace Vms.Vendors.Data;

/// <summary>Days a vendor is away. The reason is a code from a short list, never text.</summary>
public sealed class Availability
{
    public Guid Id { get; set; }

    public Guid VendorId { get; set; }

    public DateOnly FromDate { get; set; }

    public DateOnly ToDate { get; set; }

    public string? ReasonCode { get; set; }
}
