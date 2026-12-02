using Microsoft.EntityFrameworkCore;
using Vms.Contracts;
using Vms.Feedback.Data;
using Vms.Security;
using Vms.Security.Data;
using Vms.Shared;

namespace Vms.Feedback.Application;

public sealed record FeedbackSearch(string? State, string? Type, int? Page);

/// <summary>Sure: the writer read the warning about sensitive words and keeps the text.</summary>
public sealed record NewFeedback(string? Type, string? Text, bool Sure);

public sealed record MessageBody(string? Text, bool Sure, string? Version);

public sealed record TypeBody(string? Type, string? Version);

public sealed record DraftBody(string? Text);

/// <summary>Feedback between the Project Manager and the vendor, until the Project Manager closes it (FBK-01).</summary>
public sealed class FeedbackThreads(FeedbackDbContext db, DbSession session, RecordKeys keys, IPiiProtector pii, IAuditLog audit, IJobAccess jobs, IVendorDetails details, IVendorProfiles profiles, IPeople people, IContacts contacts, IEmails emails, IWorkCalendar calendar, IAssistant assistant, IConsents consents, ICodeLists lists, IPermissions permissions, TimeProvider clock) : IStartPart, IReport
{
    private const string RecordType = "feedback.Thread";
    private const string DraftType = "feedback.Draft";
    private const string AiPurpose = "AI-06";
    private const string Consent = "ai-work";
    private const string ForVendor = "WaitingForVendor";
    private const string ForPm = "WaitingForPm";
    private const string Closed = "Closed";
    private const int PageSize = 25;

    public string Code => "feedback";

    public string Name => "Feedback by type";

    public string Action => "feedback.read";

    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public async Task<IReadOnlyList<StartTile>> TilesAsync(ICurrentUser me, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        if (await permissions.CanAsync(me.UserId, "registration.self", ct))
        {
            var own = await profiles.OfUserAsync(me.UserId, ct) is { } vendor ? await db.Threads.CountAsync(t => t.VendorId == vendor.VendorId && t.State == ForVendor, ct) : 0;
            return [new StartTile("Feedback to answer", own, "/my-feedback", 30)];
        }

        if (!await permissions.CanAsync(me.UserId, "feedback.read", ct))
        {
            return [];
        }

        var open = await db.Threads.AsNoTracking().Where(t => t.State != Closed).Select(t => new { t.JobId, t.State, t.DueAt }).ToListAsync(ct);
        var seen = await jobs.OfAsync(me.UserId, [.. open.Select(o => o.JobId)], ct);
        var mine = open.Where(o => seen.ContainsKey(o.JobId)).ToList();
        return [new StartTile("Feedback that waits for staff", mine.Count(o => o.State == ForPm), "/feedback", 30), new StartTile("Feedback past its date", mine.Count(o => o.DueAt < Now), "/feedback", 31, true)];
    }

    public async Task<ReportTable> RunAsync(ICurrentUser me, DateOnly from, DateOnly to, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        var (first, last) = (calendar.EndOf(from.AddDays(-1)), calendar.EndOf(to));
        var rows = await db.Threads.AsNoTracking().Where(t => t.OpenedAt > first && t.OpenedAt <= last).Select(t => new { t.JobId, t.TypeCode, t.State }).ToListAsync(ct);
        var seen = await jobs.OfAsync(me.UserId, [.. rows.Select(r => r.JobId)], ct);
        var types = lists.Get("feedbackTypes");
        static string N(int n) => n.ToString(System.Globalization.CultureInfo.InvariantCulture);
        return new ReportTable(
            ["Customer", "Title", "Service", .. types.Select(t => t.Name), "Open", "Closed"],
            [.. rows.Where(r => seen.ContainsKey(r.JobId)).GroupBy(r => (seen[r.JobId].Customer, seen[r.JobId].Title, seen[r.JobId].Service)).OrderBy(g => g.Key.Customer, StringComparer.Ordinal).ThenBy(g => g.Key.Title, StringComparer.Ordinal).ThenBy(g => g.Key.Service, StringComparer.Ordinal)
                .Select(g => (IReadOnlyList<string>)[g.Key.Customer, g.Key.Title, lists.Name("services", g.Key.Service), .. types.Select(t => N(g.Count(r => r.TypeCode == t.Code))), N(g.Count(r => r.State != Closed)), N(g.Count(r => r.State == Closed))])]);
    }

    public async Task<object> SearchAsync(ICurrentUser me, FeedbackSearch q, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        ArgumentNullException.ThrowIfNull(q);
        var rows = await db.Threads.AsNoTracking().Where(t => (q.State == null || t.State == q.State) && (q.Type == null || t.TypeCode == q.Type)).OrderByDescending(t => t.OpenedAt).ToListAsync(ct);
        var seen = await jobs.OfAsync(me.UserId, [.. rows.Select(r => r.JobId)], ct);
        var found = rows.Where(r => seen.ContainsKey(r.JobId)).ToList();
        var page = Math.Max(0, q.Page ?? 0);
        var part = found.Skip(page * PageSize).Take(PageSize).ToList();
        var lines = await details.LinesAsync(me.UserId, [.. part.Select(p => p.VendorId).Distinct()], ct);
        await AuditReadAsync(me, "feedback.list", null, ct);
        return new
        {
            Total = found.Count,
            Pages = Math.Max(1, (found.Count + PageSize - 1) / PageSize),
            Now,
            Types = lists.Get("feedbackTypes"),
            Threads = part.Select(t => new { Key = t.RecordKey, Job = seen[t.JobId].Key, seen[t.JobId].Article, seen[t.JobId].Title, Vendor = lines.GetValueOrDefault(t.VendorId)?.Name ?? "Vendor", Type = lists.Name("feedbackTypes", t.TypeCode), t.State, Label = Label(t.State), t.OpenedAt, Due = t.DueAt }),
        };
    }

    public async Task<object?> ReadAsync(ICurrentUser me, string key, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        if (await StaffAsync(me, key, ct) is not { } seen)
        {
            return null;
        }

        var line = (await details.LinesAsync(me.UserId, [seen.Thread.VendorId], ct)).GetValueOrDefault(seen.Thread.VendorId);
        await AuditReadAsync(me, "feedback.view", seen.Thread.Id, ct);
        return await ViewAsync(seen.Thread, seen.Job, line?.Name ?? "Vendor", me.UserId, seen.Job.MayManage && seen.Thread.State != Closed, ct);
    }

    /// <summary>The feedback of a job, and whether new feedback can be given.</summary>
    public async Task<object?> OfJobAsync(ICurrentUser me, string key, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        if (await jobs.HeaderAsync(me.UserId, key, ct) is not { } job)
        {
            return null;
        }

        var rows = await db.Threads.AsNoTracking().Where(t => t.JobId == job.JobId).OrderByDescending(t => t.OpenedAt).ToListAsync(ct);
        return new
        {
            Threads = rows.Select(t => new { Key = t.RecordKey, Type = lists.Name("feedbackTypes", t.TypeCode), t.State, Label = Label(t.State), t.OpenedAt }),
            MayOpen = job is { MayManage: true, WasSent: true, VendorId: not null } && rows.TrueForAll(r => r.State == Closed),
            Types = lists.Get("feedbackTypes"),
            Ai = job is { MayManage: true, VendorId: not null } && assistant.IsOn(AiPurpose),
        };
    }

    /// <summary>Problems: not-found, feedback-early, choose, feedback-text, sensitive, feedback-open.</summary>
    public async Task<(string? Key, string? Problem)> OpenAsync(ICurrentUser me, string jobKey, NewFeedback n, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        ArgumentNullException.ThrowIfNull(n);
        if (await jobs.HeaderAsync(me.UserId, jobKey, ct) is not { MayManage: true } job)
        {
            return (null, "not-found");
        }

        if (!job.WasSent || job.VendorId is not { } vendor)
        {
            return (null, "feedback-early");
        }

        if (lists.Get("feedbackTypes").All(t => t.Code != n.Type))
        {
            return (null, "choose");
        }

        if (TextProblem(n.Text, n.Sure) is { } wrong)
        {
            return (null, wrong);
        }

        var subject = await details.SubjectAsync(vendor, ct);
        string? key = null;
        var ok = await session.TryUniqueAsync(
            db,
            async token =>
            {
                key = await keys.NextAsync("FBK", token);
                var thread = new FeedbackThread { Id = SequentialId.Create(clock.GetUtcNow()), RecordKey = key, JobId = job.JobId, VendorId = vendor, SubjectId = subject, TypeCode = n.Type!, State = ForVendor, OpenedByUserId = me.UserId, OpenedAt = Now, DueAt = calendar.AddWorkingDays(Now, 2) };
                db.Threads.Add(thread);
                await AddAsync(thread, me.UserId, false, n.Text!, token);
                await db.SaveChangesAsync(token);
                await audit.WriteAsync(new AuditEvent("feedback.open", RecordType, thread.Id) { ActorUserId = me.UserId, FieldGroups = nameof(DataGroup.Communication), Purpose = n.Type }, token);
            },
            ct);
        if (!ok)
        {
            return (null, "feedback-open");
        }

        await TellVendorAsync(vendor, job, key!, "Feedback available", "Feedback is available for", ct);
        return (key, null);
    }

    /// <summary>The Project Manager writes again. Problems: not-found, feedback-text, sensitive, changed-elsewhere.</summary>
    public async Task<string?> WriteAsync(ICurrentUser me, string key, MessageBody b, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        ArgumentNullException.ThrowIfNull(b);
        if (await StaffAsync(me, key, ct) is not { Job.MayManage: true } seen)
        {
            return "not-found";
        }

        if (TextProblem(b.Text, b.Sure) is { } wrong)
        {
            return wrong;
        }

        var problem = await ChangeAsync(me, seen.Thread.Id, b.Version, "feedback.write", async (thread, token) =>
        {
            thread.State = ForVendor;
            thread.DueAt = calendar.AddWorkingDays(Now, 2);
            await AddAsync(thread, me.UserId, false, b.Text!, token);
        }, ct);
        if (problem is null)
        {
            await TellVendorAsync(seen.Thread.VendorId, seen.Job, key, "Feedback available", "There is a new message in the feedback for", ct);
        }

        return problem;
    }

    public async Task<string?> SetTypeAsync(ICurrentUser me, string key, TypeBody b, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        ArgumentNullException.ThrowIfNull(b);
        return await StaffAsync(me, key, ct) is not { Job.MayManage: true } seen ? "not-found"
            : lists.Get("feedbackTypes").All(t => t.Code != b.Type) ? "choose"
            : await ChangeAsync(me, seen.Thread.Id, b.Version, "feedback.type", (thread, _) =>
            {
                thread.TypeCode = b.Type!;
                return Task.CompletedTask;
            }, ct);
    }

    public async Task<string?> CloseAsync(ICurrentUser me, string key, string? version, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        return await StaffAsync(me, key, ct) is not { Job.MayManage: true } seen ? "not-found"
            : await ChangeAsync(me, seen.Thread.Id, version, "feedback.close", (thread, _) =>
            {
                thread.State = Closed;
                thread.ClosedAt = Now;
                thread.ClosedByUserId = me.UserId;
                thread.DueAt = null;
                return Task.CompletedTask;
            }, ct);
    }

    /// <summary>The vendor's own feedback.</summary>
    public async Task<object> MineAsync(ICurrentUser me, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        if (await profiles.OfUserAsync(me.UserId, ct) is not { } vendor)
        {
            return Array.Empty<object>();
        }

        var rows = await db.Threads.AsNoTracking().Where(t => t.VendorId == vendor.VendorId).OrderBy(t => t.State == Closed).ThenByDescending(t => t.OpenedAt).ToListAsync(ct);
        var all = await jobs.AllAsync([.. rows.Select(r => r.JobId)], ct);
        return rows.Where(r => all.ContainsKey(r.JobId)).Select(t => new { Key = t.RecordKey, all[t.JobId].Article, all[t.JobId].Title, Type = lists.Name("feedbackTypes", t.TypeCode), t.State, Label = Label(t.State), t.OpenedAt, Due = t.State == ForVendor ? t.DueAt : null });
    }

    public async Task<object?> ReadMineAsync(ICurrentUser me, string key, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        return await OwnAsync(me, key, ct) is { } thread && (await jobs.AllAsync([thread.JobId], ct)).GetValueOrDefault(thread.JobId) is { } job
            ? await ViewAsync(thread, job, "You", me.UserId, thread.State == ForVendor || thread.State == ForPm, ct) : null;
    }

    /// <summary>Problems: not-found, feedback-text, sensitive, changed-elsewhere.</summary>
    public async Task<string?> ReplyAsync(ICurrentUser me, string key, MessageBody b, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        ArgumentNullException.ThrowIfNull(b);
        if (await OwnAsync(me, key, ct) is not { } seen)
        {
            return "not-found";
        }

        if (TextProblem(b.Text, b.Sure) is { } wrong)
        {
            return wrong;
        }

        var problem = await ChangeAsync(me, seen.Id, b.Version, "feedback.reply", async (thread, token) =>
        {
            thread.State = ForPm;
            thread.DueAt = calendar.AddWorkingDays(Now, 2);
            await AddAsync(thread, me.UserId, true, b.Text!, token);
        }, ct);
        if (problem is null && (await jobs.AllAsync([seen.JobId], ct)).GetValueOrDefault(seen.JobId) is { } job && await contacts.EmailOfAsync(job.PmUserId, ct) is { } pm)
        {
            await emails.SendAsync(new EmailMessage(pm, $"{job.Customer}: Reply to feedback ({job.Article})", $"The vendor replied to the feedback for {job.Article}. Please sign in: {contacts.WebAddress}/feedback/{key}\n\nVendor Management Team"), ct);
        }

        return problem;
    }

    /// <summary>A suggestion for the writer's own draft. Problems: not-found, feedback-text, ai-not-allowed, already, ai-off, ai-limit.</summary>
    public async Task<string?> AskAiAsync(ICurrentUser me, string jobKey, DraftBody b, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        ArgumentNullException.ThrowIfNull(b);
        if (await jobs.HeaderAsync(me.UserId, jobKey, ct) is not { MayManage: true, VendorId: { } vendor } job)
        {
            return "not-found";
        }

        if (TextProblem(b.Text, true) is { } wrong)
        {
            return wrong;
        }

        // Special categories never go to an agent (AI-10).
        if (SensitiveText.Find(b.Text!).Count > 0)
        {
            return "sensitive-ai";
        }

        var subject = await details.SubjectAsync(vendor, ct);
        if (!await consents.HasAsync(subject, Consent, ct))
        {
            return "ai-not-allowed";
        }

        if (await assistant.LatestAsync(DraftType, job.JobId, AiPurpose, ct) is { Answer.State: "Requested" })
        {
            return "already";
        }

        var input = new Dictionary<string, string> { ["text"] = await details.WithoutIdentityAsync(vendor, b.Text!.Trim(), ct), ["service"] = lists.Name("services", job.Service) };
        return (await assistant.StartAsync(new AssistRequest(AiPurpose, DraftType, job.JobId, subject, me.UserId, input), ct)).Problem;
    }

    public async Task<object?> AiAsync(ICurrentUser me, string jobKey, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        if (await jobs.HeaderAsync(me.UserId, jobKey, ct) is not { MayManage: true } job || await assistant.LatestAsync(DraftType, job.JobId, AiPurpose, ct) is not { } latest)
        {
            return null;
        }

        string? Of(string field) => latest.Answer.Values.FirstOrDefault(v => v.Field == field)?.Value;
        return new { latest.Answer.State, Type = Of("type"), TypeName = Of("type") is { } t ? lists.Name("feedbackTypes", t) : null, Theme = Of("theme") is { } theme ? lists.Name("feedbackThemes", theme) : null, Draft = Of("draft") };
    }

    public async Task<string?> JudgeAiAsync(ICurrentUser me, string jobKey, bool useful, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        if (await jobs.HeaderAsync(me.UserId, jobKey, ct) is not { MayManage: true, VendorId: { } vendor } job || await assistant.LatestAsync(DraftType, job.JobId, AiPurpose, ct) is not { Answer.State: "Ready" } latest)
        {
            return "not-found";
        }

        await assistant.DecideAsync(latest.Id, await details.SubjectAsync(vendor, ct), me.UserId, useful ? "Accepted" : "Rejected", [], ct);
        return null;
    }

    private static string Label(string state) => state switch { ForVendor => "Waits for the vendor", ForPm => "Waits for the Project Manager", _ => "Closed" };

    private static string? TextProblem(string? text, bool sure)
    {
        var clean = text?.Trim() ?? string.Empty;
        return clean.Length is < 3 or > 4000 ? "feedback-text" : !sure && SensitiveText.Find(clean).Count > 0 ? "sensitive" : null;
    }

    private static PiiLocation Place(FeedbackMessage m) => new("feedback.Message", "BodyEnc", m.Id, m.SubjectId, DataGroup.Communication);

    private async Task<object> ViewAsync(FeedbackThread thread, JobHeader job, string vendor, Guid reader, bool mayWrite, CancellationToken ct)
    {
        var rows = await db.Messages.AsNoTracking().Where(m => m.ThreadId == thread.Id).OrderBy(m => m.SentAt).ThenBy(m => m.Id).ToListAsync(ct);
        var names = await people.NamesAsync(reader, [.. rows.Where(r => !r.IsVendor).Select(r => r.ByUserId).Distinct()], ct);
        var messages = new List<object>();
        foreach (var m in rows)
        {
            messages.Add(new { m.IsVendor, By = m.IsVendor ? vendor : names.GetValueOrDefault(m.ByUserId) ?? "Project Manager", m.SentAt, Text = await pii.UnprotectAsync(m.BodyEnc, Place(m), ct) });
        }

        return new
        {
            Key = thread.RecordKey,
            Job = job.Key,
            job.Article,
            job.Title,
            Service = lists.Name("services", job.Service),
            Vendor = vendor,
            Type = thread.TypeCode,
            TypeName = lists.Name("feedbackTypes", thread.TypeCode),
            thread.State,
            Label = Label(thread.State),
            thread.OpenedAt,
            thread.ClosedAt,
            Due = thread.DueAt,
            Now,
            Version = Convert.ToBase64String(thread.RowVersion),
            MayWrite = mayWrite,
            Types = lists.Get("feedbackTypes"),
            Messages = messages,
        };
    }

    private async Task AddAsync(FeedbackThread thread, Guid by, bool isVendor, string text, CancellationToken ct)
    {
        // Two messages in the same instant still have an order.
        var last = await db.Messages.Where(m => m.ThreadId == thread.Id).MaxAsync(m => (DateTime?)m.SentAt, ct);
        var now = new DateTime(Now.Ticks - (Now.Ticks % TimeSpan.TicksPerMillisecond), DateTimeKind.Utc);
        var message = new FeedbackMessage { Id = SequentialId.Create(clock.GetUtcNow()), ThreadId = thread.Id, SubjectId = thread.SubjectId, ByUserId = by, IsVendor = isVendor, SentAt = last is { } l && l >= now ? l.AddMilliseconds(1) : now, BodyEnc = null! };
        message.BodyEnc = await pii.ProtectAsync(text.Trim(), Place(message), ct);
        db.Messages.Add(message);
    }

    /// <summary>A change of an open feedback on the version that the person saw.</summary>
    private async Task<string?> ChangeAsync(ICurrentUser me, Guid id, string? version, string action, Func<FeedbackThread, CancellationToken, Task> change, CancellationToken ct)
    {
        string? problem = null;
        await session.RunAsync(
            async token =>
            {
                await session.JoinAsync(db, token);
                db.ChangeTracker.Clear();
                var thread = await db.Threads.FromSql($"SELECT * FROM [feedback].[Thread] WITH (UPDLOCK, ROWLOCK) WHERE [Id] = {id}").SingleAsync(token);
                if (thread.State == Closed || version != Convert.ToBase64String(thread.RowVersion))
                {
                    problem = "changed-elsewhere";
                    return;
                }

                await change(thread, token);
                await db.SaveChangesAsync(token);
                await audit.WriteAsync(new AuditEvent(action, RecordType, id) { ActorUserId = me.UserId, FieldGroups = nameof(DataGroup.Communication), Purpose = thread.State }, token);
            },
            ct);
        return problem;
    }

    private async Task<(FeedbackThread Thread, JobHeader Job)?> StaffAsync(ICurrentUser me, string key, CancellationToken ct) =>
        await db.Threads.AsNoTracking().SingleOrDefaultAsync(t => t.RecordKey == key, ct) is { } thread && (await jobs.OfAsync(me.UserId, [thread.JobId], ct)).GetValueOrDefault(thread.JobId) is { } job ? (thread, job) : null;

    private async Task<FeedbackThread?> OwnAsync(ICurrentUser me, string key, CancellationToken ct) =>
        await profiles.OfUserAsync(me.UserId, ct) is { } vendor ? await db.Threads.AsNoTracking().SingleOrDefaultAsync(t => t.RecordKey == key && t.VendorId == vendor.VendorId, ct) : null;

    private Task AuditReadAsync(ICurrentUser me, string action, Guid? id, CancellationToken ct) => session.RunAsync(t => audit.WriteAsync(new AuditEvent(action, RecordType, id) { ActorUserId = me.UserId, FieldGroups = nameof(DataGroup.Communication) }, t), ct);

    private async Task TellVendorAsync(Guid vendor, JobHeader job, string key, string subject, string text, CancellationToken ct)
    {
        if (await details.ContactAsync(vendor, ct) is { } to && await contacts.EmailOfAsync(to.UserId, ct) is { } email)
        {
            await emails.SendAsync(new EmailMessage(email, $"{job.Customer}: {subject} ({job.Article})", $"Dear {to.Name},\n\n{text} {job.Article}. Please sign in to read it and reply: {contacts.WebAddress}/my-feedback/{key}\n\nBest regards,\nVendor Management Team"), ct);
        }
    }
}
