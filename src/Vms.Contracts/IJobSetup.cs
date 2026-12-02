namespace Vms.Contracts;

/// <summary>A title with what a job needs to know. IsOpen: title and customer take new files.</summary>
public sealed record JobTitle(Guid Id, string Code, string Name, Guid CustomerId, string Customer, Guid UnitId, byte Complexity, Guid PmUserId, Guid? AccountManagerUserId, bool IsOpen, string? ThresholdUnit, decimal? ThresholdValue);

/// <summary>The current rule. Vendors are in the order of the rule.</summary>
public sealed record JobRule(Guid Id, int Version, string Mode, string Pool, string Method, IReadOnlyList<Guid> Vendors, string Qc, int? QcEvery);

/// <summary>Pattern: {code} stands for the article, * for any text. Types are extensions without a dot.</summary>
public sealed record ResultRule(string Pattern, IReadOnlyList<string> Types, long MaxBytes);

public interface IJobSetup
{
    /// <summary>All titles, or those of these units.</summary>
    Task<IReadOnlyList<JobTitle>> TitlesAsync(IReadOnlyCollection<Guid>? units, CancellationToken ct);

    Task<JobTitle?> TitleAsync(Guid titleId, CancellationToken ct);

    Task<JobTitle?> TitleByCodeAsync(string customerCode, string titleCode, CancellationToken ct);

    Task<IReadOnlyList<(Guid Id, string Name)>> CustomersAsync(CancellationToken ct);

    /// <summary>The invoice cycle and the days of warning of each title.</summary>
    Task<IReadOnlyDictionary<Guid, (string Cycle, int AlertDays)>> CyclesAsync(CancellationToken ct);

    Task<IReadOnlyList<(Guid Id, string Name, Guid UnitId)>> CustomerUnitsAsync(CancellationToken ct);

    /// <summary>Vendors that may work for one of these customers.</summary>
    Task<IReadOnlyCollection<Guid>> VendorsOfAsync(IReadOnlyCollection<Guid> customers, CancellationToken ct);

    Task<JobRule?> RuleAsync(Guid titleId, string service, CancellationToken ct);

    /// <summary>Vendors that a BU Head added to this customer for this service (ALC-09).</summary>
    Task<IReadOnlyCollection<Guid>> ScopeAsync(Guid customerId, string service, CancellationToken ct);

    /// <summary>What a result must look like (ALC-11).</summary>
    Task<ResultRule> UploadRuleAsync(Guid customerId, string service, CancellationToken ct);

    Task<long> MaxBytesAsync(Guid customerId, string service, CancellationToken ct);
}
