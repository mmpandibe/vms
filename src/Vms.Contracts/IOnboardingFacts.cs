namespace Vms.Contracts;

/// <summary>Measure: screening, assessing, tests, contracts or onboarding.</summary>
public sealed record StepTime(string Measure, Guid? UnitId, DateTime From, DateTime To);

public interface IOnboardingFacts
{
    /// <summary>Stages that ended in this time.</summary>
    /// <summary>Vendors whose applications all ended without joining the roster, the last one before this time.</summary>
    Task<IReadOnlyList<(Guid VendorId, Guid SubjectId, Guid UserId)>> EndedBeforeAsync(DateTime before, CancellationToken ct);

    Task<IReadOnlyList<StepTime>> StepsAsync(DateTime from, DateTime to, CancellationToken ct);
}
