using Microsoft.EntityFrameworkCore;
using Vms.Contracts;
using Vms.Performance.Data;
using Vms.Performance.Domain;

namespace Vms.Performance.Application;

/// <summary>Calculates scores from what happened. Nothing is stored, so a score is never old.</summary>
public sealed class Scores(PerformanceDbContext db, IWorkFacts work, IFeedbackFacts feedback, IWorkCalendar calendar, TimeProvider clock) : IScores
{
    public async Task<IReadOnlyDictionary<Guid, decimal>> OfAsync(IReadOnlyCollection<Guid> vendors, string service, byte level, Guid customer, CancellationToken ct) =>
        (await LinesAsync(vendors, await RuleAsync(customer, ct), ct)).Where(l => l.Service == service && l.Level == level && l.Total is not null).ToDictionary(l => l.VendorId, l => l.Total!.Value);

    public DateOnly From(ScoreRuleView rule)
    {
        ArgumentNullException.ThrowIfNull(rule);
        return calendar.DayOf(clock.GetUtcNow().UtcDateTime).AddDays(1 - rule.PeriodDays);
    }

    /// <summary>The rule of the customer, or the standard rule.</summary>
    public async Task<ScoreRuleView> RuleAsync(Guid customer, CancellationToken ct) =>
        await db.ScoreRules.AsNoTracking().Where(r => r.CustomerId == customer).OrderByDescending(r => r.VersionNo).FirstOrDefaultAsync(ct) is { } r ? View(r) : ScoreRuleView.Standard;

    /// <summary>The newest rule of every customer that has one.</summary>
    public async Task<IReadOnlyList<ScoreRuleView>> RulesAsync(CancellationToken ct) =>
        [.. (await db.ScoreRules.AsNoTracking().ToListAsync(ct)).GroupBy(r => r.CustomerId).Select(g => View(g.MaxBy(r => r.VersionNo)!))];

    public async Task<IReadOnlyList<ScoreLine>> LinesAsync(IReadOnlyCollection<Guid> vendors, ScoreRuleView rule, CancellationToken ct) => ScoreMath.Lines(await FilesAsync(vendors, rule, ct), rule);

    /// <summary>The files that count by this rule.</summary>
    public async Task<IReadOnlyList<CountedFile>> FilesAsync(IReadOnlyCollection<Guid> vendors, ScoreRuleView rule, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(vendors);
        ArgumentNullException.ThrowIfNull(rule);
        if (vendors.Count == 0)
        {
            return [];
        }

        var leftOut = new HashSet<(Guid, Guid)>();
        foreach (var part in vendors.Distinct().Chunk(1000))
        {
            leftOut.UnionWith((await db.LeftOut.AsNoTracking().Where(l => part.Contains(l.VendorId)).Select(l => new { l.VendorId, l.JobId }).ToListAsync(ct)).Select(l => (l.VendorId, l.JobId)));
        }

        var types = (await feedback.OfVendorsAsync(vendors, ct)).ToLookup(f => (f.VendorId, f.JobId), f => f.Type);
        var files = await work.FilesAsync(vendors, calendar.EndOf(From(rule).AddDays(-1)), ct);
        return [.. files.Where(f => !leftOut.Contains((f.VendorId, f.JobId)) && (!rule.OwnFilesOnly || f.CustomerId == rule.CustomerId)).Select(f => new CountedFile(f.JobId, f.VendorId, f.Service, f.Level, f.IsLate, f.IsChecked, [.. types[(f.VendorId, f.JobId)].Distinct()]))];
    }

    private static ScoreRuleView View(ScoreRule r) => new(r.Id, r.CustomerId, r.VersionNo, r.PeriodDays, r.MinFiles, r.OwnFilesOnly, r.WeightTat, r.WeightPositive, r.WeightNegative, r.WeightCustomerNegative);
}
