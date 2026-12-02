using System.Globalization;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Vms.Contracts;
using Vms.Onboarding.Data;
using Vms.Onboarding.Domain;
using Vms.Security;
using Vms.Shared;

namespace Vms.Onboarding.Application;

public sealed record ApplicationSearch(string? Text, string? State, string? Priority, int? Page);

public sealed record Decision(string? Version, string? Action, string? Reason, Guid? UnitId, DateOnly? DueOn, Guid? TestFileId, string? Process, IReadOnlyDictionary<string, int>? Ratings, string? Remarks);

/// <summary>The side of HR, the BU Heads and the other readers.</summary>
public sealed partial class Applications
{
    public const string ReminderHr = "hr-review";
    public const string ReminderBu = "bu-review";
    public const string ReminderTest = "test-overdue";
    public const string ReminderResult = "test-review";
    public const string ReminderContract = "hr-contract";
    public const string ReminderVendor = "vendor-steps";
    private const string AllowReopenReason = "reopen-allowed";
    private const int PageSize = 25;
    private static readonly string[] UnitRoles = ["BuHead", "Manager", "TeamLeader", "ProjectManager"];
    private static readonly string[] NeedReason = ["hr-decline", "hr-reject", "bu-reject", "bu-close", "bu-fail"];

    public async Task<object> SearchAsync(ICurrentUser me, ApplicationSearch q, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        ArgumentNullException.ThrowIfNull(q);
        var found = await FindAsync(me, q, ct);
        var page = Math.Max(0, q.Page ?? 0);
        await AuditReadAsync(me, "application.list", null, ct);
        return new
        {
            Total = found.Count,
            Page = page,
            Pages = Math.Max(1, (found.Count + PageSize - 1) / PageSize),
            Now,
            Applications = found.Skip(page * PageSize).Take(PageSize).Select(f => new
            {
                Key = f.Row.RecordKey,
                f.Name,
                f.Service,
                f.Row.State,
                Label = Flow.Label(f.Row.State),
                Priority = f.Row.PriorityCode,
                f.Row.Route,
                Assignee = WhoActs(f.Row),
                Due = f.Row.DueAt,
            }),
        };
    }

    /// <summary>The list as a file: emails masked, and the export is logged (GEN-10).</summary>
    public async Task<byte[]> ExportAsync(ICurrentUser me, ApplicationSearch q, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        ArgumentNullException.ThrowIfNull(q);
        var found = await FindAsync(me, q, ct);
        var masked = await details.MaskedEmailsAsync([.. found.Select(f => f.Row.VendorId).Distinct()], ct);
        var text = new StringBuilder("\uFEFFKey,Name,Email (masked),Service,Status,Priority,Route,Registered (UTC),Due (UTC)\r\n");
        foreach (var f in found)
        {
            string?[] cells = [f.Row.RecordKey, f.Name, masked.GetValueOrDefault(f.Row.VendorId), f.Service, Flow.Label(f.Row.State), f.Row.PriorityCode, f.Row.Route, Text(f.Registered), Text(f.Row.DueAt)];
            text.AppendJoin(',', cells.Select(Cell)).Append("\r\n");
        }

        await AuditReadAsync(me, "application.export", null, ct);
        return Encoding.UTF8.GetBytes(text.ToString());

        static string Text(DateTime? at) => at?.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) ?? string.Empty;
    }

    public async Task<object?> DetailAsync(ICurrentUser me, string key, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        if (await VisibleAsync(me, key, ct) is not { } row || await details.ReadAsync(me.UserId, row.VendorId, ct) is not { } detail)
        {
            return null;
        }

        var changes = await db.StateChanges.AsNoTracking().Where(c => c.ApplicationId == row.Id).OrderByDescending(c => c.ChangedAt).ThenByDescending(c => c.Id).ToListAsync(ct);
        var names = await people.NamesAsync(me.UserId, [.. changes.Select(c => c.ByUserId).Distinct()], ct);
        var seesReasons = await permissions.FieldAsync(me.UserId, "VM-027", ct) is 'F' or 'E' or 'V';
        var seesPeople = await permissions.FieldAsync(me.UserId, "VM-028", ct) is 'F' or 'E' or 'V';
        var activity = new List<object>();
        foreach (var c in changes)
        {
            var reason = seesReasons && c.ReasonEnc is not null ? await pii.UnprotectAsync(c.ReasonEnc, ReasonPlace(c), ct) : null;
            activity.Add(new { At = c.ChangedAt, To = c.ReasonCode is { } step ? StepLabel(step) : Flow.Label(c.ToState), By = c.ByUserId == row.UserId ? "Vendor" : seesPeople ? names.GetValueOrDefault(c.ByUserId) : null, Reason = reason });
        }

        var allUnits = await units.ListAsync(ct);
        var usual = await db.ServiceUnits.AsNoTracking().Where(s => s.ServiceCode == row.ServiceCode).Select(s => (Guid?)s.BusinessUnitId).SingleOrDefaultAsync(ct);
        var ended = row.State is AppState.NotAccepted or AppState.NotPassed or AppState.Withdrawn;
        var at = Flow.Position(ended ? changes.First(c => c.ToState == row.State && c.ReasonCode == null).FromState : row.State);
        await AuditReadAsync(me, "application.view", row.Id, ct);
        return new
        {
            Key = row.RecordKey,
            Name = detail.Sections.Count == 0 ? null : (await details.LinesAsync(me.UserId, [row.VendorId], ct)).GetValueOrDefault(row.VendorId)?.Name,
            Service = ServiceName(row.ServiceCode),
            row.State,
            Label = Flow.Label(row.State),
            Priority = row.PriorityCode,
            row.Route,
            row.IsShortForm,
            Assignee = WhoActs(row),
            Due = row.DueAt,
            Now,
            Version = Convert.ToBase64String(row.RowVersion),
            Unit = allUnits.FirstOrDefault(u => u.Id == row.BusinessUnitId)?.Name,
            UsualUnit = row.BusinessUnitId ?? usual,
            Units = await MayAsync(me, "applications.hr", ct) ? allUnits : null,
            Steps = Flow.Diagram.Select((s, i) => new { s.Name, Who = s.Who == "You" ? "Vendor" : s.Who, State = i < at ? "done" : i > at ? "later" : ended ? "ended" : row.State == AppState.Active ? "done" : "now" }),
            detail.Sections,
            detail.Files,
            detail.Hidden,
            Activity = activity,
            Assessment = await AssessmentAsync(me, row, ct),
            Tests = (await ActionsAsync(me, row, ct)).Contains("bu-assess") ? await TestsForAsync(row, ct) : null,
            Ai = await AiAsync(me, row, ct),
            Contract = await ContractAsync(me, row, ct),
            LastStep = await LastStepAsync(me, row, ct),
            Notes = await notes.ListAsync(me.UserId, row.VendorId, ct),
            MayNote = await MayAsync(me, "applications.notes", ct),
            MaySetPriority = await MayAsync(me, "applications.hr", ct),
            MayAllowReopen = await MayAllowReopenAsync(me, row, ct),
            ReopenAllowed = row.ReopenAllowedAt,
            Actions = await ActionsAsync(me, row, ct),
        };
    }

    /// <summary>HR or the BU Head decides. Problems: not-found, not-allowed, changed-elsewhere, reason, unit, due.</summary>
    public async Task<string?> DecideAsync(ICurrentUser me, string key, Decision d, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        ArgumentNullException.ThrowIfNull(d);
        if (await VisibleAsync(me, key, ct) is not { } seen)
        {
            return "not-found";
        }

        var reason = d.Reason?.Trim() ?? string.Empty;
        if (NeedReason.Contains(d.Action) && reason.Length is < 3 or > 1000)
        {
            return "reason";
        }

        string? problem = "not-found";
        ApplicationRecord? done = null;
        await session.RunAsync(
            async token =>
            {
                await session.JoinAsync(db, token);
                var row = (await LockAsync(seen.Id, token))!;
                if (d.Version is null || d.Version != Convert.ToBase64String(row.RowVersion))
                {
                    problem = "changed-elsewhere";
                    return;
                }

                if (d.Action is null || !(await ActionsAsync(me, row, token)).Contains(d.Action))
                {
                    problem = "not-allowed";
                    return;
                }

                DateTime? due = null;
                if (d.Action is "bu-pass" or "bu-fail" && await SaveResultAsync(me, row, d, reason, token) is { } wrong)
                {
                    problem = wrong;
                    return;
                }

                if (d.Action == "hr-pass")
                {
                    if (d.UnitId is not { } unit || (await units.ListAsync(token)).All(u => u.Id != unit))
                    {
                        problem = "unit-choose";
                        return;
                    }

                    row.BusinessUnitId = unit;
                }
                else if (d.Action == "bu-assess")
                {
                    if (d.DueOn is not { } day || day <= DateOnly.FromDateTime(Now) || day > DateOnly.FromDateTime(Now).AddDays(90))
                    {
                        problem = "due";
                        return;
                    }

                    due = day.ToDateTime(new TimeOnly(18, 29, 59), DateTimeKind.Utc);
                    if (!await AssignAsync(me, row, d.TestFileId, due.Value, token))
                    {
                        problem = "test-choose";
                        return;
                    }
                }

                // Without a contract a directly registered vendor goes straight to the last step.
                var action = d.Action == "bu-accept" && row.Route == "direct" && !row.NeedsContract ? "bu-accept-direct" : d.Action;
                await MoveAsync(row, action, me.UserId, token, reason.Length == 0 ? null : reason, due);
                problem = null;
                done = row;
            },
            ct);
        if (done is not null)
        {
            await TellAsync(done, d.Action!, reason, ct);
        }

        return problem;
    }

    public async Task<bool> SetPriorityAsync(ICurrentUser me, string key, string? priority, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        if (priority is not ("High" or "Medium" or "Low") || await VisibleAsync(me, key, ct) is not { } row)
        {
            return false;
        }

        await session.RunAsync(
            async token =>
            {
                await session.JoinAsync(db, token);
                await db.Applications.Where(a => a.Id == row.Id).ExecuteUpdateAsync(u => u.SetProperty(a => a.PriorityCode, priority), token);
                await audit.WriteAsync(new AuditEvent("application.priority", RecordType, row.Id) { ActorUserId = me.UserId, Purpose = priority }, token);
            },
            ct);
        return true;
    }

    public async Task<bool> AddNoteAsync(ICurrentUser me, string key, string? text, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        var clean = text?.Trim() ?? string.Empty;
        if (clean.Length is 0 or > 2000 || await VisibleAsync(me, key, ct) is not { } row)
        {
            return false;
        }

        await notes.AddAsync(me.UserId, row.VendorId, clean, ct);
        return true;
    }

    public async Task<(string FileName, byte[] Content)?> FileAsync(ICurrentUser me, string key, string kind, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        if (await VisibleAsync(me, key, ct) is not { } row)
        {
            return null;
        }

        if (kind is DocumentKind.TestFile or DocumentKind.TestResult or DocumentKind.Corrections)
        {
            return await AssessmentFileAsync(me, row, kind, ct);
        }

        if (kind is DocumentKind.Msa or DocumentKind.Sow)
        {
            return await ContractFileAsync(me, row, kind, ct);
        }

        if (kind != Nda)
        {
            return await details.FileAsync(me.UserId, row.VendorId, kind, ct);
        }

        if (await permissions.FieldAsync(me.UserId, "VM-024", ct) is not ('F' or 'E' or 'V'))
        {
            return null;
        }

        var id = await db.Contracts.AsNoTracking().Where(c => c.SubjectId == row.SubjectId && c.Kind == Nda && c.State == "Signed").OrderByDescending(c => c.SignedAt).Select(c => c.DocumentId).FirstOrDefaultAsync(ct);
        return id is { } d && await documents.FindAsync(d, row.SubjectId, ct) is { } info && await documents.OpenAsync(d, row.SubjectId, me.UserId, "review", ct) is { } content ? (info.FileName, content) : null;
    }

    /// <summary>First of two steps: HR or the BU Head says why an ended application may be opened again (REG-19).</summary>
    public async Task<string?> AllowReopenAsync(ICurrentUser me, string key, string? reason, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        var clean = reason?.Trim() ?? string.Empty;
        if (clean.Length is < 3 or > 1000)
        {
            return "reason";
        }

        if (await VisibleAsync(me, key, ct) is not { } seen)
        {
            return "not-found";
        }

        string? problem = "not-allowed";
        await session.RunAsync(
            async token =>
            {
                await session.JoinAsync(db, token);
                var row = (await LockAsync(seen.Id, token))!;
                if (!await MayAllowReopenAsync(me, row, token))
                {
                    return;
                }

                row.ReopenAllowedByUserId = me.UserId;
                row.ReopenAllowedAt = Now;
                var change = new StateChange { Id = SequentialId.Create(clock.GetUtcNow()), ApplicationId = row.Id, SubjectId = row.SubjectId, FromState = row.State, ToState = row.State, ByUserId = me.UserId, ChangedAt = await StepTimeAsync(row.Id, token), ReasonCode = AllowReopenReason };
                change.ReasonEnc = await pii.ProtectAsync(clean, ReasonPlace(change), token);
                db.StateChanges.Add(change);
                await db.SaveChangesAsync(token);
                await audit.WriteAsync(new AuditEvent("application.allow-reopen", RecordType, row.Id) { ActorUserId = me.UserId }, token);
                problem = null;
            },
            ct);
        return problem;
    }

    /// <summary>What a Technology Admin may reopen. Keys and services only, no people.</summary>
    public async Task<object> ReopenableAsync(ICurrentUser me, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        var rows = await db.Applications.AsNoTracking().Where(a => a.ReopenAllowedAt != null && (a.State == AppState.NotAccepted || a.State == AppState.NotPassed)).OrderBy(a => a.ReopenAllowedAt).ToListAsync(ct);
        return rows.Select(r => new { r.Id, Key = r.RecordKey, Service = ServiceName(r.ServiceCode), Label = Flow.Label(r.State), AllowedAt = r.ReopenAllowedAt, MayReopen = r.ReopenAllowedByUserId != me.UserId });
    }

    /// <summary>Second step, by another person.</summary>
    public async Task<string?> ReopenAsync(ICurrentUser me, Guid id, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        string? problem = "not-found";
        await session.RunAsync(
            async token =>
            {
                await session.JoinAsync(db, token);
                var row = await LockAsync(id, token);
                if (row?.ReopenAllowedAt is null || Flow.Find(row.State, "reopen") is null)
                {
                    return;
                }

                if (row.ReopenAllowedByUserId == me.UserId)
                {
                    problem = "second-person";
                    return;
                }

                row.ReopenAllowedAt = null;
                row.ReopenAllowedByUserId = null;
                await MoveAsync(row, "reopen", me.UserId, token);
                problem = null;
            },
            ct);
        return problem;
    }

    public async Task<object> ServiceUnitsAsync(CancellationToken ct)
    {
        var map = await db.ServiceUnits.AsNoTracking().ToDictionaryAsync(s => s.ServiceCode, s => s.BusinessUnitId, ct);
        return new
        {
            Units = await units.ListAsync(ct),
            Services = lists.Get("services").Select(s => new { s.Code, s.Name, UnitId = map.TryGetValue(s.Code, out var u) ? (Guid?)u : null }),
        };
    }

    public async Task<bool> SetServiceUnitAsync(ICurrentUser me, string service, Guid? unit, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        if (lists.Get("services").All(s => s.Code != service) || (unit is { } u && (await units.ListAsync(ct)).All(x => x.Id != u)))
        {
            return false;
        }

        await session.RunAsync(
            async token =>
            {
                await session.JoinAsync(db, token);
                db.ChangeTracker.Clear();
                var row = await db.ServiceUnits.SingleOrDefaultAsync(s => s.ServiceCode == service, token);
                if (row is not null)
                {
                    db.ServiceUnits.Remove(row);
                    await db.SaveChangesAsync(token);
                }

                if (unit is { } id)
                {
                    db.ServiceUnits.Add(new ServiceUnit { ServiceCode = service, BusinessUnitId = id });
                    await db.SaveChangesAsync(token);
                }

                await audit.WriteAsync(new AuditEvent("service.unit", "onboarding.ServiceUnit", unit) { ActorUserId = me.UserId, Purpose = service }, token);
            },
            ct);
        return true;
    }

    private static PiiLocation ReasonPlace(StateChange c) => new("onboarding.StateChange", "ReasonEnc", c.Id, c.SubjectId, DataGroup.Communication);

    /// <summary>A cell that starts like a formula is written as text, so that a spreadsheet does not run it.</summary>
    private static string Cell(string? value)
    {
        var text = value ?? string.Empty;
        if (text.Length > 0 && "=+-@\t\r".Contains(text[0], StringComparison.Ordinal))
        {
            text = "'" + text;
        }

        return "\"" + text.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";
    }

    private static string WhoActs(ApplicationRecord row) => row.WaitsFor is { } who ? who switch { "BuHead" => "BU Head", "HrTeam" => "HR Team", _ => "Vendor" }
        : Flow.Position(row.State) is var i and >= 0 ? row.State == AppState.HeldForHr ? "HR Team" : Flow.Diagram[i].Who == "You" ? "Vendor" : Flow.Diagram[i].Who : string.Empty;

    private string ServiceName(string code) => lists.Name("services", code);

    private Task<bool> MayAsync(ICurrentUser me, string action, CancellationToken ct) => permissions.CanAsync(me.UserId, action, ct);

    private Task AuditReadAsync(ICurrentUser me, string action, Guid? id, CancellationToken ct) =>
        session.RunAsync(t => audit.WriteAsync(new AuditEvent(action, RecordType, id) { ActorUserId = me.UserId, FieldGroups = "Profile" }, t), ct);

    /// <summary>HR and the CEO see all. The others see what HR has passed to a unit they work for.</summary>
    private async Task<IQueryable<ApplicationRecord>> VisibleAsync(ICurrentUser me, CancellationToken ct)
    {
        var roles = await permissions.RolesAsync(me.UserId, ct);
        if (roles.Contains("HrTeam") || roles.Contains("CEO"))
        {
            return db.Applications.AsNoTracking();
        }

        var mine = new HashSet<Guid>();
        foreach (var role in UnitRoles.Where(roles.Contains))
        {
            mine.UnionWith(await units.OfAsync(me.UserId, role, ct));
        }

        return db.Applications.AsNoTracking().Where(a => a.BusinessUnitId != null && mine.Contains(a.BusinessUnitId.Value) && a.State != AppState.HrReview && a.State != AppState.HeldForHr && a.State != AppState.NdaPending);
    }

    private async Task<ApplicationRecord?> VisibleAsync(ICurrentUser me, string key, CancellationToken ct) =>
        await (await VisibleAsync(me, ct)).SingleOrDefaultAsync(a => a.RecordKey == key, ct);

    private async Task<List<(ApplicationRecord Row, string? Name, string Service, DateTime? Registered)>> FindAsync(ICurrentUser me, ApplicationSearch q, CancellationToken ct)
    {
        var rows = await (await VisibleAsync(me, ct)).Where(a => (q.State == null || a.State == q.State) && (q.Priority == null || a.PriorityCode == q.Priority)).ToListAsync(ct);
        var lines = await details.LinesAsync(me.UserId, [.. rows.Select(r => r.VendorId).Distinct()], ct);
        var text = q.Text?.Trim();
        bool Has(string? value) => value?.Contains(text!, StringComparison.OrdinalIgnoreCase) == true;
        return [.. rows.Select(r => (Row: r, lines.GetValueOrDefault(r.VendorId)?.Name, Service: ServiceName(r.ServiceCode), Registered: lines.GetValueOrDefault(r.VendorId)?.RegisteredAt))
            .Where(r => string.IsNullOrEmpty(text) || Has(r.Name) || Has(r.Service) || Has(r.Row.RecordKey))
            .OrderBy(r => r.Row.DueAt is null).ThenBy(r => r.Row.DueAt).ThenByDescending(r => r.Row.StateSince).ThenBy(r => r.Row.Id)];
    }

    private async Task<IReadOnlyList<string>> ActionsAsync(ICurrentUser me, ApplicationRecord row, CancellationToken ct)
    {
        var result = new List<string>();
        if (await MayAsync(me, "applications.hr", ct))
        {
            result.AddRange(Flow.Actions(row.State, row.Route, "HrTeam"));
        }

        if (await MayAsync(me, "applications.bu", ct) && row.BusinessUnitId is { } unit && (await units.OfAsync(me.UserId, "BuHead", ct)).Contains(unit))
        {
            result.AddRange(Flow.Actions(row.State, row.Route, "BuHead"));
        }

        return result;
    }

    private async Task<bool> MayAllowReopenAsync(ICurrentUser me, ApplicationRecord row, CancellationToken ct)
    {
        if (Flow.Find(row.State, "reopen") is null || row.ReopenAllowedAt is not null || !await MayAsync(me, "applications.allow-reopen", ct))
        {
            return false;
        }

        return (await permissions.RolesAsync(me.UserId, ct)).Contains("HrTeam") || (row.BusinessUnitId is { } unit && (await units.OfAsync(me.UserId, "BuHead", ct)).Contains(unit));
    }

    private async Task TellAsync(ApplicationRecord row, string action, string reason, CancellationToken ct)
    {
        var service = ServiceName(row.ServiceCode);
        if (action == "hr-pass" && row.BusinessUnitId is { } unit)
        {
            foreach (var email in await units.EmailsAsync(unit, "BuHead", ct))
            {
                await emails.SendAsync(new EmailMessage(email, "Regarding prospective vendor", $"A new prospect has applied to be a vendor for {service}. Please review the application: {contacts.WebAddress}/applications/{row.RecordKey}\n\nVendor Management Team"), ct);
            }
        }

        if (action is "bu-accept" or "bu-pass")
        {
            foreach (var email in row.State == AppState.Contracting ? await contacts.EmailsOfRoleAsync("HrTeam", ct) : [])
            {
                await emails.SendAsync(new EmailMessage(email, "HR alert: vendor contract and rate negotiation", $"A vendor has been shortlisted by the BU for {service}. Please start the contract and rate negotiation: {contacts.WebAddress}/applications/{row.RecordKey}\n\nVendor Management Team"), ct);
            }

            if (row.State == AppState.Contracting)
            {
                await MailUnitAsync(row, "Please enter the rate", $"A vendor was accepted for {service}. Please enter the agreed rate, which HR then checks", ct);
            }
            else
            {
                await MailUnitAsync(row, "Please enter the capacity", $"A vendor was accepted for {service} without a contract. Please agree the capacity and enter it", ct);
            }
        }

        if (await details.ContactAsync(row.VendorId, ct) is not { } vendor || await contacts.EmailOfAsync(vendor.UserId, ct) is not { } to)
        {
            return;
        }

        var (subject, body) = action switch
        {
            "bu-assess" => ("Regarding assessment for onboarding", $"Our team has reviewed your application for {service}, and we are pleased to move forward with the next step.\n\nPlease complete an assessment until {row.DueAt!.Value.ToString("dd-MMM-yyyy", CultureInfo.InvariantCulture)}. You can download the test file and upload your result here: {contacts.WebAddress}/assessments"),
            "bu-pass" => ("Notice of acceptance", $"We are delighted to inform you that you have been shortlisted as a vendor for {service} based on your performance in the assessment. HR will contact you about the contract. You can see the status here: {contacts.WebAddress}/onboarding"),
            "bu-fail" or "bu-close" => ("Notice of rejection", $"Our team has reviewed your application for {service}, and we regret to inform you that we are unable to proceed at this time.\n\nReason: {reason}\n\nIf a list of corrections was added, you can download it here: {contacts.WebAddress}/assessments"),
            "hr-decline" or "hr-reject" or "bu-reject" => ("Acknowledgement of your expression of interest", $"Thank you for your interest in collaborating with the company as a vendor for production services ({service}).\n\nAfter careful review of your application, we regret to inform you that we will not be able to move forward at this time.\n\nReason: {reason}"),
            "hr-continue" => ("Your registration", $"Your registration for {service} can go on. Please sign the NDA: {contacts.WebAddress}/onboarding"),
            "bu-accept" => ("Notice of acceptance", $"We are delighted to inform you that you have been shortlisted as a vendor for {service}. {(row.State == AppState.Contracting ? "HR will contact you about the contract." : "Please sign in and complete the last step.")} You can see the status here: {contacts.WebAddress}/onboarding"),
            _ => (string.Empty, string.Empty),
        };
        if (subject.Length > 0)
        {
            await emails.SendAsync(new EmailMessage(to, subject, $"Dear {vendor.Name},\n\n{body}\n\nBest regards,\nVendor Management Team"), ct);
        }
    }
}
