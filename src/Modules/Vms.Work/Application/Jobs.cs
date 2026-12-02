using System.IO.Compression;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Vms.Contracts;
using Vms.Security;
using Vms.Security.Data;
using Vms.Shared;
using Vms.Work.Data;
using Vms.Work.Domain;

namespace Vms.Work.Application;

public sealed record JobSearch(string? Text, string? State, Guid? Title, int? Page);

/// <summary>Comes in the address, because the body is the file. It holds no personal data.</summary>
public sealed record NewJob(Guid? Title, string? Service, string? Article, decimal? Units, string? Unit, DateOnly? Due, string? Priority);

public sealed record AssignBody(Guid? VendorId, string? Reason, bool Over, string? Version);

public sealed record BulkBody(IReadOnlyList<string>? Keys, Guid? VendorId);

/// <summary>Jobs, their files and who may see them.</summary>
public sealed partial class Jobs(WorkDbContext db, DbSession session, RecordKeys keys, IPiiProtector pii, IAuditLog audit, IDocuments documents, IJobSetup setup, IRoster roster, IVendorSetup capacity, IVendorDetails details, IVendorProfiles profiles, IPermissions permissions, IUnits units, IPeople people, IContacts contacts, IEmails emails, IReminders reminders, IWorkCalendar calendar, IAssistant assistant, ICodeLists lists, IJobEvents events, IScores scores, TimeProvider clock) : IJobGateway, IJobAccess, IStartPart, IReport
{
    public const string RecordType = "work.Job";
    public const string ReminderManual = "manual-allocation";
    private const int PageSize = 25;
    private const int MaxZipJobs = 50;
    private const long MaxZipBytes = 100L * 1024 * 1024;
    private static readonly string[] UnitRoles = ["BuHead", "Manager", "TeamLeader"];
    private static readonly string[] Priorities = ["High", "Medium", "Low"];

    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    /// <summary>What a new job can be chosen from, and the titles to filter by.</summary>
    public async Task<object> OptionsAsync(ICurrentUser me, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        var visible = await TitlesAsync(me, ct);
        var mine = new List<JobTitle>();
        foreach (var t in visible.Where(t => t.IsOpen))
        {
            if (await ManagesAsync(me, t, ct))
            {
                mine.Add(t);
            }
        }

        return new
        {
            Titles = visible.Select(t => new { t.Id, t.Name, t.Customer }),
            OwnTitles = mine.Select(t => new { t.Id, t.Name, t.Customer }),
            Services = lists.Get("services").Select(s => new { s.Code, s.Name, Units = lists.Get("capacityUnits:" + s.Code) }),
        };
    }

    public async Task<object> SearchAsync(ICurrentUser me, JobSearch q, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        ArgumentNullException.ThrowIfNull(q);
        var titles = (await TitlesAsync(me, ct)).ToDictionary(t => t.Id);
        var ids = titles.Keys.ToList();
        var text = q.Text?.Trim() ?? string.Empty;
        var named = titles.Values.Where(t => t.Name.Contains(text, StringComparison.OrdinalIgnoreCase) || t.Customer.Contains(text, StringComparison.OrdinalIgnoreCase)).Select(t => t.Id).ToList();
        var rows = db.Jobs.AsNoTracking().Where(j => ids.Contains(j.TitleId) && (q.State == null || j.State == q.State) && (q.Title == null || j.TitleId == q.Title)
            && (text == string.Empty || j.RecordKey == text || j.ArticleCode.Contains(text) || named.Contains(j.TitleId)));
        var total = await rows.CountAsync(ct);
        var page = Math.Max(0, q.Page ?? 0);
        var found = await rows.OrderBy(j => j.DueAt).ThenBy(j => j.Id).Skip(page * PageSize).Take(PageSize).ToListAsync(ct);
        var lines = await details.LinesAsync(me.UserId, [.. found.Where(j => j.VendorId is not null).Select(j => j.VendorId!.Value).Distinct()], ct);
        await AuditReadAsync(me, "job.list", null, ct);
        return new
        {
            Total = total,
            Page = page,
            Pages = Math.Max(1, (total + PageSize - 1) / PageSize),
            Now,
            Jobs = found.Select(j => new
            {
                Key = j.RecordKey,
                Title = titles[j.TitleId].Name,
                titles[j.TitleId].Customer,
                Article = j.ArticleCode,
                Service = NameIn("services", j.ServiceCode),
                j.State,
                Label = JobState.Label(j.State),
                Need = j.State is JobState.NeedsPerson or JobState.Received ? j.NeedCode : null,
                Priority = j.PriorityCode,
                Vendor = j.VendorId is { } v ? lines.GetValueOrDefault(v)?.Name ?? "Vendor" : null,
                Due = j.DueAt,
            }),
        };
    }

    public async Task<object?> DetailAsync(ICurrentUser me, string key, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        if (await VisibleAsync(me, key, ct) is not { } seen)
        {
            return null;
        }

        var (job, title) = seen;
        var heads = await ManagesAsync(me, title, ct);
        var assigns = heads && !job.IsPartnerAllocated && IsAssignable(job.State);
        var withdraws = heads && !job.IsPartnerAllocated && job.State is not (JobState.Completed or JobState.Withdrawn);
        var candidates = assigns ? await CandidatesAsync(job, title, ct) : [];
        var log = await db.AllocationLogs.AsNoTracking().Where(l => l.JobId == job.Id).OrderByDescending(l => l.DecidedAt).ThenByDescending(l => l.Id).FirstOrDefaultAsync(ct);
        var weighed = log is null ? [] : System.Text.Json.JsonSerializer.Deserialize<List<Weighed>>(log.CandidatesJson) ?? [];
        var assignments = await db.Assignments.AsNoTracking().Where(a => a.JobId == job.Id).OrderBy(a => a.AssignedAt).ToListAsync(ct);
        var changes = await db.StateChanges.AsNoTracking().Where(c => c.JobId == job.Id).OrderByDescending(c => c.ChangedAt).ThenByDescending(c => c.Id).ToListAsync(ct);
        var lines = await details.LinesAsync(me.UserId, [.. candidates.Select(c => c.VendorId).Concat(weighed.Select(w => w.VendorId)).Concat(assignments.Select(a => a.VendorId)).Distinct()], ct);
        string Name(Guid vendor) => lines.GetValueOrDefault(vendor)?.Name ?? "Vendor";
        var names = await people.NamesAsync(me.UserId, [.. changes.Select(c => c.ByUserId).Append(title.PmUserId).Distinct()], ct);
        var activity = new List<object>();
        foreach (var c in changes)
        {
            activity.Add(new { At = c.ChangedAt, To = JobState.Label(c.ToState), Code = c.ReasonCode, By = names.GetValueOrDefault(c.ByUserId), Reason = c.ReasonEnc is null ? null : await pii.UnprotectAsync(c.ReasonEnc, ReasonPlace(c), ct) });
        }

        var (returned, thresholdWaits) = await ResultAsync(me, job, await permissions.CanAsync(me.UserId, "jobs.files", ct), ct);
        var mayOpen = await permissions.CanAsync(me.UserId, "jobs.files", ct);
        await AuditReadAsync(me, "job.view", job.Id, ct);
        return new
        {
            Key = job.RecordKey,
            Title = new { title.Id, title.Name, title.Customer },
            Pm = names.GetValueOrDefault(title.PmUserId),
            Article = job.ArticleCode,
            Service = NameIn("services", job.ServiceCode),
            Complexity = job.ComplexityLevel,
            job.Units,
            UnitName = NameIn("workUnits", job.UnitCode),
            job.State,
            Label = JobState.Label(job.State),
            Need = job.State is JobState.NeedsPerson or JobState.Received ? job.NeedCode : null,
            External = job.ExternalId,
            job.IsPartnerAllocated,
            Priority = job.PriorityCode,
            Due = job.DueAt,
            Now,
            Version = Convert.ToBase64String(job.RowVersion),
            Vendor = job.VendorId is { } v ? Name(v) : null,
            VendorId = job.VendorId,
            Files = await InFilesAsync(job.Id, mayOpen, ct),
            Assignments = assignments.Select(a => new { Vendor = Name(a.VendorId), Mode = a.ModeCode, a.AssignedAt, a.EndedAt }),
            Why = log is null ? null : new { log.DecidedAt, log.RuleVersion, Chosen = log.ChosenVendorId is { } chosen ? Name(chosen) : null, Candidates = weighed.Select(w => new { Vendor = Name(w.VendorId), w.Free, w.Result, w.Score }) },
            Activity = activity,
            MayManage = heads && IsAssignable(job.State),
            MayCheck = job.State == JobState.InQc && await ChecksAsync(me, title, ct),
            MayDecideThreshold = thresholdWaits && heads && job.State != JobState.Withdrawn,
            MayWithdraw = withdraws,
            Result = returned,
            MayAssign = assigns,
            Candidates = candidates.Select(c => new { c.VendorId, Name = Name(c.VendorId), c.Free, c.Result }).OrderByDescending(c => c.Result == "fits").ThenByDescending(c => c.Free),
            Ai = assigns ? await AiAsync(job, candidates, Name, ct) : null,
        };
    }

    /// <summary>One file makes one job, which is allocated at once. Problems: not-found, closed, choose, article, article-used, units, due-day, or a file problem.</summary>
    public async Task<(object? Job, string? Problem)> AddAsync(ICurrentUser me, NewJob n, string fileName, byte[] content, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        ArgumentNullException.ThrowIfNull(n);
        ArgumentNullException.ThrowIfNull(content);
        if (n.Title is not { } titleId || await setup.TitleAsync(titleId, ct) is not { } title || !await ManagesAsync(me, title, ct))
        {
            return (null, "not-found");
        }

        var article = (n.Article ?? string.Empty).Trim();
        var problem = await ProblemAsync(title, n.Service, article, n.Units, n.Unit, n.Due, n.Priority, ct)
            ?? (content.LongLength > await setup.MaxBytesAsync(title.CustomerId, n.Service!, ct) ? "job-file-size" : null);
        if (problem is not null)
        {
            return (null, problem);
        }

        var id = SequentialId.Create(clock.GetUtcNow());
        var saved = await documents.SaveAsync(new NewDocument(RecordType, id, WellKnown.OrganizationSubject, DocumentKind.JobFile, fileName, content, me.UserId), ct);
        if (saved.Id is not { } document)
        {
            return (null, saved.Problem == "file-type" ? "job-file-type" : saved.Problem);
        }

        Job? made = null;
        Allocated? result = null;
        var ok = false;
        try
        {
            ok = await session.TryUniqueAsync(
                db,
                async token =>
                {
                    made = new Job
                    {
                        Id = id,
                        RecordKey = await keys.NextAsync("JOB", token),
                        TitleId = titleId,
                        ServiceCode = n.Service!,
                        ArticleCode = article,
                        ComplexityLevel = title.Complexity,
                        Units = n.Units!.Value,
                        UnitCode = n.Unit!,
                        State = JobState.Received,
                        PriorityCode = n.Priority!,
                        DueOn = n.Due!.Value,
                        DueAt = calendar.EndOf(n.Due.Value),
                        CreatedAt = Now,
                        CreatedByUserId = me.UserId,
                    };
                    db.Jobs.Add(made);
                    db.Files.Add(new JobFile { Id = SequentialId.Create(clock.GetUtcNow()), JobId = id, DocumentId = document, DirectionCode = "in", RoundNo = 1 });
                    await ChangeAsync(made, JobState.Received, "None", me.UserId, null, null, token);
                    await audit.WriteAsync(new AuditEvent("job.add", RecordType, id) { ActorUserId = me.UserId }, token);
                    result = await AllocateAsync(made, title, me.UserId, token);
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

        if (!ok)
        {
            return (null, "article-used");
        }

        await TellAsync(made!, title, result!, ct);
        var name = made!.VendorId is { } v ? (await details.LinesAsync(me.UserId, [v], ct)).GetValueOrDefault(v)?.Name ?? "Vendor" : null;
        return (new { Key = made.RecordKey, made.State, Label = JobState.Label(made.State), Need = made.NeedCode, Vendor = name }, null);
    }

    /// <summary>One more file for a job.</summary>
    public async Task<string?> AddFileAsync(ICurrentUser me, string key, string fileName, byte[] content, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        ArgumentNullException.ThrowIfNull(content);
        if (await VisibleAsync(me, key, ct) is not { } seen || !await ManagesAsync(me, seen.Title, ct))
        {
            return "not-found";
        }

        return await KeepFileAsync(seen.Job, seen.Title, me.UserId, fileName, content, ct);
    }

    public async Task<(string FileName, byte[] Content)?> FileAsync(ICurrentUser me, string key, Guid file, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        return await VisibleAsync(me, key, ct) is { } seen ? await OpenAsync(me, seen.Job.Id, file, "job", await SentFilesAsync(seen.Job.Id, ct), ct) : null;
    }

    public async Task<(byte[]? Content, string? Problem)> ZipAsync(ICurrentUser me, IReadOnlyList<string> wanted, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        var jobs = new List<Job>();
        foreach (var key in wanted.Distinct().Take(MaxZipJobs + 1))
        {
            if (await VisibleAsync(me, key, ct) is { } seen)
            {
                jobs.Add(seen.Job);
            }
        }

        return await PackAsync(me, jobs, true, ct);
    }

    /// <summary>The vendor's own jobs.</summary>
    public async Task<object> MineAsync(ICurrentUser me, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        if (await profiles.OfUserAsync(me.UserId, ct) is not { } vendor)
        {
            return Array.Empty<object>();
        }

        var recent = Now.AddDays(-30);
        var rows = await db.Jobs.AsNoTracking().Where(j => j.VendorId == vendor.VendorId && (WithVendor.Contains(j.State) || j.State == JobState.Submitted || j.State == JobState.InQc || j.State == JobState.ThresholdHold || (j.State == JobState.Completed && j.DueAt > recent))).OrderBy(j => j.DueAt).ThenBy(j => j.Id).ToListAsync(ct);
        var result = new List<object>();
        foreach (var j in rows)
        {
            var title = await setup.TitleAsync(j.TitleId, ct);
            var open = WithVendor.Contains(j.State);
            var rule = open && title is not null ? await setup.UploadRuleAsync(title.CustomerId, j.ServiceCode, ct) : null;
            result.Add(new
            {
                Key = j.RecordKey,
                Title = title?.Name,
                title?.Customer,
                Article = j.ArticleCode,
                Service = NameIn("services", j.ServiceCode),
                j.Units,
                UnitName = NameIn("workUnits", j.UnitCode),
                j.State,
                Label = JobState.Label(j.State),
                Priority = j.PriorityCode,
                Due = j.DueAt,
                Late = open && j.DueAt < Now,
                Open = open,
                MayReject = open && j.State != JobState.Returned && !j.IsPartnerAllocated,
                Remark = j.State == JobState.Returned ? await LastRemarkAsync(j, ct) : null,
                Results = open ? await OutFilesAsync(j.Id, j.RoundNo, ct) : [],
                Expected = rule is null ? null : new { Name = rule.Pattern.Replace("{code}", j.ArticleCode, StringComparison.Ordinal), rule.Types, MaxMegabytes = rule.MaxBytes / (1024 * 1024) },
                Threshold = open && title?.ThresholdUnit is { } unit ? new { Unit = NameIn("workUnits", unit), Value = title.ThresholdValue, Same = unit == j.UnitCode } : null,
                Elsewhere = j.IsPartnerAllocated,
                Files = open ? await InFilesAsync(j.Id, true, ct) : [],
            });
        }

        return result;
    }

    public async Task<(string FileName, byte[] Content)?> MyFileAsync(ICurrentUser me, string key, Guid file, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        if (await MyJobAsync(me, key, ct) is not { } job || await OpenAsync(me, job.Id, file, "assignment", await OwnFilesAsync(job, ct), ct) is not { } found)
        {
            return null;
        }

        await BeginAsync(me, job.Id, ct);
        return found;
    }

    public async Task<(byte[]? Content, string? Problem)> MyZipAsync(ICurrentUser me, IReadOnlyList<string> wanted, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        var jobs = new List<Job>();
        foreach (var key in wanted.Distinct().Take(MaxZipJobs + 1))
        {
            if (await MyJobAsync(me, key, ct) is { } job)
            {
                jobs.Add(job);
            }
        }

        var packed = await PackAsync(me, jobs, false, ct);
        foreach (var job in packed.Problem is null ? jobs : [])
        {
            await BeginAsync(me, job.Id, ct);
        }

        return packed;
    }

    private async Task<string?> KeepFileAsync(Job job, JobTitle title, Guid by, string fileName, byte[] content, CancellationToken ct)
    {
        if (!IsAssignable(job.State))
        {
            return "job-state";
        }

        if (content.LongLength > await setup.MaxBytesAsync(title.CustomerId, job.ServiceCode, ct))
        {
            return "job-file-size";
        }

        if (await db.Files.CountAsync(f => f.JobId == job.Id, ct) >= 50)
        {
            return "job-files";
        }

        var saved = await documents.SaveAsync(new NewDocument(RecordType, job.Id, WellKnown.OrganizationSubject, DocumentKind.JobFile, fileName, content, by), ct);
        if (saved.Id is not { } document)
        {
            return saved.Problem == "file-type" ? "job-file-type" : saved.Problem;
        }

        await session.RunAsync(
            async token =>
            {
                await session.JoinAsync(db, token);
                db.Files.Add(new JobFile { Id = SequentialId.Create(clock.GetUtcNow()), JobId = job.Id, DocumentId = document, DirectionCode = "in", RoundNo = 1 });
                await db.SaveChangesAsync(token);
                await audit.WriteAsync(new AuditEvent("job.file", RecordType, job.Id) { ActorUserId = by }, token);
            },
            ct);
        return null;
    }

    /// <summary>The first field that is wrong, or null.</summary>
    private async Task<string?> ProblemAsync(JobTitle title, string? service, string article, decimal? amount, string? unit, DateOnly? due, string? priority, CancellationToken ct)
    {
        var today = calendar.DayOf(Now);
        return !title.IsOpen ? "closed"
            : lists.Get("services").All(s => s.Code != service) || lists.Get("capacityUnits:" + service).All(u => u.Code != unit) || !Priorities.Contains(priority) ? "choose"
            : !Article().IsMatch(article) ? "article"
            : amount is not (> 0 and <= 1_000_000) || decimal.Round(amount.Value, 2) != amount ? "units"
            : due is not { } day || day < today || day > today.AddDays(365) ? "due-day"
            : await db.Jobs.AnyAsync(j => j.TitleId == title.Id && j.ServiceCode == service && j.ArticleCode == article && j.State != JobState.Withdrawn, ct) ? "article-used" : null;
    }

    [GeneratedRegex("^[A-Za-z0-9][A-Za-z0-9._-]{0,59}$")]
    private static partial Regex Article();

    private static PiiLocation ReasonPlace(JobStateChange c) => new("work.JobStateChange", "ReasonEnc", c.Id, c.SubjectId, DataGroup.Communication);

    private string NameIn(string list, string code) => lists.Name(list, code);

    private Task AuditReadAsync(ICurrentUser me, string action, Guid? id, CancellationToken ct) => session.RunAsync(t => audit.WriteAsync(new AuditEvent(action, RecordType, id) { ActorUserId = me.UserId }, t), ct);

    /// <summary>Not yet sent, so a person can still act on the assignment.</summary>
    private static bool IsAssignable(string state) => state is JobState.Received or JobState.NeedsPerson or JobState.Assigned or JobState.InProgress or JobState.Returned;

    /// <summary>For staff: what came in, and results that were sent.</summary>
    private Task<HashSet<Guid>> SentFilesAsync(Guid job, CancellationToken ct) =>
        db.Files.AsNoTracking().Where(f => f.JobId == job && (f.DirectionCode == "in" || db.Submissions.Any(s => s.JobId == job && s.RoundNo == f.RoundNo))).Select(f => f.Id).ToHashSetAsync(ct);

    /// <summary>For the vendor: what came in, and the own results of this assignment.</summary>
    private Task<HashSet<Guid>> OwnFilesAsync(Job job, CancellationToken ct) =>
        db.Files.AsNoTracking().Where(f => f.JobId == job.Id && (f.DirectionCode == "in" || f.RoundNo == job.RoundNo || db.Submissions.Any(s => s.JobId == job.Id && s.RoundNo == f.RoundNo && db.Assignments.Any(a => a.Id == s.JobAssignmentId && a.EndedAt == null)))).Select(f => f.Id).ToHashSetAsync(ct);

    private async Task<List<object>> InFilesAsync(Guid job, bool names, CancellationToken ct)
    {
        var result = new List<object>();
        foreach (var f in await db.Files.AsNoTracking().Where(f => f.JobId == job && f.DirectionCode == "in").OrderBy(f => f.Id).ToListAsync(ct))
        {
            if (names && await documents.FindAsync(f.DocumentId, WellKnown.OrganizationSubject, ct) is { } info)
            {
                result.Add(new { f.Id, Name = info.FileName, Size = info.SizeBytes });
            }
        }

        return result;
    }

    private async Task<(string FileName, byte[] Content)?> OpenAsync(ICurrentUser me, Guid job, Guid file, string purpose, HashSet<Guid> allowed, CancellationToken ct)
    {
        if (!allowed.Contains(file))
        {
            return null;
        }

        var document = await db.Files.AsNoTracking().Where(f => f.Id == file && f.JobId == job).Select(f => (Guid?)f.DocumentId).SingleOrDefaultAsync(ct);
        return document is { } d && await documents.FindAsync(d, WellKnown.OrganizationSubject, ct) is { } info && await documents.OpenAsync(d, WellKnown.OrganizationSubject, me.UserId, purpose, ct) is { } content ? (info.FileName, content) : null;
    }

    /// <summary>All files of these jobs in one archive, a folder for each job.</summary>
    private async Task<(byte[]? Content, string? Problem)> PackAsync(ICurrentUser me, List<Job> jobs, bool results, CancellationToken ct)
    {
        if (jobs.Count == 0)
        {
            return (null, "not-found");
        }

        if (jobs.Count > MaxZipJobs)
        {
            return (null, "zip-size");
        }

        var ids = jobs.Select(j => j.Id).ToList();
        var rows = await db.Files.AsNoTracking().Where(f => ids.Contains(f.JobId) && (f.DirectionCode == "in" || (results && db.Submissions.Any(s => s.JobId == f.JobId && s.RoundNo == f.RoundNo)))).OrderBy(f => f.Id).ToListAsync(ct);
        var found = new List<(Job Job, DocumentInfo Info)>();
        foreach (var f in rows)
        {
            if (await documents.FindAsync(f.DocumentId, WellKnown.OrganizationSubject, ct) is { } info)
            {
                found.Add((jobs.Single(j => j.Id == f.JobId), info));
            }
        }

        if (found.Sum(f => f.Info.SizeBytes) > MaxZipBytes)
        {
            return (null, "zip-size");
        }

        using var stream = new MemoryStream();
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, true))
        {
            var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var (job, info) in found)
            {
                if (await documents.OpenAsync(info.Id, WellKnown.OrganizationSubject, me.UserId, "job-zip", ct) is not { } content)
                {
                    continue;
                }

                var name = $"{job.RecordKey} {job.ArticleCode}/{info.FileName}";
                for (var i = 2; !used.Add(name); i++)
                {
                    name = $"{job.RecordKey} {job.ArticleCode}/{i} {info.FileName}";
                }

                await using var entry = await zip.CreateEntry(name).OpenAsync(ct);
                await entry.WriteAsync(content, ct);
            }
        }

        return (stream.ToArray(), null);
    }

    private async Task<Job?> MyJobAsync(ICurrentUser me, string key, CancellationToken ct) =>
        await profiles.OfUserAsync(me.UserId, ct) is { } vendor
            ? await db.Jobs.AsNoTracking().SingleOrDefaultAsync(j => j.RecordKey == key && j.VendorId == vendor.VendorId && WithVendor.Contains(j.State), ct)
            : null;

    /// <summary>The first download starts the work.</summary>
    private Task BeginAsync(ICurrentUser me, Guid job, CancellationToken ct) => session.RunAsync(
        async token =>
        {
            await session.JoinAsync(db, token);
            if (await LockAsync(job, token) is { State: JobState.Assigned } row)
            {
                await ChangeAsync(row, JobState.InProgress, null, me.UserId, "download", null, token);
            }
        },
        ct);

    /// <summary>The CEO sees all titles, others those of their unit, a Project Manager the own ones.</summary>
    private Task<IReadOnlyList<JobTitle>> TitlesAsync(ICurrentUser me, CancellationToken ct) => TitlesAsync(me.UserId, ct);

    private async Task<IReadOnlyList<JobTitle>> TitlesAsync(Guid user, CancellationToken ct)
    {
        var roles = await permissions.RolesAsync(user, ct);
        if (roles.Contains("CEO"))
        {
            return await setup.TitlesAsync(null, ct);
        }

        var whole = new HashSet<Guid>();
        foreach (var role in UnitRoles.Where(roles.Contains))
        {
            whole.UnionWith(await units.OfAsync(user, role, ct));
        }

        var own = new HashSet<Guid>(roles.Contains("ProjectManager") ? await units.OfAsync(user, "ProjectManager", ct) : []);
        return [.. (await setup.TitlesAsync([.. whole.Union(own)], ct)).Where(t => whole.Contains(t.UnitId) || t.PmUserId == user)];
    }

    private async Task<(Job Job, JobTitle Title)?> VisibleAsync(ICurrentUser me, string key, CancellationToken ct) =>
        await db.Jobs.AsNoTracking().SingleOrDefaultAsync(j => j.RecordKey == key, ct) is { } job && (await TitlesAsync(me, ct)).FirstOrDefault(t => t.Id == job.TitleId) is { } title ? (job, title) : null;

    private Task<bool> ManagesAsync(ICurrentUser me, JobTitle title, CancellationToken ct) => ManagesAsync(me.UserId, title, ct);

    private async Task<bool> ManagesAsync(Guid user, JobTitle title, CancellationToken ct) =>
        await permissions.CanAsync(user, "jobs.manage", ct)
        && ((await units.OfAsync(user, "BuHead", ct)).Contains(title.UnitId) || (title.PmUserId == user && (await units.OfAsync(user, "ProjectManager", ct)).Contains(title.UnitId)));

    private Task<Job?> LockAsync(Guid id, CancellationToken ct)
    {
        db.ChangeTracker.Clear();
        return db.Jobs.FromSql($"SELECT * FROM [work].[Job] WITH (UPDLOCK, ROWLOCK) WHERE [Id] = {id}").SingleOrDefaultAsync(ct);
    }

    private async Task ChangeAsync(Job job, string to, string? from, Guid by, string? code, (Guid Subject, string Text)? reason, CancellationToken ct)
    {
        // Two steps in the same instant still have an order.
        var last = await db.StateChanges.Where(c => c.JobId == job.Id).MaxAsync(c => (DateTime?)c.ChangedAt, ct);
        var now = new DateTime(Now.Ticks - (Now.Ticks % TimeSpan.TicksPerMillisecond), DateTimeKind.Utc);
        var change = new JobStateChange { Id = SequentialId.Create(clock.GetUtcNow()), JobId = job.Id, SubjectId = reason?.Subject ?? WellKnown.OrganizationSubject, FromState = from ?? job.State, ToState = to, ByUserId = by, ChangedAt = last is { } l && l >= now ? l.AddMilliseconds(1) : now, ReasonCode = code };
        if (reason is { } r)
        {
            change.ReasonEnc = await pii.ProtectAsync(r.Text, ReasonPlace(change), ct);
        }

        db.StateChanges.Add(change);
        job.State = to;
        await db.SaveChangesAsync(ct);
    }
}
