namespace Vms.Contracts;

/// <summary>A job from another system. ByPartner: the other system allocates (INT-06). ServiceKnown: false sends it to a person.</summary>
public sealed record ExternalJob(Guid ClientId, string ExternalId, Guid TitleId, string Service, bool ServiceKnown, string Article, int? Complexity, decimal Units, string Unit, DateOnly Due, string Priority, bool ByPartner);

public sealed record ExternalStatus(string Key, string State, Guid? VendorId, DateOnly Due, DateTime ChangedAt);

/// <summary>Jobs for the module of external systems. Problems are codes.</summary>
public interface IJobGateway
{
    Task<(string? Key, string? Problem)> CreateAsync(ExternalJob job, CancellationToken ct);

    /// <summary>Last: all files are here, so the job is allocated.</summary>
    Task<string?> AddFileAsync(Guid clientId, string externalId, string fileName, byte[] content, bool last, CancellationToken ct);

    /// <summary>Records what the other system decided.</summary>
    Task<string?> AllocatedAsync(Guid clientId, string externalId, Guid vendorId, CancellationToken ct);

    Task<string?> CompletedAsync(Guid clientId, string externalId, CancellationToken ct);

    Task<string?> WithdrawnAsync(Guid clientId, string externalId, string reason, CancellationToken ct);

    Task<ExternalStatus?> FindAsync(Guid clientId, string externalId, CancellationToken ct);
}

public sealed record JobEvent(Guid ClientId, string ExternalId, string Key, string State, Guid? VendorId);

public interface IJobEvents
{
    /// <summary>Keeps an event for the other system in the running transaction. Types: job.assigned, job.reassigned, job.submitted, job.qc-passed, job.completed, job.withdrawn.</summary>
    Task PublishAsync(string type, JobEvent e, CancellationToken ct);
}
