namespace Vms.Contracts;

public sealed record VendorHeader(Guid VendorId, Guid SubjectId, string Kind, string Country, string Name, string Address);

public interface IVendorProfiles
{
    /// <summary>The registered vendor of this account, or null before the registration is sent.</summary>
    Task<VendorHeader?> OfUserAsync(Guid userId, CancellationToken ct);
}
