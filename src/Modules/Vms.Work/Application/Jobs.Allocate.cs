using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Vms.Contracts;
using Vms.Shared;
using Vms.Work.Data;
using Vms.Work.Domain;

namespace Vms.Work.Application;

/// <summary>Who gets a job. Rules choose, or a person. AI only suggests, and only a person can follow it (ALC-12).</summary>
public sealed partial class Jobs
{
    private const string AiPurpose = "AI-05";

    /// <summary>Result: fits, full, unit (counts in something else) or away.</summary>
    private sealed record Candidate(Guid VendorId, decimal Free, string Result, IReadOnlyList<DayLoad> Days);

    /// <summary>Score only where the order came from scores.</summary>
    private sealed record Weighed(Guid VendorId, decimal Free, string Result, decimal? Score = null);

    /// <summary>What happened, to tell people after the transaction.</summary>
    private sealed record Allocated(Guid? Vendor, Guid? Before, string? Reason);

    /// <summary>A person assigns. Problems: not-found, changed-elsewhere, choose, reason, over.</summary>
    public async Task<string?> AssignAsync(ICurrentUser me, string key, AssignBody b, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        ArgumentNullException.ThrowIfNull(b);
        if (await VisibleAsync(me, key, ct) is not { } seen || !await ManagesAsync(me, seen.Title, ct))
        {
            return "not-found";
        }

        return await AssignAsync(me, seen.Job.Id, seen.Title, b.VendorId, b.Reason, b.Over, b.Version, ct);
    }

    /// <summary>Several jobs for one vendor. Each has its own result.</summary>
    public async Task<object> BulkAssignAsync(ICurrentUser me, BulkBody b, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        ArgumentNullException.ThrowIfNull(b);
        var results = new List<object>();
        foreach (var key in (b.Keys ?? []).Distinct().Take(100))
        {
            var problem = await VisibleAsync(me, key, ct) is not { } seen || !await ManagesAsync(me, seen.Title, ct) ? "not-found"
                : seen.Job.State != JobState.NeedsPerson ? "job-state"
                : await AssignAsync(me, seen.Job.Id, seen.Title, b.VendorId, null, false, Convert.ToBase64String(seen.Job.RowVersion), ct);
            results.Add(new { Key = key, Problem = problem });
        }

        return results;
    }

    /// <summary>Vendors that may take at least one of these jobs.</summary>
    public async Task<object> BulkCandidatesAsync(ICurrentUser me, IReadOnlyList<string> wanted, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        ArgumentNullException.ThrowIfNull(wanted);
        var fits = new Dictionary<Guid, int>();
        foreach (var key in wanted.Distinct().Take(100))
        {
            if (await VisibleAsync(me, key, ct) is { Job.State: JobState.NeedsPerson } seen && await ManagesAsync(me, seen.Title, ct))
            {
                foreach (var c in await CandidatesAsync(seen.Job, seen.Title, ct))
                {
                    fits[c.VendorId] = fits.GetValueOrDefault(c.VendorId) + (c.Result == "fits" ? 1 : 0);
                }
            }
        }

        var lines = await details.LinesAsync(me.UserId, [.. fits.Keys], ct);
        return fits.Select(f => new { VendorId = f.Key, Name = lines.GetValueOrDefault(f.Key)?.Name ?? "Vendor", Fits = f.Value }).OrderByDescending(f => f.Fits).ThenBy(f => f.Name, StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>The rules try again, for example after a vendor got free.</summary>
    public async Task<string?> RetryAsync(ICurrentUser me, string key, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        if (await VisibleAsync(me, key, ct) is not { } seen || !await ManagesAsync(me, seen.Title, ct))
        {
            return "not-found";
        }

        Job? job = null;
        Allocated? result = null;
        await session.RunAsync(
            async token =>
            {
                await session.JoinAsync(db, token);
                await QueueAsync(seen.Job.ServiceCode, token);
                if (await LockAsync(seen.Job.Id, token) is not { State: JobState.NeedsPerson } row)
                {
                    return;
                }

                job = row;
                result = await AllocateAsync(row, seen.Title, me.UserId, token);
            },
            ct);
        if (job is null)
        {
            return "job-state";
        }

        if (result!.Vendor is not null)
        {
            await TellAsync(job, seen.Title, result, ct);
            return null;
        }

        return job.NeedCode switch { "full" or "rejected" => "still-full", "manual" => "rule-manual", _ => "rule-missing" };
    }

    public async Task<string?> AskAiAsync(ICurrentUser me, string key, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        if (await VisibleAsync(me, key, ct) is not { Job.State: JobState.NeedsPerson } seen || !await ManagesAsync(me, seen.Title, ct))
        {
            return "not-found";
        }

        if (await assistant.LatestAsync(RecordType, seen.Job.Id, AiPurpose, ct) is { Answer.State: "Requested" })
        {
            return "already";
        }

        var candidates = (await CandidatesAsync(seen.Job, seen.Title, ct)).Where(c => c.Result is "fits" or "full").ToList();
        if (candidates.Count == 0)
        {
            return "no-candidates";
        }

        var ids = candidates.Select(c => c.VendorId).ToList();
        var open = (await db.Jobs.AsNoTracking().Where(j => j.VendorId != null && ids.Contains(j.VendorId.Value) && (j.State == JobState.Assigned || j.State == JobState.InProgress)).GroupBy(j => j.VendorId!.Value).Select(g => new { g.Key, Count = g.Count() }).ToListAsync(ct)).ToDictionary(g => g.Key, g => g.Count);

        // Vendors have a code that is only good for this job. Names and contact details are not sent.
        var input = new Dictionary<string, string>
        {
            ["job"] = string.Create(CultureInfo.InvariantCulture, $"Service: {NameIn("services", seen.Job.ServiceCode)}\nAmount: {seen.Job.Units:0.##} {NameIn("workUnits", seen.Job.UnitCode)}\nComplexity: {seen.Job.ComplexityLevel}\nDays left: {Math.Max(0, seen.Job.DueOn.DayNumber - calendar.DayOf(Now).DayNumber)}"),
            ["candidates"] = string.Join('\n', candidates.Select(c => string.Create(CultureInfo.InvariantCulture, $"{AiCode(seen.Job.Id, c.VendorId)} free={c.Free:0.##} jobs={open.GetValueOrDefault(c.VendorId)}"))),
        };
        return (await assistant.StartAsync(new AssistRequest(AiPurpose, RecordType, seen.Job.Id, WellKnown.OrganizationSubject, me.UserId, input), ct)).Problem;
    }

    private static string AiCode(Guid job, Guid vendor) => "V-" + Convert.ToHexString(SHA256.HashData([.. job.ToByteArray(), .. vendor.ToByteArray()]))[..6];

    private async Task<object?> AiAsync(Job job, IReadOnlyList<Candidate> candidates, Func<Guid, string> name, CancellationToken ct)
    {
        if (job.State != JobState.NeedsPerson || !assistant.IsOn(AiPurpose))
        {
            return null;
        }

        var latest = await assistant.LatestAsync(RecordType, job.Id, AiPurpose, ct);
        var code = latest?.Answer.Values.FirstOrDefault(v => v.Field == "vendor")?.Value;
        var vendor = candidates.FirstOrDefault(c => AiCode(job.Id, c.VendorId) == code)?.VendorId;

        // A code the list does not know is not an answer.
        return new
        {
            State = latest is { Answer.State: "Ready" } && vendor is null ? "Failed" : latest?.Answer.State,
            VendorId = vendor,
            Vendor = vendor is { } v ? name(v) : null,
            Reason = vendor is null ? null : latest?.Answer.Values.FirstOrDefault(x => x.Field == "reason")?.Value,
        };
    }

    private async Task<string?> AssignAsync(ICurrentUser me, Guid id, JobTitle title, Guid? vendor, string? why, bool over, string? version, CancellationToken ct)
    {
        var reason = why?.Trim() ?? string.Empty;
        string? problem = null;
        Job? job = null;
        Allocated? result = null;
        var service = await db.Jobs.Where(j => j.Id == id).Select(j => j.ServiceCode).SingleAsync(ct);
        await session.RunAsync(
            async token =>
            {
                await session.JoinAsync(db, token);
                await QueueAsync(service, token);
                var row = (await LockAsync(id, token))!;
                if (version != Convert.ToBase64String(row.RowVersion))
                {
                    problem = "changed-elsewhere";
                    return;
                }

                if (row.IsPartnerAllocated || !IsAssignable(row.State))
                {
                    problem = "job-state";
                    return;
                }

                var again = row.State is JobState.Assigned or JobState.InProgress or JobState.Returned;
                if (again && reason.Length is < 3 or > 1000)
                {
                    problem = "reason";
                    return;
                }

                // A reassigned job gives its place back first.
                var before = row.VendorId;
                if (again)
                {
                    await EndAsync(row, "reassigned", token);
                }

                var candidate = (await CandidatesAsync(row, title, token)).FirstOrDefault(c => c.VendorId == vendor);
                if (candidate is null or { Result: "unit" or "away" } || candidate.VendorId == before)
                {
                    problem = "choose";
                }
                else if (CapacityPlan.For(row.Units, candidate.Days, over) is not { } plan)
                {
                    problem = "over";
                }
                else
                {
                    await TakeAsync(row, candidate.VendorId, plan, "person", null, me.UserId, reason.Length == 0 ? null : reason, again, token);
                    job = row;
                    result = new Allocated(candidate.VendorId, before, reason);
                    return;
                }

                // Nothing is kept of what was begun.
                throw new StoppedException();
            },
            ct).ContinueWithStop();
        if (job is null)
        {
            return problem;
        }

        await DropDraftsAsync(job, me.UserId);
        if (await assistant.LatestAsync(RecordType, id, AiPurpose, ct) is { Answer.State: "Ready" } latest)
        {
            var followed = latest.Answer.Values.FirstOrDefault(v => v.Field == "vendor")?.Value == AiCode(id, result!.Vendor!.Value);
            await assistant.DecideAsync(latest.Id, WellKnown.OrganizationSubject, me.UserId, followed ? "Accepted" : "Rejected", [], ct);
        }

        await TellAsync(job, title, result!, ct);
        return null;
    }

    /// <summary>One allocation at a time for each service, so that two jobs never take the same place.</summary>
    private async Task QueueAsync(string service, CancellationToken ct)
    {
        var name = "vms-allocation-" + service;
        await db.Database.ExecuteSqlAsync($"DECLARE @r int; EXEC @r = sp_getapplock @Resource = {name}, @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 20000; IF @r < 0 THROW 50001, 'Allocation is busy.', 1;", ct);
    }

    /// <summary>By the rules of the title. Works in the running transaction.</summary>
    private async Task<Allocated> AllocateAsync(Job job, JobTitle title, Guid by, CancellationToken ct)
    {
        await QueueAsync(job.ServiceCode, ct);
        if (job.NeedCode == "service")
        {
            return await NeedAsync(job, "service", by, ct);
        }

        var rule = await setup.RuleAsync(job.TitleId, job.ServiceCode, ct);
        if (rule is not { Mode: "auto" })
        {
            return await NeedAsync(job, await db.Assignments.AnyAsync(a => a.JobId == job.Id && a.EndReasonCode == "rejected", ct) ? "rejected" : rule is null ? "no-rule" : "manual", by, ct);
        }

        var candidates = (await CandidatesAsync(job, title, ct)).ToDictionary(c => c.VendorId);
        var ids = candidates.Keys.ToList();
        IReadOnlyList<Guid> order;
        IReadOnlyDictionary<Guid, decimal> score = new Dictionary<Guid, decimal>();
        if (rule.Method == "primary-secondary")
        {
            order = rule.Vendors;
        }
        else if (rule.Method == "round-robin")
        {
            var last = await (from a in db.Assignments join j in db.Jobs on a.JobId equals j.Id where j.TitleId == job.TitleId && j.ServiceCode == job.ServiceCode && a.ModeCode == "rule" orderby a.AssignedAt descending, a.Id descending select (Guid?)a.VendorId).FirstOrDefaultAsync(ct);
            order = CapacityPlan.Turn(rule.Vendors, last);
        }
        else
        {
            // The highest score of the level is first (ALC-04). Equal scores, and vendors without one, go by the longest wait.
            score = await scores.OfAsync(ids, job.ServiceCode, job.ComplexityLevel, title.CustomerId, ct);
            var latest = (await db.Assignments.Where(a => ids.Contains(a.VendorId)).GroupBy(a => a.VendorId).Select(g => new { g.Key, At = g.Max(a => a.AssignedAt) }).ToListAsync(ct)).ToDictionary(g => g.Key, g => g.At);
            order = [.. ids.OrderByDescending(v => score.TryGetValue(v, out var s) ? s : -1).ThenBy(v => latest.GetValueOrDefault(v)).ThenBy(v => v)];
        }

        decimal? Of(Guid v) => score.TryGetValue(v, out var s) ? s : null;

        // Nobody gets a job again that they rejected.
        var rejected = await db.Assignments.Where(a => a.JobId == job.Id && a.EndReasonCode == "rejected").Select(a => a.VendorId).ToListAsync(ct);
        var weighed = order.Select(v => rejected.Contains(v) ? new Weighed(v, 0, "rejected", Of(v)) : candidates.TryGetValue(v, out var c) ? new Weighed(v, c.Free, c.Result, Of(v)) : new Weighed(v, 0, "gone")).ToList();
        var chosen = weighed.Find(w => w.Result == "fits")?.VendorId;
        db.AllocationLogs.Add(new AllocationLog { Id = SequentialId.Create(clock.GetUtcNow()), JobId = job.Id, RuleVersion = rule.Version, CandidatesJson = JsonSerializer.Serialize(weighed), ChosenVendorId = chosen, DecidedAt = Now });
        if (chosen is not { } vendor)
        {
            return await NeedAsync(job, rejected.Count > 0 ? "rejected" : "full", by, ct);
        }

        await TakeAsync(job, vendor, CapacityPlan.For(job.Units, candidates[vendor].Days, false)!, "rule", rule.Id, by, null, false, ct);
        return new Allocated(vendor, null, null);
    }

    /// <summary>Vendors of the active roster that may work for this customer, with their free capacity until the due date.</summary>
    private async Task<IReadOnlyList<Candidate>> CandidatesAsync(Job job, JobTitle title, CancellationToken ct)
    {
        var scope = await setup.ScopeAsync(title.CustomerId, job.ServiceCode, ct);
        var ids = (await roster.ActiveAsync(title.UnitId, job.ServiceCode, ct)).Select(v => v.VendorId).Where(scope.Contains).Distinct().ToList();
        var facts = await capacity.RosterAsync(ids, ct);
        var today = calendar.DayOf(Now);
        var days = Enumerable.Range(0, Math.Max(0, job.DueOn.DayNumber - today.DayNumber) + 1).Select(today.AddDays).Where(calendar.IsWorkingDay).ToList();
        if (days.Count == 0)
        {
            // Due on a day off, or already late: it counts for the due day or today.
            days.Add(job.DueOn > today ? job.DueOn : today);
        }

        var (first, until) = (days[0], days[^1]);
        var taken = (await db.Reservations.AsNoTracking().Where(r => ids.Contains(r.VendorId) && r.ServiceCode == job.ServiceCode && r.WorkDate >= first && r.WorkDate <= until).GroupBy(r => new { r.VendorId, r.WorkDate }).Select(g => new { g.Key.VendorId, g.Key.WorkDate, Units = g.Sum(r => r.UnitsReserved) }).ToListAsync(ct)).ToDictionary(r => (r.VendorId, r.WorkDate), r => r.Units);
        var result = new List<Candidate>();
        foreach (var id in ids)
        {
            var f = facts.GetValueOrDefault(id);
            if (f?.Capacity.FirstOrDefault(c => c.Service == job.ServiceCode) is not { } own || own.Unit != job.UnitCode)
            {
                result.Add(new Candidate(id, 0, "unit", []));
                continue;
            }

            var free = days.Where(d => !f.Absences.Any(a => a.From <= d && a.To >= d)).Select(d => new DayLoad(d, Math.Max(0, own.PerDay - taken.GetValueOrDefault((id, d))))).ToList();
            var sum = free.Sum(d => d.Free);
            result.Add(new Candidate(id, sum, free.Count == 0 ? "away" : sum >= job.Units ? "fits" : "full", free));
        }

        return result;
    }

    private async Task TakeAsync(Job job, Guid vendor, IReadOnlyList<(DateOnly Day, decimal Units)> plan, string mode, Guid? rule, Guid by, string? reason, bool again, CancellationToken ct)
    {
        var subject = await details.SubjectAsync(vendor, ct);
        var assignment = SequentialId.Create(clock.GetUtcNow());
        db.Assignments.Add(new JobAssignment { Id = assignment, JobId = job.Id, VendorId = vendor, SubjectId = subject, ModeCode = mode, AllocationRuleId = rule, ByUserId = mode == "person" ? by : null, AssignedAt = Now });
        db.Reservations.AddRange(plan.Select(p => new CapacityReservation { Id = SequentialId.Create(clock.GetUtcNow()), JobAssignmentId = assignment, VendorId = vendor, ServiceCode = job.ServiceCode, WorkDate = p.Day, UnitsReserved = p.Units }));
        job.VendorId = vendor;
        job.AllocationRuleId = rule;
        job.NeedCode = null;
        await ChangeAsync(job, JobState.Assigned, null, by, mode, reason is null ? null : (subject, reason), ct);
        await reminders.CancelAsync(RecordType, job.Id, ct);
        await audit.WriteAsync(new AuditEvent("job.assign", RecordType, job.Id) { ActorUserId = by, Purpose = mode }, ct);
        await PublishAsync(again ? "job.reassigned" : "job.assigned", job, ct);
    }

    /// <summary>Ends the assignment. The days from today on are free again.</summary>
    private async Task EndAsync(Job job, string code, CancellationToken ct, bool keepVendor = false)
    {
        var current = await db.Assignments.SingleAsync(a => a.JobId == job.Id && a.EndedAt == null, ct);
        current.EndedAt = Now;
        current.EndReasonCode = code;
        if (!keepVendor)
        {
            job.VendorId = null;
            job.RoundNo++;
        }

        await db.SaveChangesAsync(ct);
        var today = calendar.DayOf(Now);
        await db.Reservations.Where(r => r.JobAssignmentId == current.Id && r.WorkDate >= today).ExecuteDeleteAsync(ct);
    }

    private async Task<Allocated> NeedAsync(Job job, string code, Guid by, CancellationToken ct)
    {
        var first = job.State != JobState.NeedsPerson;
        job.NeedCode = code;
        if (first)
        {
            await ChangeAsync(job, JobState.NeedsPerson, null, by, code, null, ct);
            await reminders.PlanAsync(ReminderManual, RecordType, job.Id, calendar.AddWorkingDays(Now, 2), ct);
        }
        else
        {
            await db.SaveChangesAsync(ct);
        }

        return new Allocated(null, null, null);
    }

    private async Task TellAsync(Job job, JobTitle title, Allocated result, CancellationToken ct)
    {
        var pm = await contacts.EmailOfAsync(title.PmUserId, ct);
        if (result.Before is { } before && await details.ContactAsync(before, ct) is { } old && await contacts.EmailOfAsync(old.UserId, ct) is { } address)
        {
            await emails.SendAsync(new EmailMessage(address, $"{title.Customer}: Assignment withdrawn ({job.ArticleCode})", $"Dear {old.Name},\n\nThe assignment with the identifier {job.ArticleCode} previously allocated to you has been withdrawn. The reason is as below.\n\n{result.Reason}\n\nIf you have any further questions, please contact us at {pm}.\n\nBest regards,\nVendor Management Team"), ct);
        }

        if (result.Vendor is { } vendor)
        {
            if (await details.ContactAsync(vendor, ct) is { } to && await contacts.EmailOfAsync(to.UserId, ct) is { } email)
            {
                var what = job.IsPartnerAllocated ? "The work is done in the system of the customer. You can see the details here" : "Please sign in to retrieve and start working on it";
                await emails.SendAsync(new EmailMessage(email, $"{title.Customer}: Assignment available for download ({job.ArticleCode})", $"Dear {to.Name},\n\nWe have a new assignment for you. {what}: {contacts.WebAddress}/assignments\n\nIf you have any further questions, please contact us at {pm}.\n\nBest regards,\nVendor Management Team"), ct);
            }

            return;
        }

        // A withdrawn job needs nobody.
        if (pm is not null && result.Before is null)
        {
            var (subject, text) = job.NeedCode == "full"
                ? ($"{title.Customer}: ({job.ArticleCode}) Manual Allocation due to Full Vendor Capacity", "The file could not be allocated automatically since all mapped vendors have reached full capacity. Hence, it has been moved to manual allocation.")
                : ($"{title.Customer}: Assignment available for allocation ({job.ArticleCode})", "A new file is ready for manual allocation.");
            await emails.SendAsync(new EmailMessage(pm, subject, $"{text}\n\nPlease sign in to allocate it: {contacts.WebAddress}/jobs/{job.RecordKey}\n\nVendor Management Team"), ct);
        }
    }
}

/// <summary>Ends a transaction without keeping anything.</summary>
internal sealed class StoppedException : Exception;

internal static class StoppedExtensions
{
    public static async Task ContinueWithStop(this Task work)
    {
        try
        {
            await work;
        }
        catch (StoppedException)
        {
            // The transaction was rolled back on purpose.
        }
    }
}
