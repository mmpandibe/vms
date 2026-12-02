namespace Vms.Contracts;

/// <summary>What the last step still needs: bank details (given, checked by Finance later) and the services with a capacity.</summary>
public sealed record VendorSetupState(bool HasBank, IReadOnlyCollection<string> Capacity);

public sealed record CapacityView(string Service, string Unit, decimal PerDay);

public sealed record AbsenceView(Guid Id, DateOnly From, DateOnly To, string? Reason);

public sealed record RosterFacts(IReadOnlyList<CapacityView> Capacity, IReadOnlyList<AbsenceView> Absences);

/// <summary>Capacity, absences and whether bank details exist. Bank values never leave the module of vendors.</summary>
public interface IVendorSetup
{
    Task<VendorSetupState> StateAsync(Guid vendorId, CancellationToken ct);

    /// <summary>Capacities and the absences that are not over yet.</summary>
    Task<IReadOnlyDictionary<Guid, RosterFacts>> RosterAsync(IReadOnlyCollection<Guid> vendorIds, CancellationToken ct);

    /// <summary>Absences that touch these days, also past ones. Without reasons.</summary>
    Task<IReadOnlyList<(Guid VendorId, DateOnly From, DateOnly To)>> AbsencesAsync(IReadOnlyCollection<Guid> vendorIds, DateOnly from, DateOnly to, CancellationToken ct);

    /// <summary>In the running transaction. Problems: not-found, capacity.</summary>
    Task<string?> SetCapacityAsync(Guid by, Guid vendorId, string service, string? unit, decimal? perDay, CancellationToken ct);

    /// <summary>In the running transaction. Problems: absence, absence-overlap, choose.</summary>
    Task<string?> AddAbsenceAsync(Guid by, Guid vendorId, DateOnly? from, DateOnly? to, string? reason, CancellationToken ct);

    /// <summary>In the running transaction.</summary>
    Task<bool> RemoveAbsenceAsync(Guid by, Guid vendorId, Guid id, CancellationToken ct);
}
