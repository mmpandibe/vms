using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Vms.Contracts;
using Vms.Onboarding.Data;
using Vms.Onboarding.Domain;
using Vms.Security;
using Vms.Security.Data;
using Vms.Shared;

namespace Vms.Onboarding.Application;

public sealed record Signature(string? Way, string? Name, string? Picture, bool Agree);

/// <summary>Applications of vendors. Every step goes through the flow and is written down.</summary>
public sealed partial class Applications(OnboardingDbContext db, DbSession session, RecordKeys keys, IPiiProtector pii, IAuditLog audit, IDocuments documents, IVendorProfiles vendors, IVendorDetails details, IVendorNotes notes, IPermissions permissions, IUnits units, IPeople people, IContacts contacts, IEmails emails, IReminders reminders, IWorkCalendar calendar, IMicroParameters parameters, IAssistant assistant, IConsents consents, ICodeLists lists, IVendorSetup setup, IWorkLoad load, TimeProvider clock) : IOnboarding, IRoster, IStartPart, IReport
{
    public const string RecordType = "onboarding.Application";
    private const string ContractType = "onboarding.Contract";
    private const string Nda = "nda";

    private sealed record CheckedSignature(string Name, string Way, Guid? Picture);

    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public async Task StartAsync(NewApplications applications, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(applications);
        await session.JoinAsync(db, ct);
        var existing = (await db.Applications.AsNoTracking().Where(a => a.VendorId == applications.VendorId).Select(a => a.ServiceCode).ToListAsync(ct)).ToHashSet();
        var signed = await db.Contracts.AnyAsync(c => c.SubjectId == applications.SubjectId && c.Kind == Nda && c.State == "Signed", ct);
        foreach (var service in applications.Services.Where(s => !existing.Contains(s.Service)))
        {
            var row = new ApplicationRecord
            {
                Id = SequentialId.Create(clock.GetUtcNow()),
                RecordKey = await keys.NextAsync("APP", ct),
                VendorId = applications.VendorId,
                SubjectId = applications.SubjectId,
                UserId = applications.UserId,
                ServiceCode = service.Service,
                Route = service.Route,
                BusinessUnitId = service.UnitId,
                IsShortForm = service.ShortForm,
                // Only the direct route may go without them (ONB-04).
                NeedsContract = service.Route != "direct" || service.NeedsContract,
                NeedsBank = service.Route != "direct" || service.NeedsBank,
                State = AppState.Start,
                StateSince = Now,
                PriorityCode = "Medium",
            };
            db.Applications.Add(row);
            await MoveAsync(row, applications.HoldForHr ? "hold" : service.ShortForm && !service.NeedsContract ? "start-short" : "submit", applications.UserId, ct);
            if (signed && row.State == AppState.NdaPending)
            {
                // One NDA covers all services.
                await MoveAsync(row, Flow.SignAction(row.Route, row.IsShortForm, row.NeedsContract), applications.UserId, ct);
            }
        }
    }

    /// <summary>What the vendor sees of the own applications.</summary>
    public async Task<object> StatusAsync(ICurrentUser me, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        var rows = await db.Applications.AsNoTracking().Where(a => a.UserId == me.UserId).OrderBy(a => a.RecordKey).ToListAsync(ct);
        var ids = rows.Select(r => r.Id).ToList();
        var changes = await db.StateChanges.AsNoTracking().Where(c => ids.Contains(c.ApplicationId)).OrderBy(c => c.ChangedAt).ThenBy(c => c.Id).ToListAsync(ct);
        var state = rows.Count > 0 ? await setup.StateAsync(rows[0].VendorId, ct) : new VendorSetupState(false, []);
        var waiting = (await db.Contracts.AsNoTracking().Where(c => c.SubjectId == me.SubjectId && c.State == ContractState.Sent && c.ApplicationId != null).Select(c => c.ApplicationId!.Value).ToListAsync(ct)).ToHashSet();
        var signed = rows.Count > 0 && await db.Contracts.AnyAsync(c => c.SubjectId == me.SubjectId && c.Kind == Nda && c.State == "Signed", ct);
        return new
        {
            Registered = rows.Count > 0,
            NdaToSign = rows.Any(r => r.State == AppState.NdaPending),
            NdaSigned = signed,
            Applications = rows.Select(r =>
            {
                var mine = changes.Where(c => c.ApplicationId == r.Id && c.ReasonCode == null).ToList();
                var ended = r.State is AppState.NotAccepted or AppState.NotPassed or AppState.Withdrawn;
                var at = Flow.Position(ended ? mine.Last(c => c.ToState == r.State).FromState : r.State);
                return new
                {
                    r.Id,
                    Key = r.RecordKey,
                    Service = ServiceName(r.ServiceCode),
                    r.State,
                    Label = Flow.Label(r.State),
                    Since = r.StateSince,
                    Ended = ended,
                    MayWithdraw = Flow.Find(r.State, "withdraw") is not null,
                    Todo = Todo(r, state, waiting),
                    Steps = Flow.Diagram.Select((s, i) => new { s.Name, s.Who, State = i < at ? "done" : i > at ? "later" : ended ? "ended" : r.State == AppState.Active ? "done" : "now" }),
                    History = mine.Select(c => new { c.ChangedAt, To = Flow.Label(c.ToState) }),
                };
            }),
        };
    }

    /// <summary>What the vendor must still do: contract, bank, capacity.</summary>
    private static List<string> Todo(ApplicationRecord row, VendorSetupState state, HashSet<Guid> waiting)
    {
        var todo = new List<string>();
        if (row.State == AppState.Contracting && waiting.Contains(row.Id))
        {
            todo.Add("contract");
        }

        if (row.State == AppState.Onboarding && row.NeedsBank && !state.HasBank)
        {
            todo.Add("bank");
        }

        if (row.State == AppState.Onboarding && !state.Capacity.Contains(row.ServiceCode))
        {
            todo.Add("capacity");
        }

        return todo;
    }

    public async Task<bool> WithdrawAsync(ICurrentUser me, Guid id, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        var done = false;
        await session.RunAsync(
            async token =>
            {
                await session.JoinAsync(db, token);
                var row = await LockAsync(id, token);
                if (row is null || row.UserId != me.UserId || Flow.Find(row.State, "withdraw") is null)
                {
                    return;
                }

                await MoveAsync(row, "withdraw", me.UserId, token);
                await CancelContractsAsync(row, token);
                done = true;
            },
            ct);
        return done;
    }

    /// <summary>The text to sign, or null when nothing waits for a signature.</summary>
    public async Task<object?> NdaAsync(ICurrentUser me, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        if (!await db.Applications.AnyAsync(a => a.UserId == me.UserId && a.State == AppState.NdaPending, ct) || await vendors.OfUserAsync(me.UserId, ct) is not { } vendor)
        {
            return null;
        }

        return new { Text = NdaText.For(vendor.Name, vendor.Address, clock.GetUtcNow()), vendor.Name, NdaText.Version };
    }

    /// <summary>Signs once for all services. Problems: nothing-to-sign, agree, signature, or a file problem.</summary>
    public async Task<string?> SignAsync(ICurrentUser me, Signature s, string? ip, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        ArgumentNullException.ThrowIfNull(s);
        if (!await db.Applications.AnyAsync(a => a.UserId == me.UserId && a.State == AppState.NdaPending, ct) || await vendors.OfUserAsync(me.UserId, ct) is not { } vendor)
        {
            return "nothing-to-sign";
        }

        var id = SequentialId.Create(clock.GetUtcNow());
        var (signature, wrong) = await SignatureAsync(me, s, id, ct);
        if (signature is null)
        {
            return wrong;
        }

        var text = SignedText(NdaText.For(vendor.Name, vendor.Address, clock.GetUtcNow()), signature, me, NdaText.Version);
        var document = await documents.SaveTextAsync(new NewDocument(ContractType, id, me.SubjectId, DocumentKind.Nda, "nda-signed.txt", System.Text.Encoding.UTF8.GetBytes(text), me.UserId), ct);
        var ok = false;
        try
        {
            await session.RunAsync(
                async token =>
                {
                    await session.JoinAsync(db, token);
                    db.ChangeTracker.Clear();

                    // One signature at a time for each person.
                    var rows = await db.Applications.FromSql($"SELECT * FROM [onboarding].[Application] WITH (UPDLOCK, ROWLOCK) WHERE [UserId] = {me.UserId} AND [State] = 'NdaPending'").ToListAsync(token);
                    if (rows.Count == 0)
                    {
                        return;
                    }

                    db.Contracts.Add(new Contract
                    {
                        Id = id,
                        VendorId = vendor.VendorId,
                        SubjectId = me.SubjectId,
                        Kind = Nda,
                        TemplateVersion = NdaText.Version,
                        DocumentId = document,
                        State = "Signed",
                        SignedAt = Now,
                        SignerIpEnc = ip is null ? null : await pii.ProtectAsync(ip, new PiiLocation(ContractType, "SignerIpEnc", id, me.SubjectId, DataGroup.Contracts), token),
                        SignatureDocumentId = signature.Picture,
                    });
                    await audit.WriteAsync(new AuditEvent("contract.sign", ContractType, id) { ActorUserId = me.UserId, FieldGroups = nameof(DataGroup.Contracts), Purpose = Nda }, token);
                    foreach (var row in rows)
                    {
                        await MoveAsync(row, Flow.SignAction(row.Route, row.IsShortForm, row.NeedsContract), me.UserId, token);
                    }

                    ok = true;
                },
                ct);
        }
        finally
        {
            if (!ok)
            {
                await DropAsync(me, document, signature);
            }
        }

        return ok ? null : "nothing-to-sign";
    }

    public async Task<(string FileName, byte[] Content)?> SignedNdaAsync(ICurrentUser me, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        var id = await db.Contracts.AsNoTracking().Where(c => c.SubjectId == me.SubjectId && c.Kind == Nda && c.State == "Signed").OrderByDescending(c => c.SignedAt).Select(c => c.DocumentId).FirstOrDefaultAsync(ct);
        return id is { } d && await documents.FindAsync(d, me.SubjectId, ct) is { } info && await documents.OpenAsync(d, me.SubjectId, me.UserId, "own-download", ct) is { } content ? (info.FileName, content) : null;
    }

    /// <summary>Checks the name and keeps a drawn picture.</summary>
    private async Task<(CheckedSignature? Signature, string? Problem)> SignatureAsync(ICurrentUser me, Signature s, Guid contract, CancellationToken ct)
    {
        if (!s.Agree)
        {
            return (null, "agree");
        }

        var name = string.Join(' ', (s.Name ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries));
        if (name.Length is < 2 or > 120 || name.Any(char.IsControl) || s.Way is not ("typed" or "drawn"))
        {
            return (null, "signature");
        }

        if (s.Way == "typed")
        {
            return (new CheckedSignature(name, s.Way, null), null);
        }

        var content = new byte[Math.Max(0, (s.Picture?.Length ?? 0) * 3 / 4)];
        if (s.Picture is null || s.Picture.Length > 400_000 || !Convert.TryFromBase64String(s.Picture, content, out var length) || length == 0)
        {
            return (null, "signature");
        }

        var saved = await documents.SaveAsync(new NewDocument(ContractType, contract, me.SubjectId, DocumentKind.Signature, "signature.png", content[..length], me.UserId), ct);
        return saved.Problem is not null ? (null, saved.Problem) : (new CheckedSignature(name, s.Way, saved.Id), null);
    }

    private string SignedText(string text, CheckedSignature s, ICurrentUser me, string version) => string.Join(
        "\n",
        text,
        string.Empty,
        "Signed by: " + s.Name,
        "Way: " + (s.Way == "drawn" ? "drawn, see the signature picture" : "typed"),
        "Time (UTC): " + Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
        "Account: " + me.UserId.ToString("D"),
        "Text version: " + version);

    /// <summary>Signed in another window, or failed: no half-signed files stay behind.</summary>
    private async Task DropAsync(ICurrentUser me, Guid document, CheckedSignature s)
    {
        await documents.RemoveAsync(document, me.SubjectId, me.UserId, CancellationToken.None);
        if (s.Picture is { } p)
        {
            await documents.RemoveAsync(p, me.SubjectId, me.UserId, CancellationToken.None);
        }
    }

    private Task<ApplicationRecord?> LockAsync(Guid id, CancellationToken ct)
    {
        db.ChangeTracker.Clear();
        return db.Applications.FromSql($"SELECT * FROM [onboarding].[Application] WITH (UPDLOCK, ROWLOCK) WHERE [Id] = {id}").SingleOrDefaultAsync(ct);
    }

    /// <summary>Two steps in the same instant still have an order.</summary>
    private async Task<DateTime> StepTimeAsync(Guid application, CancellationToken ct)
    {
        var last = await db.StateChanges.Where(c => c.ApplicationId == application).MaxAsync(c => (DateTime?)c.ChangedAt, ct);

        // The database keeps whole milliseconds, so the comparison does too.
        var now = new DateTime(Now.Ticks - (Now.Ticks % TimeSpan.TicksPerMillisecond), DateTimeKind.Utc);
        return last is { } l && l >= now ? l.AddMilliseconds(1) : now;
    }

    private async Task MoveAsync(ApplicationRecord row, string action, Guid by, CancellationToken ct, string? reason = null, DateTime? due = null)
    {
        var step = Flow.Find(row.State, action) ?? throw new InvalidOperationException($"Step '{action}' is not possible from '{row.State}'.");
        var at = await StepTimeAsync(row.Id, ct);
        var change = new StateChange { Id = SequentialId.Create(clock.GetUtcNow()), ApplicationId = row.Id, SubjectId = row.SubjectId, FromState = row.State, ToState = step.To, ByUserId = by, ChangedAt = at };
        if (reason is not null)
        {
            change.ReasonEnc = await pii.ProtectAsync(reason, ReasonPlace(change), ct);
        }

        db.StateChanges.Add(change);
        row.State = step.To;
        row.StateSince = Now;
        row.WaitsFor = step.To switch { AppState.Contracting => "BuHead", AppState.Onboarding => "Vendor", _ => null };

        // Work for HR or a BU Head is due after two working days; then they are reminded once.
        var rule = step.To switch
        {
            AppState.HrReview or AppState.HeldForHr => ReminderHr,
            AppState.BuReview => ReminderBu,
            AppState.AssessmentAssigned => ReminderTest,
            AppState.AssessmentReview => ReminderResult,
            AppState.Contracting => ReminderContract,
            AppState.Onboarding => ReminderVendor,
            _ => null,
        };
        row.DueAt = due ?? (rule is null ? null : calendar.AddWorkingDays(Now, 2));
        await db.SaveChangesAsync(ct);
        await reminders.CancelAsync(RecordType, row.Id, ct);
        if (rule is not null)
        {
            await reminders.PlanAsync(rule, RecordType, row.Id, row.DueAt!.Value, ct);
        }

        await audit.WriteAsync(new AuditEvent("application." + action, RecordType, row.Id) { ActorUserId = by, Purpose = step.To }, ct);
    }
}
