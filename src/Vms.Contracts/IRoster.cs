namespace Vms.Contracts;

public sealed record RosterVendor(Guid VendorId, string Key);

public sealed record RosterMember(Guid ApplicationId, Guid VendorId, string Key, string Service, Guid UnitId);

/// <summary>Vendors that joined the active roster.</summary>
public interface IRoster
{
    /// <summary>All members, or those of these units.</summary>
    Task<IReadOnlyList<RosterMember>> MembersAsync(IReadOnlyCollection<Guid>? units, CancellationToken ct);

    Task<IReadOnlyList<RosterVendor>> ActiveAsync(Guid unitId, string service, CancellationToken ct);
}
