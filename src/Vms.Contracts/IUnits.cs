namespace Vms.Contracts;

public sealed record Unit(Guid Id, string Name);

/// <summary>Business units, and which of them a person works for.</summary>
public interface IUnits
{
    Task<IReadOnlyList<Unit>> ListAsync(CancellationToken ct);

    /// <summary>The units of this person in this role. A role without a unit gives none.</summary>
    Task<IReadOnlyCollection<Guid>> OfAsync(Guid userId, string role, CancellationToken ct);

    /// <summary>The active people with this role in this unit.</summary>
    Task<IReadOnlyList<Guid>> PeopleAsync(Guid unitId, string role, CancellationToken ct);

    /// <summary>Email addresses of the active people with this role in this unit.</summary>
    Task<IReadOnlyList<string>> EmailsAsync(Guid unitId, string role, CancellationToken ct);
}
