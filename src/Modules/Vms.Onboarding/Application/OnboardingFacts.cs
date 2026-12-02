using Microsoft.EntityFrameworkCore;
using Vms.Contracts;
using Vms.Onboarding.Data;
using Vms.Onboarding.Domain;

namespace Vms.Onboarding.Application;

internal sealed class OnboardingFacts(OnboardingDbContext db) : IOnboardingFacts
{
    private static readonly Dictionary<string, string> Measured = new()
    {
        [AppState.HrReview] = "screening",
        [AppState.BuReview] = "assessing",
        [AppState.AssessmentReview] = "tests",
        [AppState.Contracting] = "contracts",
    };

    public async Task<IReadOnlyList<(Guid VendorId, Guid SubjectId, Guid UserId)>> EndedBeforeAsync(DateTime before, CancellationToken ct)
    {
        string[] ended = [AppState.NotAccepted, AppState.NotPassed, AppState.Withdrawn];
        var rows = await db.Applications.AsNoTracking().GroupBy(a => new { a.VendorId, a.SubjectId, a.UserId })
            .Where(g => g.All(a => ended.Contains(a.State)) && g.Max(a => a.StateSince) < before)
            .Select(g => g.Key).ToListAsync(ct);
        return [.. rows.Select(r => (r.VendorId, r.SubjectId, r.UserId))];
    }

    public async Task<IReadOnlyList<StepTime>> StepsAsync(DateTime from, DateTime to, CancellationToken ct)
    {
        var result = new List<StepTime>();
        var ids = await db.StateChanges.AsNoTracking().Where(c => c.FromState != c.ToState && c.ChangedAt >= from && c.ChangedAt <= to).Select(c => c.ApplicationId).Distinct().ToListAsync(ct);
        foreach (var part in ids.Chunk(1000))
        {
            var units = await db.Applications.AsNoTracking().Where(a => part.Contains(a.Id)).ToDictionaryAsync(a => a.Id, a => a.BusinessUnitId, ct);
            var steps = await db.StateChanges.AsNoTracking().Where(c => part.Contains(c.ApplicationId) && c.FromState != c.ToState).OrderBy(c => c.ChangedAt).ThenBy(c => c.Id).Select(c => new { c.ApplicationId, c.ToState, c.ChangedAt }).ToListAsync(ct);
            foreach (var g in steps.GroupBy(s => s.ApplicationId))
            {
                var list = g.ToList();
                for (var i = 1; i < list.Count; i++)
                {
                    if (list[i].ChangedAt < from || list[i].ChangedAt > to)
                    {
                        continue;
                    }

                    if (Measured.TryGetValue(list[i - 1].ToState, out var measure))
                    {
                        result.Add(new StepTime(measure, units[g.Key], list[i - 1].ChangedAt, list[i].ChangedAt));
                    }

                    if (list[i].ToState == AppState.Active)
                    {
                        result.Add(new StepTime("onboarding", units[g.Key], list[0].ChangedAt, list[i].ChangedAt));
                    }
                }
            }
        }

        return result;
    }
}
