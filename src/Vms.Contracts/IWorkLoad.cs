namespace Vms.Contracts;

public interface IWorkLoad
{
    /// <summary>Vendors and services with a job that is not done.</summary>
    Task<IReadOnlySet<(Guid VendorId, string Service)>> WorkingAsync(IReadOnlyCollection<Guid> vendorIds, CancellationToken ct);
}
