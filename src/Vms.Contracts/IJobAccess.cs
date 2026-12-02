namespace Vms.Contracts;

/// <summary>A job for other modules. WasSent: its present vendor sent a result for it.</summary>
public sealed record JobHeader(Guid JobId, string Key, string Article, string Service, string Title, string Customer, Guid CustomerId, Guid UnitId, Guid PmUserId, Guid? VendorId, bool WasSent, bool MayManage);

/// <summary>Jobs, already cut to what the reader may see.</summary>
public interface IJobAccess
{
    Task<JobHeader?> HeaderAsync(Guid reader, string key, CancellationToken ct);

    Task<IReadOnlyDictionary<Guid, JobHeader>> OfAsync(Guid reader, IReadOnlyCollection<Guid> jobIds, CancellationToken ct);

    /// <summary>For work that has no reader, such as the list of a vendor.</summary>
    Task<IReadOnlyDictionary<Guid, JobHeader>> AllAsync(IReadOnlyCollection<Guid> jobIds, CancellationToken ct);
}
