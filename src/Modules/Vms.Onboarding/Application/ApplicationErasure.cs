using Microsoft.EntityFrameworkCore;
using Vms.Onboarding.Data;
using Vms.Onboarding.Domain;
using Vms.Security;

namespace Vms.Onboarding.Application;

/// <summary>Running applications end, so the person leaves the roster and gets no work.</summary>
internal sealed class ApplicationErasure(OnboardingDbContext db) : IErasureStep
{
    public async Task EraseAsync(Guid subjectId, Guid? userId, IReadOnlySet<DataGroup> groups, CancellationToken ct)
    {
        if (groups.Contains(DataGroup.Profile))
        {
            string[] ended = [AppState.NotAccepted, AppState.NotPassed, AppState.Withdrawn];
            await db.Applications.Where(a => a.SubjectId == subjectId && !ended.Contains(a.State)).ExecuteUpdateAsync(u => u.SetProperty(a => a.State, AppState.Withdrawn).SetProperty(a => a.WaitsFor, (string?)null).SetProperty(a => a.DueAt, (DateTime?)null), ct);
        }
    }
}
