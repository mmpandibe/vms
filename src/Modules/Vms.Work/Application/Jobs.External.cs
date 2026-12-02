using Microsoft.EntityFrameworkCore;
using Vms.Contracts;
using Vms.Security.Data;
using Vms.Shared;
using Vms.Work.Data;
using Vms.Work.Domain;

namespace Vms.Work.Application;

/// <summary>Jobs from other systems. The module of external systems has checked who calls.</summary>
public sealed partial class Jobs
{
    public async Task<(string? Key, string? Problem)> CreateAsync(ExternalJob job, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(job);
        if (await setup.TitleAsync(job.TitleId, ct) is not { } title)
        {
            return (null, "title-unknown");
        }

        if (await db.Jobs.AnyAsync(j => j.ClientId == job.ClientId && j.ExternalId == job.ExternalId, ct))
        {
            return (null, "external-id-used");
        }

        // An unknown service has no units of its own, so the unit only has to exist.
        var unit = job.Unit;
        if (!job.ServiceKnown)
        {
            unit = lists.Get("capacityUnits:" + job.Service) is [var first, ..] ? first.Code : job.Unit;
        }

        if (await ProblemAsync(title, job.Service, job.Article, job.Units, unit, job.Due, job.Priority, ct) is { } problem)
        {
            return (null, problem == "due-day" && job.Due < calendar.DayOf(Now) ? "due-past" : problem);
        }

        if (job.Complexity is { } level && level is < 1 or > 3)
        {
            return (null, "complexity");
        }

        Job? made = null;
        var ok = await session.TryUniqueAsync(
            db,
            async token =>
            {
                made = new Job
                {
                    Id = SequentialId.Create(clock.GetUtcNow()),
                    RecordKey = await keys.NextAsync("JOB", token),
                    TitleId = job.TitleId,
                    ServiceCode = job.Service,
                    ArticleCode = job.Article,
                    ComplexityLevel = (byte)(job.Complexity ?? title.Complexity),
                    Units = job.Units,
                    UnitCode = unit,
                    State = JobState.Received,
                    NeedCode = !job.ServiceKnown ? "service" : job.ByPartner ? "partner" : "files",
                    PriorityCode = job.Priority,
                    DueOn = job.Due,
                    DueAt = calendar.EndOf(job.Due),
                    ClientId = job.ClientId,
                    ExternalId = job.ExternalId,
                    IsPartnerAllocated = job.ByPartner,
                    CreatedAt = Now,
                    CreatedByUserId = WellKnown.SystemUser,
                };
                db.Jobs.Add(made);
                await ChangeAsync(made, JobState.Received, "None", WellKnown.SystemUser, "external", null, token);
                await audit.WriteAsync(new AuditEvent("job.add", RecordType, made.Id) { ActorUserId = WellKnown.SystemUser, Purpose = "external" }, token);
            },
            ct);
        return ok ? (made!.RecordKey, null) : (null, "external-id-used");
    }

    public async Task<string?> AddFileAsync(Guid clientId, string externalId, string fileName, byte[] content, bool last, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(content);
        if (await OfClientAsync(clientId, externalId, ct) is not { } seen)
        {
            return "not-found";
        }

        if (await KeepFileAsync(seen.Job, seen.Title, WellKnown.SystemUser, fileName, content, ct) is { } problem)
        {
            return problem;
        }

        if (!last || seen.Job.IsPartnerAllocated)
        {
            return null;
        }

        Job? job = null;
        Allocated? result = null;
        await session.RunAsync(
            async token =>
            {
                await session.JoinAsync(db, token);
                await QueueAsync(seen.Job.ServiceCode, token);
                if (await LockAsync(seen.Job.Id, token) is { State: JobState.Received } row)
                {
                    job = row;
                    result = await AllocateAsync(row, seen.Title, WellKnown.SystemUser, token);
                }
            },
            ct);
        if (job is not null)
        {
            await TellAsync(job, seen.Title, result!, ct);
        }

        return null;
    }

    public async Task<string?> AllocatedAsync(Guid clientId, string externalId, Guid vendorId, CancellationToken ct)
    {
        if (await OfClientAsync(clientId, externalId, ct) is not { } seen)
        {
            return "not-found";
        }

        string? problem = null;
        Job? job = null;
        Allocated? result = null;
        await session.RunAsync(
            async token =>
            {
                await session.JoinAsync(db, token);
                await QueueAsync(seen.Job.ServiceCode, token);
                var row = (await LockAsync(seen.Job.Id, token))!;
                if (!row.IsPartnerAllocated || row.State is not (JobState.Received or JobState.Assigned or JobState.InProgress))
                {
                    problem = "job-state";
                    return;
                }

                if (row.VendorId == vendorId)
                {
                    return;
                }

                var before = row.VendorId;
                if (before is not null)
                {
                    await EndAsync(row, "reassigned", token);
                }

                // It is recorded as it is. The days are booked when the units allow it, also above the capacity.
                var candidate = (await CandidatesAsync(row, seen.Title, token)).FirstOrDefault(c => c.VendorId == vendorId);
                var plan = candidate is null ? null : CapacityPlan.For(row.Units, candidate.Days, true);
                await TakeAsync(row, vendorId, plan ?? [], "external", null, WellKnown.SystemUser, null, before is not null, token);
                job = row;
                result = new Allocated(vendorId, before, "The other system chose another vendor.");
            },
            ct);
        if (job is not null)
        {
            await TellAsync(job, seen.Title, result!, ct);
        }

        return problem;
    }

    public async Task<string?> CompletedAsync(Guid clientId, string externalId, CancellationToken ct)
    {
        if (await OfClientAsync(clientId, externalId, ct) is not { } seen)
        {
            return "not-found";
        }

        string? problem = "job-state";
        await session.RunAsync(
            async token =>
            {
                await session.JoinAsync(db, token);
                var row = (await LockAsync(seen.Job.Id, token))!;
                if (!row.IsPartnerAllocated || row.State is not (JobState.Assigned or JobState.InProgress))
                {
                    return;
                }

                row.UnitsFinal = row.Units;
                await EndAsync(row, "completed", token, true);
                await ChangeAsync(row, JobState.Completed, null, WellKnown.SystemUser, "external", null, token);
                await audit.WriteAsync(new AuditEvent("job.complete", RecordType, row.Id) { ActorUserId = WellKnown.SystemUser, Purpose = "external" }, token);
                problem = null;
            },
            ct);
        return problem;
    }

    public async Task<string?> WithdrawnAsync(Guid clientId, string externalId, string reason, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(reason);
        if (await OfClientAsync(clientId, externalId, ct) is not { } seen)
        {
            return "not-found";
        }

        string? problem = "job-state";
        Guid? before = null;
        Job? job = null;
        await session.RunAsync(
            async token =>
            {
                await session.JoinAsync(db, token);
                await QueueAsync(seen.Job.ServiceCode, token);
                var row = (await LockAsync(seen.Job.Id, token))!;
                if (row.State is JobState.Completed or JobState.Withdrawn)
                {
                    return;
                }

                before = row.VendorId;
                await StopAsync(row, WellKnown.SystemUser, reason, true, "external", token);
                job = row;
                problem = null;
            },
            ct);
        if (job is not null)
        {
            await DropDraftsAsync(job, WellKnown.SystemUser);
        }

        if (problem is null && before is not null)
        {
            await TellAsync(seen.Job, seen.Title, new Allocated(null, before, reason), ct);
        }

        return problem;
    }

    public async Task<ExternalStatus?> FindAsync(Guid clientId, string externalId, CancellationToken ct) =>
        await OfClientAsync(clientId, externalId, ct) is { Job: var job }
            ? new ExternalStatus(job.RecordKey, job.State, job.VendorId, job.DueOn, await db.StateChanges.Where(c => c.JobId == job.Id).MaxAsync(c => c.ChangedAt, ct))
            : null;

    private async Task<(Job Job, JobTitle Title)?> OfClientAsync(Guid clientId, string externalId, CancellationToken ct) =>
        await db.Jobs.AsNoTracking().SingleOrDefaultAsync(j => j.ClientId == clientId && j.ExternalId == externalId, ct) is { } job && await setup.TitleAsync(job.TitleId, ct) is { } title ? (job, title) : null;

    private Task PublishAsync(string type, Job job, CancellationToken ct) =>
        job is { ClientId: { } client, ExternalId: { } external } ? events.PublishAsync(type, new JobEvent(client, external, job.RecordKey, job.State, job.VendorId), ct) : Task.CompletedTask;
}
