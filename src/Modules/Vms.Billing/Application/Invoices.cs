using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Vms.Billing.Data;
using Vms.Billing.Domain;
using Vms.Contracts;
using Vms.Security;
using Vms.Security.Data;
using Vms.Shared;

namespace Vms.Billing.Application;

public sealed record InvoiceSearch(string? Text, string? State, int? Page);

public sealed record PrepareBody(bool Running);

public sealed record UnitsBody(decimal? Units, string? Reason, string? Version);

public sealed record RateBody(decimal? Rate, string? Currency, string? PaymentTerm, string? Reason, string? Version);

/// <summary>Reason only when it is not accepted.</summary>
public sealed record InvoiceDecision(bool? Accept, string? Reason, string? Version);

public sealed record PaymentBody(DateOnly? PaidOn, string? Reference, string? Version);

/// <summary>Invoices from completed files. People approve every step, and time never approves (INV-02).</summary>
public sealed class Invoices(BillingDbContext db, DbSession session, RecordKeys keys, IPiiProtector pii, IAuditLog audit, IWorkFacts work, IJobSetup setup, IJobAccess jobs, IRates rates, IUnits units, IPermissions permissions, IPeople people, IVendorDetails details, IVendorProfiles profiles, IContacts contacts, IEmails emails, IReminders reminders, IWorkCalendar calendar, IAssistant assistant, ICodeLists lists, TimeProvider clock) : IInvoiceFacts, IStartPart, IReport
{
    public const string RecordType = "billing.Invoice";
    internal const string AlertPm = "invoice-pm-alert";
    internal const string LatePm = "invoice-pm-late";
    internal const string AlertVendor = "invoice-vendor-alert";
    internal const string AlertFinance = "invoice-finance-alert";
    private const string AiPurpose = "AI-08";
    private const int PageSize = 25;

    private static readonly string[] WholeUnit = ["BuHead", "Manager"];

    public string Code => "invoices";

    public string Name => "Invoices by status";

    public string Action => "invoices.read";

    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    private DateOnly Today => calendar.DayOf(Now);

    /// <summary>One invoice for each vendor, customer, service, Project Manager, unit and period. Reader: only their titles. Running: also the period that is not over.</summary>
    public async Task<int> PrepareAsync(ICurrentUser? me, bool running, CancellationToken ct)
    {
        var cycles = await setup.CyclesAsync(ct);
        var titles = (await setup.TitlesAsync(null, ct)).ToDictionary(t => t.Id);
        if (me is not null)
        {
            var heads = await units.OfAsync(me.UserId, "BuHead", ct);
            var pms = await units.OfAsync(me.UserId, "ProjectManager", ct);
            titles = titles.Where(t => heads.Contains(t.Value.UnitId) || (t.Value.PmUserId == me.UserId && pms.Contains(t.Value.UnitId))).ToDictionary(t => t.Key, t => t.Value);
        }

        var made = new List<Guid>();
        await session.RunAsync(
            async token =>
            {
                made.Clear();
                await session.JoinAsync(db, token);
                db.ChangeTracker.Clear();
                await db.Database.ExecuteSqlAsync($"DECLARE @r int; EXEC @r = sp_getapplock @Resource = N'vms-invoices', @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 20000; IF @r < 0 THROW 50003, 'Invoices are busy.', 1;", token);
                var done = await work.CompletedAsync(calendar.EndOf(Today.AddDays(-400)), Now.AddMinutes(1), token);
                var billed = new HashSet<Guid>();
                foreach (var part in done.Select(d => d.JobId).Chunk(1000))
                {
                    billed.UnionWith(await db.Lines.AsNoTracking().Where(l => part.Contains(l.JobId)).Select(l => l.JobId).ToListAsync(token));
                }

                var open = from d in done
                           where !billed.Contains(d.JobId) && titles.ContainsKey(d.TitleId)
                           let t = titles[d.TitleId]
                           let cycle = cycles.TryGetValue(t.Id, out var c) ? c : ("MONTH", 1)
                           let period = BillingPeriod.Of(cycle.Item1, calendar.DayOf(d.CompletedAt))
                           where running || period.To < Today
                           group (Job: d, Alert: cycle.Item2) by (d.VendorId, t.CustomerId, t.UnitId, t.PmUserId, d.Service, d.Unit, period.From, period.To);
                foreach (var g in open.OrderBy(g => g.Key.From).ToList())
                {
                    var k = g.Key;
                    var to = k.To < Today ? k.To : Today;
                    var due = calendar.AddWorkingDays(Now, 5);
                    var alert = g.Max(x => x.Alert);
                    var invoice = new Invoice { Id = SequentialId.Create(clock.GetUtcNow()), RecordKey = await keys.NextAsync("INV", token), VendorId = k.VendorId, SubjectId = await details.SubjectAsync(k.VendorId, token), CustomerId = k.CustomerId, BusinessUnitId = k.UnitId, PmUserId = k.PmUserId, ServiceCode = k.Service, UnitCode = k.Unit, PeriodFrom = k.From, PeriodTo = to, AlertDays = alert, State = InvoiceState.PmReview, StateSince = Now, CreatedAt = Now, DueAt = due };
                    await RateFromContractAsync(invoice, token);
                    db.Invoices.Add(invoice);
                    db.Lines.AddRange(g.Select(x => new InvoiceLine { Id = SequentialId.Create(clock.GetUtcNow()), InvoiceId = invoice.Id, JobId = x.Job.JobId, AgreedUnits = x.Job.Agreed, SentUnits = x.Job.Final, Units = x.Job.Final }));
                    db.Changes.Add(new InvoiceStateChange { Id = SequentialId.Create(clock.GetUtcNow()), InvoiceId = invoice.Id, SubjectId = invoice.SubjectId, FromState = "None", ToState = InvoiceState.PmReview, ActionCode = "prepare", ByUserId = me?.UserId ?? WellKnown.SystemUser, ChangedAt = Now });
                    await db.SaveChangesAsync(token);
                    await PlanPmAsync(invoice, token);
                    await audit.WriteAsync(new AuditEvent("invoice.prepare", RecordType, invoice.Id) { ActorUserId = me?.UserId, FieldGroups = nameof(DataGroup.Finance) }, token);
                    made.Add(invoice.Id);
                }

                // A contract that was signed later gives the rate.
                foreach (var waiting in await db.Invoices.Where(i => i.State == InvoiceState.PmReview && i.RateSource == null).ToListAsync(token))
                {
                    await RateFromContractAsync(waiting, token);
                }

                await db.SaveChangesAsync(token);
            },
            ct);
        foreach (var id in made)
        {
            var invoice = await db.Invoices.AsNoTracking().SingleAsync(i => i.Id == id, ct);
            await TellPmAsync(invoice, "Invoice Ready for Review and Approval", "The vendor invoice is available for your review and approval. Nothing is approved automatically.", ct);
        }

        return made.Count;
    }

    public async Task<object> SearchAsync(ICurrentUser me, InvoiceSearch q, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        ArgumentNullException.ThrowIfNull(q);
        var all = (await VisibleAsync(me, ct)).Where(i => string.IsNullOrEmpty(q.State) || i.State == q.State).OrderBy(i => InvoiceState.IsDone(i.State)).ThenByDescending(i => i.CreatedAt).ThenByDescending(i => i.Id).ToList();
        var names = await details.LinesAsync(me.UserId, [.. all.Select(i => i.VendorId).Distinct()], ct);
        var publishers = (await setup.CustomersAsync(ct)).ToDictionary(c => c.Id, c => c.Name);
        var text = q.Text?.Trim();
        bool Has(string? value) => value?.Contains(text!, StringComparison.OrdinalIgnoreCase) == true;
        var found = all.Where(i => string.IsNullOrEmpty(text) || Has(i.RecordKey) || Has(names.GetValueOrDefault(i.VendorId)?.Name) || Has(publishers.GetValueOrDefault(i.CustomerId))).ToList();
        var page = Math.Max(0, q.Page ?? 0);
        var sees = await SeesAmountsAsync(me, ct);
        var rows = new List<object>();
        foreach (var i in found.Skip(page * PageSize).Take(PageSize))
        {
            rows.Add(new { Key = i.RecordKey, Vendor = names.GetValueOrDefault(i.VendorId)?.Name ?? "Vendor", Customer = publishers.GetValueOrDefault(i.CustomerId), Service = lists.Name("services", i.ServiceCode), From = i.PeriodFrom, To = i.PeriodTo, i.State, Label = InvoiceState.Label(i.State), Due = i.DueAt, i.PayBy, Total = sees ? await TotalAsync(i, ct) : null, i.CurrencyCode });
        }

        await AuditReadAsync(me, "invoice.list", null, ct);
        return new { Total = found.Count, Pages = Math.Max(1, (found.Count + PageSize - 1) / PageSize), Now, MayPrepare = await permissions.CanAsync(me.UserId, "invoices.check", ct), Invoices = rows };
    }

    public async Task<object?> ReadAsync(ICurrentUser me, string key, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        if ((await VisibleAsync(me, ct)).FirstOrDefault(i => i.RecordKey == key) is not { } invoice)
        {
            return null;
        }

        var checks = invoice.State == InvoiceState.PmReview && await ChecksAsync(me, invoice, ct);
        var finance = await permissions.CanAsync(me.UserId, "invoices.finance", ct);
        var mayFinance = finance && invoice.State == InvoiceState.FinanceReview;
        await AuditReadAsync(me, "invoice.view", invoice.Id, ct);
        return await ViewAsync(me, invoice, (await details.LinesAsync(me.UserId, [invoice.VendorId], ct)).GetValueOrDefault(invoice.VendorId)?.Name ?? "Vendor", await SeesAmountsAsync(me, ct), new
        {
            Check = checks,
            Rate = checks && invoice.RateSource != "sow" && await permissions.CanAsync(me.UserId, "invoices.rate", ct),
            Finance = mayFinance,
            Pay = finance && invoice.State == InvoiceState.Approved && invoice.ApprovedByUserId != me.UserId,
            OwnApproval = finance && invoice.State == InvoiceState.Approved && invoice.ApprovedByUserId == me.UserId,
            Answer = false,
        }, checks || mayFinance ? await AiAsync(invoice, ct) : null, ct);
    }

    public async Task<object> MineAsync(ICurrentUser me, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        var rows = new List<object>();
        if (await profiles.OfUserAsync(me.UserId, ct) is { } vendor)
        {
            var publishers = (await setup.CustomersAsync(ct)).ToDictionary(c => c.Id, c => c.Name);
            foreach (var i in await OwnAsync(vendor.VendorId, ct))
            {
                rows.Add(new { Key = i.RecordKey, Customer = publishers.GetValueOrDefault(i.CustomerId), Service = lists.Name("services", i.ServiceCode), From = i.PeriodFrom, To = i.PeriodTo, i.State, Label = InvoiceState.Label(i.State), i.PayBy, Total = await TotalAsync(i, ct), i.CurrencyCode });
            }
        }

        return rows;
    }

    public async Task<object?> ReadMineAsync(ICurrentUser me, string key, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        return await profiles.OfUserAsync(me.UserId, ct) is { } vendor && (await OwnAsync(vendor.VendorId, ct)).FirstOrDefault(i => i.RecordKey == key) is { } invoice
            ? await ViewAsync(me, invoice, vendor.Name, true, new { Check = false, Rate = false, Finance = false, Pay = false, OwnApproval = false, Answer = invoice.State == InvoiceState.VendorReview }, null, ct) : null;
    }

    /// <summary>The amount of a line is corrected. Problems: not-found, invoice-units, reason, changed-elsewhere.</summary>
    public async Task<string?> SetUnitsAsync(ICurrentUser me, string key, Guid line, UnitsBody b, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        ArgumentNullException.ThrowIfNull(b);
        if (await ToCheckAsync(me, key, ct) is not { } seen || !await db.Lines.AnyAsync(l => l.Id == line && l.InvoiceId == seen.Id, ct))
        {
            return "not-found";
        }

        return b.Units is not (>= 0 and <= 1_000_000) || decimal.Round(b.Units.Value, 2) != b.Units ? "invoice-units"
            : b.Reason?.Trim().Length is not (>= 3 and <= 1000) ? "reason"
            : await ChangeAsync(me.UserId, seen, b.Version, InvoiceState.PmReview, "units", b.Reason, async (_, token) =>
            {
                var row = await db.Lines.SingleAsync(l => l.Id == line, token);
                row.Units = b.Units.Value;
            }, ct);
    }

    /// <summary>A BU Head enters the rate when no contract gives one. Problems: not-found, invoice-rate, reason, changed-elsewhere.</summary>
    public async Task<string?> SetRateAsync(ICurrentUser me, string key, RateBody b, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        ArgumentNullException.ThrowIfNull(b);
        if (await ToCheckAsync(me, key, ct) is not { RateSource: not "sow" } seen)
        {
            return "not-found";
        }

        return b.Rate is not (> 0 and <= 1_000_000) || decimal.Round(b.Rate.Value, 4) != b.Rate || lists.Get("currencies").All(c => c.Code != b.Currency) || lists.Get("paymentTerms").All(c => c.Code != b.PaymentTerm) ? "invoice-rate"
            : b.Reason?.Trim().Length is not (>= 3 and <= 1000) ? "reason"
            : await ChangeAsync(me.UserId, seen, b.Version, InvoiceState.PmReview, "rate", b.Reason, async (row, token) =>
            {
                row.RateSource = "person";
                row.CurrencyCode = b.Currency;
                row.PaymentTermCode = b.PaymentTerm;
                row.RateEnc = await pii.ProtectAsync(b.Rate.Value.ToString("0.####", CultureInfo.InvariantCulture), RatePlace(row), token);
            }, ct);
    }

    /// <summary>The Project Manager or BU Head approves. Problems: not-found, invoice-no-rate, changed-elsewhere.</summary>
    public async Task<string?> ApproveAsync(ICurrentUser me, string key, string? version, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        if (await ToCheckAsync(me, key, ct) is not { } seen)
        {
            return "not-found";
        }

        if (seen.RateEnc is null)
        {
            return "invoice-no-rate";
        }

        var problem = await ChangeAsync(me.UserId, seen, version, InvoiceState.VendorReview, "pm-approve", null, async (row, token) =>
        {
            row.DueAt = calendar.AddWorkingDays(Now, 3);
            await reminders.PlanAsync(AlertVendor, RecordType, row.Id, calendar.AddWorkingDays(Now, 2), token);
        }, ct);
        if (problem is null)
        {
            await TellVendorAsync(seen, "Invoice ready for your approval", "Your invoice is ready. Please check it, and accept or reject it", ct);
        }

        return problem;
    }

    /// <summary>The vendor accepts or rejects. Problems: not-found, choose, reason, changed-elsewhere.</summary>
    public async Task<string?> AnswerAsync(ICurrentUser me, string key, InvoiceDecision d, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        ArgumentNullException.ThrowIfNull(d);
        if (await profiles.OfUserAsync(me.UserId, ct) is not { } vendor || (await OwnAsync(vendor.VendorId, ct)).FirstOrDefault(i => i.RecordKey == key) is not { State: InvoiceState.VendorReview } seen)
        {
            return "not-found";
        }

        if (DecisionProblem(d) is { } wrong)
        {
            return wrong;
        }

        var accept = d.Accept!.Value;
        var problem = await ChangeAsync(me.UserId, seen, d.Version, accept ? InvoiceState.FinanceReview : InvoiceState.PmReview, accept ? "vendor-accept" : "vendor-reject", accept ? null : d.Reason, async (row, token) =>
        {
            if (accept)
            {
                row.DueAt = calendar.AddWorkingDays(Now, 5);
                await reminders.PlanAsync(AlertFinance, RecordType, row.Id, calendar.AddWorkingDays(Now, 4), token);
            }
            else
            {
                row.DueAt = calendar.AddWorkingDays(Now, 5);
                await PlanPmAsync(row, token);
            }
        }, ct);
        if (problem is null && accept)
        {
            await TellFinanceAsync(seen, ct);
        }
        else if (problem is null)
        {
            await TellPmAsync(seen, "Invoice rejected by the vendor", "The vendor rejected the invoice and gave a reason. Please check it again.", ct);
        }

        return problem;
    }

    /// <summary>Finance approves or returns it. Problems: not-found, choose, reason, changed-elsewhere.</summary>
    public async Task<string?> FinanceAsync(ICurrentUser me, string key, InvoiceDecision d, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        ArgumentNullException.ThrowIfNull(d);
        if ((await VisibleAsync(me, ct)).FirstOrDefault(i => i.RecordKey == key) is not { State: InvoiceState.FinanceReview } seen)
        {
            return "not-found";
        }

        if (DecisionProblem(d) is { } wrong)
        {
            return wrong;
        }

        var accept = d.Accept!.Value;
        var problem = await ChangeAsync(me.UserId, seen, d.Version, accept ? InvoiceState.Approved : InvoiceState.PmReview, accept ? "finance-approve" : "finance-return", accept ? null : d.Reason, async (row, token) =>
        {
            if (accept)
            {
                row.ApprovedByUserId = me.UserId;
                row.ApprovedAt = Now;
                row.PayBy = Today.AddDays(BillingPeriod.Days(row.PaymentTermCode));
                row.DueAt = null;
            }
            else
            {
                row.DueAt = calendar.AddWorkingDays(Now, 5);
                await PlanPmAsync(row, token);
            }
        }, ct);
        if (problem is null && !accept)
        {
            await TellPmAsync(seen, "Invoice returned by Finance", "Finance returned the invoice and gave a reason. Please check it again.", ct);
        }

        return problem;
    }

    /// <summary>Paid outside VMS. Never by the person who approved (INV-04). Problems: not-found, invoice-own, invoice-paid-on, invoice-reference, changed-elsewhere.</summary>
    public async Task<string?> PayAsync(ICurrentUser me, string key, PaymentBody b, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        ArgumentNullException.ThrowIfNull(b);
        if ((await VisibleAsync(me, ct)).FirstOrDefault(i => i.RecordKey == key) is not { State: InvoiceState.Approved } seen)
        {
            return "not-found";
        }

        if (seen.ApprovedByUserId == me.UserId)
        {
            return "invoice-own";
        }

        if (b.PaidOn is not { } day || day > Today || day < calendar.DayOf(seen.ApprovedAt!.Value))
        {
            return "invoice-paid-on";
        }

        var reference = b.Reference?.Trim() ?? string.Empty;
        if (reference.Length > 100)
        {
            return "invoice-reference";
        }

        var problem = await ChangeAsync(me.UserId, seen, b.Version, InvoiceState.Paid, "paid", null, async (row, token) =>
        {
            var payment = new Payment { Id = SequentialId.Create(clock.GetUtcNow()), InvoiceId = row.Id, SubjectId = row.SubjectId, PaidOn = day, MarkedByUserId = me.UserId, MarkedAt = Now };
            payment.ReferenceEnc = reference.Length == 0 ? null : await pii.ProtectAsync(reference, ReferencePlace(payment), token);
            db.Payments.Add(payment);
            row.DueAt = null;
        }, ct);
        if (problem is null)
        {
            await TellVendorAsync(seen, "Invoice paid", "Your invoice was marked as paid", ct);
        }

        return problem;
    }

    /// <summary>Amounts, units and rates only. Problems: not-found, invoice-no-rate, already, ai-off, ai-limit.</summary>
    public async Task<string?> AskAiAsync(ICurrentUser me, string key, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        if (await AiInvoiceAsync(me, key, ct) is not { } invoice)
        {
            return "not-found";
        }

        if (invoice.RateEnc is not { } cipher)
        {
            return "invoice-no-rate";
        }

        if (await assistant.LatestAsync(RecordType, invoice.Id, AiPurpose, ct) is { Answer.State: "Requested" })
        {
            return "already";
        }

        var lines = await LinesAsync(invoice.Id, ct);
        var input = new Dictionary<string, string>
        {
            ["lines"] = string.Join('\n', lines.Select((l, n) => string.Create(CultureInfo.InvariantCulture, $"Line {n + 1}: agreed={l.AgreedUnits:0.##} sent={l.SentUnits:0.##} billed={l.Units:0.##}"))),
            ["rate"] = await pii.UnprotectAsync(cipher, RatePlace(invoice), ct),
        };
        return (await assistant.StartAsync(new AssistRequest(AiPurpose, RecordType, invoice.Id, WellKnown.OrganizationSubject, me.UserId, input), ct)).Problem;
    }

    public async Task<string?> JudgeAiAsync(ICurrentUser me, string key, bool useful, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        if (await AiInvoiceAsync(me, key, ct) is not { } invoice || await assistant.LatestAsync(RecordType, invoice.Id, AiPurpose, ct) is not { Answer.State: "Ready" } latest)
        {
            return "not-found";
        }

        await assistant.DecideAsync(latest.Id, WellKnown.OrganizationSubject, me.UserId, useful ? "Accepted" : "Rejected", [], ct);
        return null;
    }

    public async Task<IReadOnlyList<OpenInvoice>> OpenAsync(CancellationToken ct) =>
        [.. (await db.Invoices.AsNoTracking().Where(i => i.State != InvoiceState.Paid).OrderBy(i => i.CreatedAt).ToListAsync(ct)).Select(i => new OpenInvoice(i.RecordKey, InvoiceState.Label(i.State), i.DueAt, i.PayBy))];

    public Task<int> OpenOfVendorAsync(Guid vendorId, CancellationToken ct) => db.Invoices.CountAsync(i => i.VendorId == vendorId && i.State != InvoiceState.Paid, ct);

    public async Task<IReadOnlyList<StartTile>> TilesAsync(ICurrentUser me, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        var tiles = new List<StartTile>();
        if (await permissions.CanAsync(me.UserId, "registration.self", ct))
        {
            if (await profiles.OfUserAsync(me.UserId, ct) is { } vendor)
            {
                var own = await OwnAsync(vendor.VendorId, ct);
                tiles.Add(new StartTile("Invoices to check", own.Count(i => i.State == InvoiceState.VendorReview), "/my-invoices", 50));
            }

            return tiles;
        }

        if (!await permissions.CanAsync(me.UserId, "invoices.read", ct))
        {
            return tiles;
        }

        var all = await VisibleAsync(me, ct);
        if (await permissions.CanAsync(me.UserId, "invoices.check", ct))
        {
            tiles.Add(new StartTile("Invoices to check", all.Count(i => i.State == InvoiceState.PmReview), "/invoices", 50));
        }

        if (await permissions.CanAsync(me.UserId, "invoices.finance", ct))
        {
            tiles.Add(new StartTile("Invoices to approve", all.Count(i => i.State == InvoiceState.FinanceReview), "/invoices", 50));
            tiles.Add(new StartTile("Invoices to pay", all.Count(i => i.State == InvoiceState.Approved), "/invoices", 51));
        }

        tiles.Add(new StartTile("Invoices past their date", all.Count(i => i.DueAt < Now || (i.State == InvoiceState.Approved && i.PayBy < Today)), "/invoices", 52, true));
        return tiles;
    }

    /// <summary>Counts only. Nothing in it names a person.</summary>
    public async Task<ReportTable> RunAsync(ICurrentUser me, DateOnly from, DateOnly to, CancellationToken ct)
    {
        var publishers = (await setup.CustomersAsync(ct)).ToDictionary(c => c.Id, c => c.Name);
        var rows = (await VisibleAsync(me, ct)).Where(i => i.PeriodTo >= from && i.PeriodFrom <= to).GroupBy(i => (i.CustomerId, i.ServiceCode))
            .Select(g => (IReadOnlyList<string>)[publishers.GetValueOrDefault(g.Key.CustomerId) ?? string.Empty, lists.Name("services", g.Key.ServiceCode), .. InvoiceState.All.Select(s => g.Count(i => i.State == s).ToString(CultureInfo.InvariantCulture))])
            .OrderBy(r => r[0], StringComparer.Ordinal).ThenBy(r => r[1], StringComparer.Ordinal).ToList();
        return new ReportTable(["Customer", "Service", .. InvoiceState.All.Select(InvoiceState.Label)], rows);
    }

    internal async Task<Invoice?> FindAsync(Guid id, CancellationToken ct) => await db.Invoices.AsNoTracking().SingleOrDefaultAsync(i => i.Id == id, ct);

    internal async Task TellPmAsync(Invoice i, string subject, string text, CancellationToken ct)
    {
        var to = new HashSet<string>(await units.EmailsAsync(i.BusinessUnitId, "BuHead", ct));
        if (await contacts.EmailOfAsync(i.PmUserId, ct) is { } pm)
        {
            to.Add(pm);
        }

        foreach (var address in to)
        {
            await emails.SendAsync(new EmailMessage(address, await SubjectAsync(i, subject, ct), $"{text}\n\nPlease sign in: {contacts.WebAddress}/invoices/{i.RecordKey}\n\nBest regards,\nVendor Management Team"), ct);
        }
    }

    internal async Task TellVendorAsync(Invoice i, string subject, string text, CancellationToken ct)
    {
        if (await details.ContactAsync(i.VendorId, ct) is { } to && await contacts.EmailOfAsync(to.UserId, ct) is { } address)
        {
            await emails.SendAsync(new EmailMessage(address, await SubjectAsync(i, subject, ct), $"Dear {to.Name},\n\n{text}: {contacts.WebAddress}/my-invoices/{i.RecordKey}\n\nBest regards,\nVendor Management Team"), ct);
        }
    }

    internal async Task TellFinanceAsync(Invoice i, CancellationToken ct)
    {
        foreach (var address in await contacts.EmailsOfRoleAsync("FinancialTeam", ct))
        {
            await emails.SendAsync(new EmailMessage(address, await SubjectAsync(i, "Invoice Ready for Review and Approval", ct), $"Dear Finance Team,\n\nThe vendor invoice is available for your review and approval. Please sign in: {contacts.WebAddress}/invoices/{i.RecordKey}\n\nBest regards,\nVendor Management Team"), ct);
        }
    }

    private static PiiLocation RatePlace(Invoice i) => new("billing.Invoice", "RateEnc", i.Id, i.SubjectId, DataGroup.Finance);

    private static PiiLocation ReasonPlace(InvoiceStateChange c) => new("billing.InvoiceStateChange", "ReasonEnc", c.Id, c.SubjectId, DataGroup.Finance);

    private static PiiLocation ReferencePlace(Payment p) => new("billing.Payment", "ReferenceEnc", p.Id, p.SubjectId, DataGroup.Finance);

    private static decimal Amount(decimal quantity, decimal rate) => Math.Round(quantity * rate, 2, MidpointRounding.AwayFromZero);

    private static string? DecisionProblem(InvoiceDecision d) => d.Accept is null ? "choose" : d.Accept == false && d.Reason?.Trim().Length is not (>= 3 and <= 1000) ? "reason" : null;

    private static string Step(string action) => action switch
    {
        "prepare" => "Prepared",
        "units" => "Amount corrected",
        "rate" => "Rate entered",
        "pm-approve" => "Approved by the Project Manager or BU Head",
        "vendor-accept" => "Accepted by the vendor",
        "vendor-reject" => "Rejected by the vendor",
        "finance-approve" => "Approved by Finance",
        "finance-return" => "Returned by Finance",
        _ => "Marked as paid",
    };

    private async Task<string> SubjectAsync(Invoice i, string subject, CancellationToken ct)
    {
        var customer = (await setup.CustomersAsync(ct)).FirstOrDefault(c => c.Id == i.CustomerId).Name;
        return $"{customer}: {lists.Name("services", i.ServiceCode)}: {i.PeriodFrom.ToString("MMMM yyyy", CultureInfo.InvariantCulture)} {subject}";
    }

    private async Task RateFromContractAsync(Invoice i, CancellationToken ct)
    {
        if (await rates.OfAsync(i.VendorId, i.ServiceCode, ct) is { } rate && rate.Unit == i.UnitCode)
        {
            i.RateSource = "sow";
            i.CurrencyCode = rate.Currency;
            i.PaymentTermCode = rate.PaymentTerm;
            i.RateEnc = await pii.ProtectAsync(rate.Rate.ToString("0.####", CultureInfo.InvariantCulture), RatePlace(i), ct);
        }
    }

    private async Task PlanPmAsync(Invoice i, CancellationToken ct)
    {
        await reminders.PlanAsync(AlertPm, RecordType, i.Id, calendar.AddWorkingDays(Now, Math.Max(0, 5 - i.AlertDays)), ct);
        await reminders.PlanAsync(LatePm, RecordType, i.Id, i.DueAt!.Value, ct);
    }

    private async Task<string?> ChangeAsync(Guid by, Invoice seen, string? version, string to, string action, string? reason, Func<Invoice, CancellationToken, Task> change, CancellationToken ct)
    {
        string? problem = null;
        await session.RunAsync(
            async token =>
            {
                await session.JoinAsync(db, token);
                db.ChangeTracker.Clear();
                var row = await db.Invoices.FromSql($"SELECT * FROM [billing].[Invoice] WITH (UPDLOCK, ROWLOCK) WHERE [Id] = {seen.Id}").SingleAsync(token);
                if (row.State != seen.State || version != Convert.ToBase64String(row.RowVersion))
                {
                    problem = "changed-elsewhere";
                    return;
                }

                var last = await db.Changes.Where(c => c.InvoiceId == row.Id).MaxAsync(c => c.ChangedAt, token);
                var now = new DateTime(Now.Ticks - (Now.Ticks % TimeSpan.TicksPerMillisecond), DateTimeKind.Utc);
                var step = new InvoiceStateChange { Id = SequentialId.Create(clock.GetUtcNow()), InvoiceId = row.Id, SubjectId = row.SubjectId, FromState = row.State, ToState = to, ActionCode = action, ByUserId = by, ChangedAt = last >= now ? last.AddMilliseconds(1) : now };
                step.ReasonEnc = reason is null ? null : await pii.ProtectAsync(reason.Trim(), ReasonPlace(step), token);
                db.Changes.Add(step);
                if (row.State != to)
                {
                    row.State = to;
                    row.StateSince = Now;
                    await reminders.CancelAsync(RecordType, row.Id, token);
                }

                await change(row, token);

                // A correction of a line also gives the invoice a new version.
                db.Entry(row).Property(x => x.StateSince).IsModified = true;
                await db.SaveChangesAsync(token);
                await audit.WriteAsync(new AuditEvent("invoice." + action, RecordType, row.Id) { ActorUserId = by, FieldGroups = nameof(DataGroup.Finance) }, token);
            },
            ct);
        return problem;
    }

    private async Task<object> ViewAsync(ICurrentUser me, Invoice i, string vendor, bool sees, object may, object? ai, CancellationToken ct)
    {
        var lines = await LinesAsync(i.Id, ct);
        var headers = await jobs.AllAsync([.. lines.Select(l => l.JobId)], ct);
        decimal? rate = sees && i.RateEnc is { } cipher ? decimal.Parse(await pii.UnprotectAsync(cipher, RatePlace(i), ct), CultureInfo.InvariantCulture) : null;
        var changes = await db.Changes.AsNoTracking().Where(c => c.InvoiceId == i.Id).OrderByDescending(c => c.ChangedAt).ToListAsync(ct);
        var names = await people.NamesAsync(me.UserId, [.. changes.Where(c => !c.ActionCode.StartsWith("vendor-", StringComparison.Ordinal)).Select(c => c.ByUserId).Distinct()], ct);
        var activity = new List<object>();
        foreach (var c in changes)
        {
            activity.Add(new { Step = Step(c.ActionCode), At = c.ChangedAt, By = c.ActionCode.StartsWith("vendor-", StringComparison.Ordinal) ? vendor : c.ByUserId == WellKnown.SystemUser ? "VMS" : names.GetValueOrDefault(c.ByUserId) ?? "Staff", Reason = c.ReasonEnc is { } r ? await pii.UnprotectAsync(r, ReasonPlace(c), ct) : null });
        }

        var payment = await db.Payments.AsNoTracking().SingleOrDefaultAsync(p => p.InvoiceId == i.Id, ct);
        return new
        {
            Key = i.RecordKey,
            Vendor = vendor,
            Customer = (await setup.CustomersAsync(ct)).FirstOrDefault(c => c.Id == i.CustomerId).Name,
            Service = lists.Name("services", i.ServiceCode),
            From = i.PeriodFrom,
            To = i.PeriodTo,
            UnitName = lists.Name("workUnits", i.UnitCode),
            i.State,
            Label = InvoiceState.Label(i.State),
            Due = i.DueAt,
            i.PayBy,
            Now,
            i.CurrencyCode,
            PaymentTerm = i.PaymentTermCode is { } term ? lists.Name("paymentTerms", term) : null,
            i.RateSource,
            Rate = rate,
            Total = rate is { } r2 ? lines.Sum(l => Amount(l.Units, r2)) : (decimal?)null,
            SeesAmounts = sees,
            Lines = lines.Select(l => new { l.Id, Job = headers.GetValueOrDefault(l.JobId)?.Key, headers.GetValueOrDefault(l.JobId)?.Article, headers.GetValueOrDefault(l.JobId)?.Title, l.AgreedUnits, l.SentUnits, l.Units, Amount = rate is { } r1 ? Amount(l.Units, r1) : (decimal?)null }),
            Activity = activity,
            Payment = payment is null ? null : new { payment.PaidOn, Reference = payment.ReferenceEnc is { } x ? await pii.UnprotectAsync(x, ReferencePlace(payment), ct) : null },
            Currencies = lists.Get("currencies"),
            PaymentTerms = lists.Get("paymentTerms"),
            May = may,
            Ai = ai,
            Version = Convert.ToBase64String(i.RowVersion),
        };
    }

    private async Task<object?> AiAsync(Invoice i, CancellationToken ct)
    {
        if (!assistant.IsOn(AiPurpose))
        {
            return null;
        }

        var latest = await assistant.LatestAsync(RecordType, i.Id, AiPurpose, ct);
        return new { latest?.Answer.State, Items = latest?.Answer.Values.FirstOrDefault(v => v.Field == "items")?.Value };
    }

    private async Task<decimal?> TotalAsync(Invoice i, CancellationToken ct)
    {
        if (i.RateEnc is not { } cipher)
        {
            return null;
        }

        var rate = decimal.Parse(await pii.UnprotectAsync(cipher, RatePlace(i), ct), CultureInfo.InvariantCulture);
        return (await db.Lines.AsNoTracking().Where(l => l.InvoiceId == i.Id).Select(l => l.Units).ToListAsync(ct)).Sum(u => Amount(u, rate));
    }

    private Task<List<InvoiceLine>> LinesAsync(Guid invoice, CancellationToken ct) => db.Lines.AsNoTracking().Where(l => l.InvoiceId == invoice).OrderBy(l => l.Id).ToListAsync(ct);

    private async Task<bool> SeesAmountsAsync(ICurrentUser me, CancellationToken ct) => await permissions.FieldAsync(me.UserId, "VM-026", ct) is 'F' or 'E' or 'V';

    /// <summary>Finance sees what reached it. Others see their units, and Project Managers their own.</summary>
    private async Task<List<Invoice>> VisibleAsync(ICurrentUser me, CancellationToken ct)
    {
        var roles = await permissions.RolesAsync(me.UserId, ct);
        var whole = new HashSet<Guid>();
        foreach (var role in WholeUnit.Where(roles.Contains))
        {
            whole.UnionWith(await units.OfAsync(me.UserId, role, ct));
        }

        var own = roles.Contains("ProjectManager") ? await units.OfAsync(me.UserId, "ProjectManager", ct) : [];
        var finance = roles.Contains("FinancialTeam");
        var all = await db.Invoices.AsNoTracking().ToListAsync(ct);
        return roles.Contains("CEO") ? all : [.. all.Where(i => whole.Contains(i.BusinessUnitId) || (i.PmUserId == me.UserId && own.Contains(i.BusinessUnitId)) || (finance && i.State is InvoiceState.FinanceReview or InvoiceState.Approved or InvoiceState.Paid))];
    }

    private async Task<bool> ChecksAsync(ICurrentUser me, Invoice i, CancellationToken ct) =>
        await permissions.CanAsync(me.UserId, "invoices.check", ct)
        && ((await units.OfAsync(me.UserId, "BuHead", ct)).Contains(i.BusinessUnitId) || (i.PmUserId == me.UserId && (await units.OfAsync(me.UserId, "ProjectManager", ct)).Contains(i.BusinessUnitId)));

    private async Task<Invoice?> ToCheckAsync(ICurrentUser me, string key, CancellationToken ct) =>
        await db.Invoices.AsNoTracking().SingleOrDefaultAsync(i => i.RecordKey == key && i.State == InvoiceState.PmReview, ct) is { } i && await ChecksAsync(me, i, ct) ? i : null;

    private async Task<Invoice?> AiInvoiceAsync(ICurrentUser me, string key, CancellationToken ct) =>
        (await VisibleAsync(me, ct)).FirstOrDefault(i => i.RecordKey == key) is { } i
        && ((i.State == InvoiceState.PmReview && await ChecksAsync(me, i, ct)) || (i.State == InvoiceState.FinanceReview && await permissions.CanAsync(me.UserId, "invoices.finance", ct))) ? i : null;

    /// <summary>The vendor sees an invoice when it was approved once.</summary>
    private async Task<List<Invoice>> OwnAsync(Guid vendor, CancellationToken ct) =>
        await db.Invoices.AsNoTracking().Where(i => i.VendorId == vendor && db.Changes.Any(c => c.InvoiceId == i.Id && c.ToState == InvoiceState.VendorReview)).OrderByDescending(i => i.CreatedAt).ToListAsync(ct);

    private Task AuditReadAsync(ICurrentUser me, string action, Guid? id, CancellationToken ct) => session.RunAsync(t => audit.WriteAsync(new AuditEvent(action, RecordType, id) { ActorUserId = me.UserId, FieldGroups = nameof(DataGroup.Finance) }, t), ct);
}
