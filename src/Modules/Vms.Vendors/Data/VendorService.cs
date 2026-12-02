namespace Vms.Vendors.Data;

/// <summary>A service the vendor offers.</summary>
public sealed class VendorService
{
    public Guid Id { get; set; }

    public Guid VendorId { get; set; }

    public required string ServiceCode { get; set; }

    public required string State { get; set; }
}
