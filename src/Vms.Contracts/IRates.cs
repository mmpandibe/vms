namespace Vms.Contracts;

public sealed record VendorRate(string Unit, decimal Rate, string Currency, string PaymentTerm);

public interface IRates
{
    /// <summary>The rate of the signed SOW of this vendor and service, or null.</summary>
    Task<VendorRate?> OfAsync(Guid vendorId, string service, CancellationToken ct);
}
