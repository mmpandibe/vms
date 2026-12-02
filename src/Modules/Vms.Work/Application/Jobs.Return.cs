using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Vms.Contracts;
using Vms.Security;
using Vms.Shared;
using Vms.Work.Data;
using Vms.Work.Domain;

namespace Vms.Work.Application;

/// <summary>Amount: in the unit of the job. ThresholdAmount: in the unit of the threshold, when it is another one.</summary>
public sealed record SendBody(decimal? Amount, decimal? ThresholdAmount, string? Reason);

public sealed record ReasonBody(string? Reason);

public sealed record QcBody(bool Pass, string? Remark, DateOnly? DueOn, string? Version);

public sealed record ThresholdBody(bool Approve, string? Remark, string? Version);

public sealed record WithdrawBody(string? Reason, bool Permanent, string? Version);

/// <summary>What the vendor gives back: results, checks, threshold, rejection and withdrawal.</summary>
public sealed partial class Jobs
{
    private const int MaxResults = 20;
    private static readonly string[] WithVendor = [JobState.Assigned, JobState.InProgress, JobState.Returned];

    /// <summary>A file of the result. It can be replaced until it is sent. Problems: not-found, result-name, result-type, job-file-size, job-files, or a file problem.</summary>
    public async Task<string?> AddResultAsync(ICurrentUser me, string key, string fileName, byte[] content, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        ArgumentNullException.ThrowIfNull(content);
        if (await MyJobAsync(me, key, ct) is not { IsPartnerAllocated: false } job || await setup.TitleAsync(job.TitleId, ct) is not { } title)
        {
            return "not-found";
        }

        var rule = await setup.UploadRuleAsync(title.CustomerId, job.ServiceCode, ct);
        if (ResultName.Problem(fileName, job.ArticleCode, rule.Pattern, rule.Types) is { } wrong)
        {
            return wrong;
        }

        if (content.LongLength > rule.MaxBytes)
        {
            return "job-file-size";
        }

        // A file with the same name replaces the one before.
        var mine = await DraftsAsync(job, ct);
        var same = mine.Where(m => string.Equals(m.Name, fileName, StringComparison.OrdinalIgnoreCase)).ToList();
        if (mine.Count - same.Count >= MaxResults)
        {
            return "job-files";
        }

        var saved = await documents.SaveAsync(new NewDocument(RecordType, job.Id, WellKnown.OrganizationSubject, DocumentKind.JobFile, fileName, content, me.UserId), ct);
        if (saved.Id is not { } document)
        {
            return saved.Problem == "file-type" ? "job-file-type" : saved.Problem;
        }

        var ok = false;
        try
        {
            await session.RunAsync(
                async token =>
                {
                    await session.JoinAsync(db, token);
                    if (await LockAsync(job.Id, token) is not { } row || row.VendorId != job.VendorId || row.RoundNo != job.RoundNo || !WithVendor.Contains(row.State))
                    {
                        return;
                    }

                    var old = same.Select(s => s.File).ToList();
                    await db.Files.Where(f => old.Contains(f.Id)).ExecuteDeleteAsync(token);
                    db.Files.Add(new JobFile { Id = SequentialId.Create(clock.GetUtcNow()), JobId = job.Id, DocumentId = document, DirectionCode = "out", RoundNo = row.RoundNo });
                    if (row.State == JobState.Assigned)
                    {
                        await ChangeAsync(row, JobState.InProgress, null, me.UserId, "upload", null, token);
                    }

                    await db.SaveChangesAsync(token);
                    await audit.WriteAsync(new AuditEvent("job.result", RecordType, job.Id) { ActorUserId = me.UserId }, token);
                    ok = true;
                },
                ct);
        }
        finally
        {
            if (!ok)
            {
                await documents.RemoveAsync(document, WellKnown.OrganizationSubject, me.UserId, CancellationToken.None);
            }
        }

        foreach (var s in ok ? same : [])
        {
            await documents.RemoveAsync(s.Document, WellKnown.OrganizationSubject, me.UserId, CancellationToken.None);
        }

        return ok ? null : "not-found";
    }

    public async Task<bool> RemoveResultAsync(ICurrentUser me, string key, Guid file, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        if (await MyJobAsync(me, key, ct) is not { } job || (await DraftsAsync(job, ct)).FirstOrDefault(d => d.File == file) is not { File: not null } draft || draft.File != file)
        {
            return false;
        }

        var ok = false;
        await session.RunAsync(
            async token =>
            {
                await session.JoinAsync(db, token);
                if (await LockAsync(job.Id, token) is { } row && row.VendorId == job.VendorId && row.RoundNo == job.RoundNo && WithVendor.Contains(row.State))
                {
                    ok = await db.Files.Where(f => f.Id == file).ExecuteDeleteAsync(token) == 1;
                }
            },
            ct);
        if (ok)
        {
            await documents.RemoveAsync(draft.Document, WellKnown.OrganizationSubject, me.UserId, CancellationToken.None);
        }

        return ok;
    }

    /// <summary>Sends the result. Problems: not-found, no-result, units, threshold-amount, threshold-reason.</summary>
    public async Task<string?> SendAsync(ICurrentUser me, string key, SendBody b, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        ArgumentNullException.ThrowIfNull(b);
        if (await MyJobAsync(me, key, ct) is not { IsPartnerAllocated: false } seen || await setup.TitleAsync(seen.TitleId, ct) is not { } title)
        {
            return "not-found";
        }

        if (!IsAmount(b.Amount))
        {
            return "units";
        }

        // A threshold counts in its own unit, such as words, also when the job counts pages.
        var limit = title.ThresholdValue;
        var measured = title.ThresholdUnit == seen.UnitCode ? b.Amount : b.ThresholdAmount;
        if (limit is not null && !IsAmount(measured))
        {
            return "threshold-amount";
        }

        var over = limit is { } max && measured > max;
        var reason = b.Reason?.Trim() ?? string.Empty;
        if (over && reason.Length is < 3 or > 1000)
        {
            return "threshold-reason";
        }

        string? problem = "not-found";
        Job? job = null;
        var asked = false;
        await session.RunAsync(
            async token =>
            {
                await session.JoinAsync(db, token);

                // Counting every Xth file needs one at a time.
                await QueueAsync(seen.ServiceCode, token);
                if (await LockAsync(seen.Id, token) is not { } row || row.VendorId != seen.VendorId || !WithVendor.Contains(row.State))
                {
                    return;
                }

                if (!await db.Files.AnyAsync(f => f.JobId == row.Id && f.DirectionCode == "out" && f.RoundNo == row.RoundNo, token))
                {
                    problem = "no-result";
                    return;
                }

                var assignment = await db.Assignments.SingleAsync(a => a.JobId == row.Id && a.EndedAt == null, token);
                var first = !await db.Submissions.AnyAsync(s => s.JobId == row.Id, token);
                var submission = new Submission { Id = SequentialId.Create(clock.GetUtcNow()), JobId = row.Id, JobAssignmentId = assignment.Id, RoundNo = row.RoundNo, SubmittedAt = Now, UnitsActual = b.Amount!.Value, IsLate = Now > row.DueAt };
                row.IsQcNeeded = !first || await DrawsQcAsync(row, token);
                db.Submissions.Add(submission);
                asked = await ThresholdAsync(row, title, submission, assignment.SubjectId, over ? measured : null, reason, token);

                // The days after today are free again.
                var today = calendar.DayOf(Now);
                await db.Reservations.Where(r => r.JobAssignmentId == assignment.Id && r.WorkDate > today).ExecuteDeleteAsync(token);
                await ChangeAsync(row, JobState.Submitted, null, me.UserId, null, null, token);
                await audit.WriteAsync(new AuditEvent("job.submit", RecordType, row.Id) { ActorUserId = me.UserId }, token);
                await PublishAsync("job.submitted", row, token);
                if (row.IsQcNeeded)
                {
                    await ChangeAsync(row, JobState.InQc, null, WellKnown.SystemUser, null, null, token);
                }
                else
                {
                    await FinishAsync(row, WellKnown.SystemUser, token);
                }

                job = row;
                problem = null;
            },
            ct);
        if (job is not null)
        {
            await TellVendorAsync(job, title, $"{title.Customer}: Assignment submitted ({job.ArticleCode})", $"This is to confirm that the assignment with {job.ArticleCode} has been submitted by you.", ct);
            if (asked && await contacts.EmailOfAsync(title.PmUserId, ct) is { } pm)
            {
                await emails.SendAsync(new EmailMessage(pm, $"{title.Customer}: Threshold Value Exceeded ({job.ArticleCode})", $"In {job.ArticleCode}, the threshold value has been exceeded. The reason entered by the vendor is as below.\n\n{reason}\n\nPlease check with the customer and decide: {contacts.WebAddress}/jobs/{job.RecordKey}\n\nVendor Management Team"), ct);
            }
        }

        return problem;
    }

    /// <summary>The vendor does not take the job (RET-02). Problems: not-found, reason.</summary>
    public async Task<string?> RejectAsync(ICurrentUser me, string key, ReasonBody b, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        ArgumentNullException.ThrowIfNull(b);
        var reason = b.Reason?.Trim() ?? string.Empty;
        if (reason.Length is < 3 or > 1000)
        {
            return "reason";
        }

        if (await MyJobAsync(me, key, ct) is not { IsPartnerAllocated: false } seen || await setup.TitleAsync(seen.TitleId, ct) is not { } title)
        {
            return "not-found";
        }

        Job? job = null;
        Allocated? result = null;
        await session.RunAsync(
            async token =>
            {
                await session.JoinAsync(db, token);
                await QueueAsync(seen.ServiceCode, token);

                // A returned job was already worked on, so it is corrected or a person gives it to somebody else.
                if (await LockAsync(seen.Id, token) is not { State: JobState.Assigned or JobState.InProgress } row || row.VendorId != seen.VendorId)
                {
                    return;
                }

                var subject = await details.SubjectAsync(row.VendorId!.Value, token);
                await EndAsync(row, "rejected", token);
                await ChangeAsync(row, JobState.Received, null, me.UserId, "rejected", (subject, reason), token);
                await audit.WriteAsync(new AuditEvent("job.reject", RecordType, row.Id) { ActorUserId = me.UserId }, token);
                result = await AllocateAsync(row, title, WellKnown.SystemUser, token);
                job = row;
            },
            ct);
        if (job is null)
        {
            return "not-found";
        }

        await DropDraftsAsync(job, me.UserId);
        if (result!.Vendor is not null)
        {
            await TellAsync(job, title, result, ct);
        }
        else
        {
            await TellStaffAsync(job, title, $"{title.Customer}: Assignment rejected ({job.ArticleCode})", "A vendor rejected the assignment, and no other vendor could be chosen by the rules. The reason is as below.\n\n" + reason, ct);
        }

        return null;
    }

    /// <summary>Problems: not-found, job-state, changed-elsewhere, reason, due-day.</summary>
    public async Task<string?> CheckAsync(ICurrentUser me, string key, QcBody b, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        ArgumentNullException.ThrowIfNull(b);
        var remark = b.Remark?.Trim() ?? string.Empty;
        if (remark.Length > 2000 || (!b.Pass && remark.Length < 3))
        {
            return "reason";
        }

        var today = calendar.DayOf(Now);
        if (b is { Pass: false, DueOn: { } day } && (day < today || day > today.AddDays(365)))
        {
            return "due-day";
        }

        if (await VisibleAsync(me, key, ct) is not { } seen || !await ChecksAsync(me, seen.Title, ct))
        {
            return "not-found";
        }

        string? problem = null;
        Job? job = null;
        await session.RunAsync(
            async token =>
            {
                await session.JoinAsync(db, token);
                var row = (await LockAsync(seen.Job.Id, token))!;
                if (row.State != JobState.InQc)
                {
                    problem = "job-state";
                    return;
                }

                if (b.Version != Convert.ToBase64String(row.RowVersion))
                {
                    problem = "changed-elsewhere";
                    return;
                }

                var submission = await db.Submissions.Where(s => s.JobId == row.Id).OrderByDescending(s => s.RoundNo).FirstAsync(token);
                var subject = await details.SubjectAsync(row.VendorId!.Value, token);
                var check = new QcCheck { Id = SequentialId.Create(clock.GetUtcNow()), SubmissionId = submission.Id, SubjectId = subject, ResultCode = b.Pass ? "passed" : "failed", ByUserId = me.UserId, CheckedAt = Now };
                check.RemarkEnc = remark.Length == 0 ? null : await pii.ProtectAsync(remark, RemarkPlace(check), token);
                db.Checks.Add(check);
                await audit.WriteAsync(new AuditEvent("job.qc", RecordType, row.Id) { ActorUserId = me.UserId, Purpose = check.ResultCode }, token);
                if (b.Pass)
                {
                    await PublishAsync("job.qc-passed", row, token);
                    await FinishAsync(row, me.UserId, token);
                }
                else
                {
                    row.RoundNo++;
                    if (b.DueOn is { } due)
                    {
                        row.DueOn = due;
                        row.DueAt = calendar.EndOf(due);
                    }

                    await ChangeAsync(row, JobState.Returned, null, me.UserId, "qc", (subject, remark), token);
                }

                job = row;
            },
            ct);
        if (job is not null && !b.Pass)
        {
            await TellVendorAsync(job, seen.Title, $"{seen.Title.Customer}: Assignment returned ({job.ArticleCode})", $"The quality check found points to correct in {job.ArticleCode}. Please sign in, read the remarks and send a new version.", ct);
        }

        return problem;
    }

    /// <summary>The Project Manager decides about the amount above the threshold (RET-04).</summary>
    public async Task<string?> DecideThresholdAsync(ICurrentUser me, string key, ThresholdBody b, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        ArgumentNullException.ThrowIfNull(b);
        var remark = b.Remark?.Trim() ?? string.Empty;
        if (remark.Length > 1000 || (!b.Approve && remark.Length < 3))
        {
            return "reason";
        }

        if (await VisibleAsync(me, key, ct) is not { } seen || !await ManagesAsync(me, seen.Title, ct))
        {
            return "not-found";
        }

        string? problem = null;
        await session.RunAsync(
            async token =>
            {
                await session.JoinAsync(db, token);
                var row = (await LockAsync(seen.Job.Id, token))!;
                var request = await db.Thresholds.SingleOrDefaultAsync(t => t.JobId == row.Id && t.DecisionCode == null, token);
                if (request is null || row.State is JobState.Withdrawn)
                {
                    problem = "job-state";
                    return;
                }

                if (b.Version != Convert.ToBase64String(row.RowVersion))
                {
                    problem = "changed-elsewhere";
                    return;
                }

                request.DecisionCode = b.Approve ? "approved" : "declined";
                request.DecidedByUserId = me.UserId;
                request.DecidedAt = Now;
                request.RemarkEnc = remark.Length == 0 ? null : await pii.ProtectAsync(remark, ThresholdPlace(request, "RemarkEnc"), token);
                row.ThresholdState = b.Approve ? "Approved" : "Declined";
                await db.SaveChangesAsync(token);
                await audit.WriteAsync(new AuditEvent("job.threshold", RecordType, row.Id) { ActorUserId = me.UserId, Purpose = request.DecisionCode }, token);
                if (row.State == JobState.ThresholdHold)
                {
                    await FinishAsync(row, me.UserId, token);
                }
            },
            ct);
        if (problem is null)
        {
            await TellVendorAsync(seen.Job, seen.Title, $"{seen.Title.Customer}: Threshold decision ({seen.Job.ArticleCode})", b.Approve ? $"The amount above the threshold was approved for {seen.Job.ArticleCode}." : $"The amount above the threshold was not approved for {seen.Job.ArticleCode}. The reason is as below.\n\n{remark}", ct);
        }

        return problem;
    }

    /// <summary>The Project Manager takes the job back, for good or for somebody else (RET-05).</summary>
    public async Task<string?> WithdrawAsync(ICurrentUser me, string key, WithdrawBody b, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        ArgumentNullException.ThrowIfNull(b);
        var reason = b.Reason?.Trim() ?? string.Empty;
        if (reason.Length is < 3 or > 1000)
        {
            return "reason";
        }

        if (await VisibleAsync(me, key, ct) is not { } seen || !await ManagesAsync(me, seen.Title, ct))
        {
            return "not-found";
        }

        string? problem = null;
        Guid? before = null;
        Job? job = null;
        await session.RunAsync(
            async token =>
            {
                await session.JoinAsync(db, token);
                await QueueAsync(seen.Job.ServiceCode, token);
                var row = (await LockAsync(seen.Job.Id, token))!;
                if (row.IsPartnerAllocated || row.State is JobState.Completed or JobState.Withdrawn || (!b.Permanent && row.VendorId is null))
                {
                    problem = "job-state";
                    return;
                }

                if (b.Version != Convert.ToBase64String(row.RowVersion))
                {
                    problem = "changed-elsewhere";
                    return;
                }

                before = row.VendorId;
                await StopAsync(row, me.UserId, reason, b.Permanent, "withdrawn", token);
                job = row;
            },
            ct);
        if (job is not null)
        {
            await DropDraftsAsync(job, me.UserId);
            if (before is not null)
            {
                await TellAsync(job, seen.Title, new Allocated(null, before, reason), ct);
            }
        }

        return problem;
    }

    /// <summary>What the detail page shows about results.</summary>
    private async Task<(object? Result, bool Waiting)> ResultAsync(ICurrentUser me, Job job, bool files, CancellationToken ct)
    {
        var submissions = await db.Submissions.AsNoTracking().Where(s => s.JobId == job.Id).OrderByDescending(s => s.RoundNo).ToListAsync(ct);
        if (submissions.Count == 0)
        {
            return (null, false);
        }

        var ids = submissions.Select(s => s.Id).ToList();
        var checks = await db.Checks.AsNoTracking().Where(c => ids.Contains(c.SubmissionId)).ToListAsync(ct);
        var request = await db.Thresholds.AsNoTracking().Where(t => t.JobId == job.Id && t.DecisionCode != "replaced").OrderByDescending(t => t.Id).FirstOrDefaultAsync(ct);
        var names = await people.NamesAsync(me.UserId, [.. checks.Select(c => c.ByUserId).Concat(request?.DecidedByUserId is { } d ? [d] : Array.Empty<Guid>()).Distinct()], ct);
        var rounds = new List<object>();
        foreach (var s in submissions)
        {
            var check = checks.Find(c => c.SubmissionId == s.Id);
            rounds.Add(new
            {
                Round = s.RoundNo,
                s.SubmittedAt,
                s.UnitsActual,
                s.IsLate,
                Files = files ? await OutFilesAsync(job.Id, s.RoundNo, ct) : [],
                Check = check is null ? null : new { Passed = check.ResultCode == "passed", check.CheckedAt, By = names.GetValueOrDefault(check.ByUserId), Remark = check.RemarkEnc is null ? null : await pii.UnprotectAsync(check.RemarkEnc, RemarkPlace(check), ct) },
            });
        }

        return (new
        {
            Rounds = rounds,
            job.UnitsFinal,
            job.IsQcNeeded,
            Threshold = request is null ? null : new
            {
                request.RequestedValue,
                request.LimitValue,
                UnitName = NameIn("workUnits", request.UnitCode),
                Reason = await pii.UnprotectAsync(request.ReasonEnc, ThresholdPlace(request, "ReasonEnc"), ct),
                Decision = request.DecisionCode,
                By = request.DecidedByUserId is { } by ? names.GetValueOrDefault(by) : null,
                Remark = request.RemarkEnc is null ? null : await pii.UnprotectAsync(request.RemarkEnc, ThresholdPlace(request, "RemarkEnc"), ct),
            },
        }, request is { DecisionCode: null });
    }

    /// <summary>The remarks of the last check, for the vendor who corrects.</summary>
    private async Task<string?> LastRemarkAsync(Job job, CancellationToken ct)
    {
        var check = await (from c in db.Checks.AsNoTracking() join s in db.Submissions.AsNoTracking() on c.SubmissionId equals s.Id where s.JobId == job.Id && s.RoundNo == job.RoundNo - 1 && c.ResultCode == "failed" select c).SingleOrDefaultAsync(ct);
        return check?.RemarkEnc is { } remark ? await pii.UnprotectAsync(remark, RemarkPlace(check), ct) : null;
    }

    private static bool IsAmount(decimal? value) => value is > 0 and <= 100_000_000 && decimal.Round(value.Value, 2) == value;

    private static PiiLocation RemarkPlace(QcCheck c) => new("work.QcCheck", "RemarkEnc", c.Id, c.SubjectId, DataGroup.Communication);

    private static PiiLocation ThresholdPlace(ThresholdRequest t, string column) => new("work.ThresholdRequest", column, t.Id, t.SubjectId, DataGroup.Communication);

    private async Task<List<(Guid? File, Guid Document, string Name)>> DraftsAsync(Job job, CancellationToken ct)
    {
        var result = new List<(Guid? File, Guid Document, string Name)>();
        foreach (var f in await db.Files.AsNoTracking().Where(f => f.JobId == job.Id && f.DirectionCode == "out" && f.RoundNo == job.RoundNo).OrderBy(f => f.Id).ToListAsync(ct))
        {
            result.Add((f.Id, f.DocumentId, (await documents.FindAsync(f.DocumentId, WellKnown.OrganizationSubject, ct))?.FileName ?? string.Empty));
        }

        return result;
    }

    private async Task<List<object>> OutFilesAsync(Guid job, int round, CancellationToken ct)
    {
        var result = new List<object>();
        foreach (var f in await db.Files.AsNoTracking().Where(f => f.JobId == job && f.DirectionCode == "out" && f.RoundNo == round).OrderBy(f => f.Id).ToListAsync(ct))
        {
            if (await documents.FindAsync(f.DocumentId, WellKnown.OrganizationSubject, ct) is { } info)
            {
                result.Add(new { f.Id, Name = info.FileName, Size = info.SizeBytes });
            }
        }

        return result;
    }

    /// <summary>By the rule of the title: none, all, every Xth, or random.</summary>
    private async Task<bool> DrawsQcAsync(Job job, CancellationToken ct)
    {
        var rule = await setup.RuleAsync(job.TitleId, job.ServiceCode, ct);
        if (rule is { Qc: "every", QcEvery: { } every })
        {
            var before = await (from s in db.Submissions join j in db.Jobs on s.JobId equals j.Id where j.TitleId == job.TitleId && j.ServiceCode == job.ServiceCode select s.JobId).Distinct().CountAsync(ct);
            return (before + 1) % every == 0;
        }

        return rule?.Qc switch
        {
            "all" => true,
            "random" => RandomNumberGenerator.GetInt32(rule.QcEvery ?? 1) == 0,
            _ => false,
        };
    }

    /// <summary>Keeps what the vendor says about the amount. True when somebody must decide.</summary>
    private async Task<bool> ThresholdAsync(Job job, JobTitle title, Submission submission, Guid subject, decimal? over, string reason, CancellationToken ct)
    {
        foreach (var open in await db.Thresholds.Where(t => t.JobId == job.Id && t.DecisionCode == null).ToListAsync(ct))
        {
            open.DecisionCode = "replaced";
        }

        if (over is not { } value)
        {
            job.ThresholdState = "None";
            return false;
        }

        if (await db.Thresholds.AnyAsync(t => t.JobId == job.Id && t.DecisionCode == "approved" && t.UnitCode == title.ThresholdUnit && t.RequestedValue >= value, ct))
        {
            job.ThresholdState = "Approved";
            return false;
        }

        var request = new ThresholdRequest { Id = SequentialId.Create(clock.GetUtcNow()), JobId = job.Id, SubmissionId = submission.Id, SubjectId = subject, UnitCode = title.ThresholdUnit!, LimitValue = title.ThresholdValue!.Value, RequestedValue = value, ReasonEnc = null! };
        request.ReasonEnc = await pii.ProtectAsync(reason, ThresholdPlace(request, "ReasonEnc"), ct);
        db.Thresholds.Add(request);
        job.ThresholdState = "Waiting";
        return true;
    }

    /// <summary>The check is done or not needed. A waiting threshold holds the job.</summary>
    private async Task FinishAsync(Job job, Guid by, CancellationToken ct)
    {
        if (job.ThresholdState == "Waiting")
        {
            await ChangeAsync(job, JobState.ThresholdHold, null, by, null, null, ct);
            return;
        }

        var sent = await db.Submissions.Where(s => s.JobId == job.Id).OrderByDescending(s => s.RoundNo).Select(s => s.UnitsActual).FirstAsync(ct);
        job.UnitsFinal = sent;
        if (job.ThresholdState == "Declined" && await db.Thresholds.Where(t => t.JobId == job.Id && t.DecisionCode == "declined").OrderByDescending(t => t.Id).FirstOrDefaultAsync(ct) is { } declined)
        {
            // In another unit the planned amount of the job counts.
            job.UnitsFinal = Math.Min(sent, declined.UnitCode == job.UnitCode ? declined.LimitValue : job.Units);
        }

        await EndAsync(job, "completed", ct, true);
        await ChangeAsync(job, JobState.Completed, null, by, null, null, ct);
        await audit.WriteAsync(new AuditEvent("job.complete", RecordType, job.Id) { ActorUserId = by }, ct);
        await PublishAsync("job.completed", job, ct);
    }

    /// <summary>Takes a job away from its vendor, for good or to a person.</summary>
    private async Task StopAsync(Job row, Guid by, string reason, bool permanent, string code, CancellationToken ct)
    {
        var subject = WellKnown.OrganizationSubject;
        if (row.VendorId is { } vendor)
        {
            subject = await details.SubjectAsync(vendor, ct);
            await EndAsync(row, "withdrawn", ct);
        }

        foreach (var open in await db.Thresholds.Where(t => t.JobId == row.Id && t.DecisionCode == null).ToListAsync(ct))
        {
            open.DecisionCode = "replaced";
        }

        row.ThresholdState = "None";
        row.NeedCode = permanent ? null : "withdrawn";
        await ChangeAsync(row, permanent ? JobState.Withdrawn : JobState.NeedsPerson, null, by, code, (subject, reason), ct);
        await reminders.CancelAsync(RecordType, row.Id, ct);
        if (!permanent)
        {
            await reminders.PlanAsync(ReminderManual, RecordType, row.Id, calendar.AddWorkingDays(Now, 2), ct);
        }

        await audit.WriteAsync(new AuditEvent("job.withdraw", RecordType, row.Id) { ActorUserId = by, Purpose = permanent ? "permanent" : "again" }, ct);
        if (permanent)
        {
            await PublishAsync("job.withdrawn", row, ct);
        }
    }

    /// <summary>Files that were uploaded but never sent do not stay when the job goes to somebody else.</summary>
    private async Task DropDraftsAsync(Job job, Guid by)
    {
        var sent = await db.Submissions.AsNoTracking().Where(s => s.JobId == job.Id).Select(s => s.RoundNo).ToListAsync(CancellationToken.None);
        var drafts = await db.Files.AsNoTracking().Where(f => f.JobId == job.Id && f.DirectionCode == "out" && f.RoundNo < job.RoundNo && !sent.Contains(f.RoundNo)).ToListAsync(CancellationToken.None);
        if (drafts.Count == 0)
        {
            return;
        }

        var ids = drafts.Select(d => d.Id).ToList();
        await session.RunAsync(
            async token =>
            {
                await session.JoinAsync(db, token);
                await db.Files.Where(f => ids.Contains(f.Id)).ExecuteDeleteAsync(token);
            },
            CancellationToken.None);
        foreach (var d in drafts)
        {
            await documents.RemoveAsync(d.DocumentId, WellKnown.OrganizationSubject, by, CancellationToken.None);
        }
    }

    /// <summary>People of the unit, and the Project Manager of the title.</summary>
    private async Task<bool> ChecksAsync(ICurrentUser me, JobTitle title, CancellationToken ct)
    {
        if (!await permissions.CanAsync(me.UserId, "jobs.qc", ct))
        {
            return false;
        }

        foreach (var role in UnitRoles)
        {
            if ((await units.OfAsync(me.UserId, role, ct)).Contains(title.UnitId))
            {
                return true;
            }
        }

        return title.PmUserId == me.UserId && (await units.OfAsync(me.UserId, "ProjectManager", ct)).Contains(title.UnitId);
    }

    private async Task TellVendorAsync(Job job, JobTitle title, string subject, string text, CancellationToken ct)
    {
        if (job.VendorId is { } vendor && await details.ContactAsync(vendor, ct) is { } to && await contacts.EmailOfAsync(to.UserId, ct) is { } email)
        {
            var pm = await contacts.EmailOfAsync(title.PmUserId, ct);
            await emails.SendAsync(new EmailMessage(email, subject, $"Dear {to.Name},\n\n{text}\n\n{contacts.WebAddress}/assignments\n\nIf you have any further questions, please contact us at {pm}.\n\nBest regards,\nVendor Management Team"), ct);
        }
    }

    private async Task TellStaffAsync(Job job, JobTitle title, string subject, string text, CancellationToken ct)
    {
        var to = new HashSet<string>(await units.EmailsAsync(title.UnitId, "BuHead", ct));
        foreach (var user in title.AccountManagerUserId is { } manager ? [title.PmUserId, manager] : new[] { title.PmUserId })
        {
            if (await contacts.EmailOfAsync(user, ct) is { } email)
            {
                to.Add(email);
            }
        }

        foreach (var email in to)
        {
            await emails.SendAsync(new EmailMessage(email, subject, $"{text}\n\nPlease sign in to allocate it: {contacts.WebAddress}/jobs/{job.RecordKey}\n\nVendor Management Team"), ct);
        }
    }
}
