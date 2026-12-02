namespace Vms.Contracts;

/// <summary>A file that a vendor sent back. IsLate: one of its results was late. IsChecked: it was drawn for a quality check.</summary>
public sealed record WorkedFile(Guid JobId, Guid VendorId, Guid CustomerId, string Service, byte Level, DateTime SentAt, bool IsLate, bool IsChecked);

/// <summary>Agreed: the amount of the job. Final: what counts for the invoice.</summary>
public sealed record CompletedJob(Guid JobId, Guid VendorId, Guid TitleId, string Service, decimal Agreed, decimal Final, string Unit, DateTime CompletedAt);

public interface IWorkFacts
{
    Task<IReadOnlyList<CompletedJob>> CompletedAsync(DateTime since, DateTime until, CancellationToken ct);

    /// <summary>Jobs of a service that were given to a vendor in this time.</summary>
    Task<IReadOnlyList<Guid>> AllocatedAsync(string service, DateTime since, DateTime until, CancellationToken ct);

    /// <summary>Files whose last result was sent from this time on.</summary>
    Task<IReadOnlyList<WorkedFile>> FilesAsync(IReadOnlyCollection<Guid> vendors, DateTime from, CancellationToken ct);
}
