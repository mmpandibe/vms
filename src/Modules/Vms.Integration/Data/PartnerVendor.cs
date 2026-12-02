namespace Vms.Integration.Data;

/// <summary>The code under which a connected system knows a vendor.</summary>
public sealed class PartnerVendor
{
    public Guid Id { get; set; }

    public Guid ClientId { get; set; }

    public Guid VendorId { get; set; }

    public required string PartnerCode { get; set; }
}
