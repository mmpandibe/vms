using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Vms.Contracts;
using Vms.Onboarding.Domain;

namespace Vms.Onboarding.Application;

/// <summary>Numbers for the start page and the report of applications.</summary>
public sealed partial class Applications
{
    private static readonly IReadOnlyList<(string State, string Name)> Reported =
    [
        (AppState.HeldForHr, "Held for HR"), (AppState.NdaPending, "NDA"), (AppState.HrReview, "HR review"), (AppState.BuReview, "BU review"), (AppState.AssessmentAssigned, "Test sent"),
        (AppState.AssessmentReview, "Test review"), (AppState.Contracting, "Contract"), (AppState.Onboarding, "Onboarding"), (AppState.Active, "Active roster"),
        (AppState.NotAccepted, "Not accepted"), (AppState.NotPassed, "Not passed"), (AppState.Withdrawn, "Withdrawn"),
    ];

    public string Code => "applications";

    public string Name => "Applications by service and status";

    public string Action => "applications.read";

    public async Task<IReadOnlyList<StartTile>> TilesAsync(ICurrentUser me, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        if (await permissions.CanAsync(me.UserId, "registration.self", ct))
        {
            var own = await db.Applications.AsNoTracking().Where(a => a.UserId == me.UserId).Select(a => a.State).ToListAsync(ct);
            return own.Count == 0 ? [] : [new StartTile("Tests to do", own.Count(s => s == AppState.AssessmentAssigned), "/assessments", 1), new StartTile("Steps that wait for you", own.Count(s => s is AppState.NdaPending or AppState.Onboarding), "/onboarding", 2)];
        }

        if (!await permissions.CanAsync(me.UserId, "applications.read", ct))
        {
            return [];
        }

        var all = (await (await VisibleAsync(me, ct)).ToListAsync(ct)).Select(a => (a.State, a.WaitsFor, a.DueAt)).ToList();
        var tiles = new List<StartTile>();
        if (await permissions.CanAsync(me.UserId, "applications.hr", ct))
        {
            tiles.Add(new StartTile("Applications for HR", all.Count(a => a.State is AppState.HrReview or AppState.HeldForHr || (a.State == AppState.Contracting && a.WaitsFor == "HrTeam")), "/applications", 1));
        }

        if (await permissions.CanAsync(me.UserId, "applications.bu", ct))
        {
            tiles.Add(new StartTile("Applications for the BU Head", all.Count(a => a.State is AppState.BuReview or AppState.AssessmentReview || (a.State == AppState.Contracting && a.WaitsFor == "BuHead")), "/applications", 2));
        }

        tiles.Add(new StartTile("Applications past their date", all.Count(a => a.DueAt < Now && a.State is not (AppState.Active or AppState.NotAccepted or AppState.NotPassed or AppState.Withdrawn)), "/applications", 3, true));
        return tiles;
    }

    public async Task<ReportTable> RunAsync(ICurrentUser me, DateOnly from, DateOnly to, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        var (first, last) = (calendar.EndOf(from.AddDays(-1)), calendar.EndOf(to));
        var visible = await (await VisibleAsync(me, ct)).ToListAsync(ct);
        var ids = visible.Select(a => a.Id).ToHashSet();
        var started = (await db.StateChanges.AsNoTracking().GroupBy(c => c.ApplicationId).Select(g => new { g.Key, At = g.Min(c => c.ChangedAt) }).ToListAsync(ct)).Where(s => ids.Contains(s.Key) && s.At > first && s.At <= last).Select(s => s.Key).ToHashSet();
        return new ReportTable(
            ["Service", "Applications", .. Reported.Select(r => r.Name)],
            [.. visible.Where(a => started.Contains(a.Id)).GroupBy(a => a.ServiceCode).OrderBy(g => g.Key, StringComparer.Ordinal).Select(g => (IReadOnlyList<string>)[ServiceName(g.Key), g.Count().ToString(CultureInfo.InvariantCulture), .. Reported.Select(r => g.Count(a => a.State == r.State).ToString(CultureInfo.InvariantCulture))])]);
    }
}
