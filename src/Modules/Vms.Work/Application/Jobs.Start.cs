using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Vms.Contracts;
using Vms.Work.Domain;

namespace Vms.Work.Application;

/// <summary>Numbers for the start page and the report of jobs.</summary>
public sealed partial class Jobs
{
    public string Code => "jobs";

    public string Name => "Jobs by title and status";

    public string Action => "jobs.read";

    public async Task<IReadOnlyList<StartTile>> TilesAsync(ICurrentUser me, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        if (await permissions.CanAsync(me.UserId, "registration.self", ct))
        {
            var own = await profiles.OfUserAsync(me.UserId, ct) is { } vendor ? await db.Jobs.AsNoTracking().Where(j => j.VendorId == vendor.VendorId).Select(j => new { j.State, j.DueAt }).ToListAsync(ct) : [];
            return
            [
                new StartTile("New jobs", own.Count(j => j.State == JobState.Assigned), "/assignments", 10),
                new StartTile("Jobs in progress", own.Count(j => j.State == JobState.InProgress), "/assignments", 11),
                new StartTile("Jobs to correct", own.Count(j => j.State == JobState.Returned), "/assignments", 12, true),
                new StartTile("Jobs past their date", own.Count(j => j.State is JobState.Assigned or JobState.InProgress or JobState.Returned && j.DueAt < Now), "/assignments", 13, true),
            ];
        }

        if (!await permissions.CanAsync(me.UserId, "jobs.read", ct))
        {
            return [];
        }

        var titles = (await TitlesAsync(me, ct)).Select(t => t.Id).ToList();
        var all = await db.Jobs.AsNoTracking().Where(j => titles.Contains(j.TitleId) && j.State != JobState.Completed && j.State != JobState.Withdrawn).Select(j => new { j.State, j.DueAt }).ToListAsync(ct);
        return
        [
            new StartTile("Jobs that need a person", all.Count(j => j.State == JobState.NeedsPerson), "/jobs", 10),
            new StartTile("Jobs in quality check", all.Count(j => j.State == JobState.InQc), "/jobs", 11),
            new StartTile("Threshold decisions", all.Count(j => j.State == JobState.ThresholdHold), "/jobs", 12),
            new StartTile("Jobs past their date", all.Count(j => j.DueAt < Now), "/jobs", 13, true),
        ];
    }

    public async Task<ReportTable> RunAsync(ICurrentUser me, DateOnly from, DateOnly to, CancellationToken ct)
    {
        var titles = (await TitlesAsync(me, ct)).ToDictionary(t => t.Id);
        var ids = titles.Keys.ToList();
        var (first, last) = (calendar.EndOf(from.AddDays(-1)), calendar.EndOf(to));
        var rows = await db.Jobs.AsNoTracking().Where(j => ids.Contains(j.TitleId) && j.CreatedAt > first && j.CreatedAt <= last).Select(j => new { j.Id, j.TitleId, j.ServiceCode, j.State }).ToListAsync(ct);
        var late = (await (from s in db.Submissions.AsNoTracking() join j in db.Jobs on s.JobId equals j.Id where s.IsLate && ids.Contains(j.TitleId) && j.CreatedAt > first && j.CreatedAt <= last select j.Id).Distinct().ToListAsync(ct)).ToHashSet();
        string[] states = [JobState.NeedsPerson, JobState.Assigned, JobState.InProgress, JobState.InQc, JobState.Returned, JobState.ThresholdHold, JobState.Completed, JobState.Withdrawn];
        static string N(int n) => n.ToString(CultureInfo.InvariantCulture);
        return new ReportTable(
            ["Customer", "Title", "Service", "Jobs", .. states.Select(JobState.Label), "Sent late"],
            [.. rows.GroupBy(r => (r.TitleId, r.ServiceCode)).OrderBy(g => titles[g.Key.TitleId].Customer, StringComparer.Ordinal).ThenBy(g => titles[g.Key.TitleId].Name, StringComparer.Ordinal).ThenBy(g => g.Key.ServiceCode, StringComparer.Ordinal)
                .Select(g => (IReadOnlyList<string>)[titles[g.Key.TitleId].Customer, titles[g.Key.TitleId].Name, NameIn("services", g.Key.ServiceCode), N(g.Count()), .. states.Select(s => N(g.Count(r => r.State == s))), N(g.Count(r => late.Contains(r.Id)))])]);
    }
}
