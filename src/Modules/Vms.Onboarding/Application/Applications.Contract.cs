using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Vms.Contracts;
using Vms.Onboarding.Data;
using Vms.Onboarding.Domain;
using Vms.Security;
using Vms.Shared;

namespace Vms.Onboarding.Application;

internal static class ContractState
{
    public const string Proposed = "Proposed";
    public const string Sent = "Sent";
    public const string Returned = "Returned";
    public const string Signed = "Signed";
    public const string Cancelled = "Cancelled";
}

public sealed record NewTerms(string? Unit, decimal? Rate, string? Currency, decimal? BudgetHours, string? PaymentTerm);

/// <summary>Action: propose, send or return. TermId: the terms the person saw.</summary>
public sealed record ContractStep(string? Action, Guid? TermId, NewTerms? Terms, string? Reason);

public sealed record ContractSignature(string? Way, string? Name, string? Picture, bool Agree, Guid? TermId);

public sealed record ContractReturn(string? Reason, Guid? TermId);

public sealed record CapacityBody(string? Unit, decimal? PerDay);

/// <summary>Rates, MSA and SOW. The BU Head proposes the rate, HR checks and sends it, the vendor signs.</summary>
public sealed partial class Applications
{
    private const string TermType = "onboarding.CommercialTerm";

    public async Task<string?> ContractStepAsync(ICurrentUser me, string key, ContractStep step, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        ArgumentNullException.ThrowIfNull(step);
        if (await VisibleAsync(me, key, ct) is not { } seen)
        {
            return "not-found";
        }

        var reason = step.Reason?.Trim() ?? string.Empty;
        if (step.Action == "return" && reason.Length is < 3 or > 1000)
        {
            return "reason";
        }

        if (step.Action == "propose" && TermsProblem(seen.ServiceCode, step.Terms) is { } wrong)
        {
            return wrong;
        }

        string? problem = "not-allowed";
        ApplicationRecord? done = null;
        await session.RunAsync(
            async token =>
            {
                await session.JoinAsync(db, token);
                var row = (await LockAsync(seen.Id, token))!;
                var sow = await db.Contracts.SingleOrDefaultAsync(c => c.ApplicationId == row.Id && c.Kind == DocumentKind.Sow, token);
                var term = sow is null ? null : await db.Terms.SingleOrDefaultAsync(t => t.ContractId == sow.Id && !t.IsReplaced, token);
                if (step.Action is not { } action || !(await ContractActionsAsync(me, row, sow, token)).Contains(action))
                {
                    return;
                }

                if (step.TermId != term?.Id)
                {
                    problem = "changed-elsewhere";
                    return;
                }

                if (action == "propose")
                {
                    if (sow is null)
                    {
                        sow = new Contract { Id = SequentialId.Create(clock.GetUtcNow()), VendorId = row.VendorId, SubjectId = row.SubjectId, Kind = DocumentKind.Sow, TemplateVersion = ContractTexts.Version, ApplicationId = row.Id, State = ContractState.Proposed };
                        db.Contracts.Add(sow);
                    }

                    if (term is not null)
                    {
                        term.IsReplaced = true;
                    }

                    // The replaced row is saved first, because only one may be current.
                    sow.State = ContractState.Proposed;
                    sow.ProposedByUserId = me.UserId;
                    await db.SaveChangesAsync(token);
                    db.Terms.Add(await TermAsync(me, sow, step.Terms!, token));
                    await ContractMovedAsync(row, me.UserId, "terms-proposed", "HrTeam", null, token);
                }
                else if (action == "send")
                {
                    if (term!.ProposedByUserId == me.UserId)
                    {
                        problem = "second-person";
                        return;
                    }

                    sow!.State = ContractState.Sent;
                    sow.SentByUserId = me.UserId;
                    sow.SentAt = Now;
                    term.ApprovedByUserId = me.UserId;
                    await OfferMsaAsync(me, row, token);
                    await ContractMovedAsync(row, me.UserId, "contract-sent", "Vendor", null, token);
                }
                else
                {
                    sow!.State = ContractState.Returned;
                    await ContractMovedAsync(row, me.UserId, "contract-returned", "BuHead", reason, token);
                }

                await audit.WriteAsync(new AuditEvent("contract." + action, ContractType, sow.Id) { ActorUserId = me.UserId, FieldGroups = nameof(DataGroup.Contracts), Purpose = DocumentKind.Sow }, token);
                problem = null;
                done = row;
            },
            ct);
        if (done is not null)
        {
            await TellContractAsync(done, step.Action!, ct);
        }

        return problem;
    }

    /// <summary>The vendor's own MSA and SOWs. A text is shown only while it waits for a signature.</summary>
    public async Task<object> MyContractsAsync(ICurrentUser me, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        var rows = await db.Contracts.AsNoTracking().Where(c => c.SubjectId == me.SubjectId && c.Kind != Nda && (c.State == ContractState.Sent || c.State == ContractState.Signed)).OrderBy(c => c.Kind).ThenBy(c => c.SentAt).ToListAsync(ct);
        var vendor = rows.Count == 0 ? null : await vendors.OfUserAsync(me.UserId, ct);
        var services = await db.Applications.AsNoTracking().Where(a => a.UserId == me.UserId).ToDictionaryAsync(a => a.Id, a => a.ServiceCode, ct);
        var result = new List<object>();
        foreach (var c in rows)
        {
            var service = c.ApplicationId is { } a && services.TryGetValue(a, out var code) ? ServiceName(code) : null;
            var term = await db.Terms.AsNoTracking().SingleOrDefaultAsync(t => t.ContractId == c.Id && !t.IsReplaced, ct);
            var lines = term is null ? [] : await LinesAsync(term, false, ct);
            var waits = c.State == ContractState.Sent && vendor is not null;
            result.Add(new
            {
                c.Id,
                c.Kind,
                Service = service,
                c.State,
                c.SentAt,
                c.SignedAt,
                c.ValidFrom,
                TermId = term?.Id,
                Terms = lines,
                Text = !waits ? null : c.Kind == DocumentKind.Msa ? ContractTexts.Msa(vendor!.Name, vendor.Address, clock.GetUtcNow()) : ContractTexts.Sow(vendor!.Name, vendor.Address, service ?? string.Empty, lines, clock.GetUtcNow()),
                Name = waits ? vendor!.Name : null,
            });
        }

        return result;
    }

    /// <summary>Problems: nothing-to-sign, msa-first, changed-elsewhere, agree, signature, or a file problem.</summary>
    public async Task<string?> SignContractAsync(ICurrentUser me, Guid id, ContractSignature s, string? ip, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        ArgumentNullException.ThrowIfNull(s);
        var seen = await db.Contracts.AsNoTracking().SingleOrDefaultAsync(c => c.Id == id && c.SubjectId == me.SubjectId && c.State == ContractState.Sent, ct);
        if (seen is null || await vendors.OfUserAsync(me.UserId, ct) is not { } vendor)
        {
            return "nothing-to-sign";
        }

        var term = await db.Terms.AsNoTracking().SingleOrDefaultAsync(t => t.ContractId == id && !t.IsReplaced, ct);
        if (term?.Id != s.TermId)
        {
            return "changed-elsewhere";
        }

        if (seen.Kind == DocumentKind.Sow && !await db.Contracts.AnyAsync(c => c.SubjectId == me.SubjectId && c.Kind == DocumentKind.Msa && c.State == ContractState.Signed, ct))
        {
            return "msa-first";
        }

        var (signature, wrong) = await SignatureAsync(me, new Signature(s.Way, s.Name, s.Picture, s.Agree), id, ct);
        if (signature is null)
        {
            return wrong;
        }

        var service = seen.ApplicationId is { } a ? ServiceName(await db.Applications.Where(x => x.Id == a).Select(x => x.ServiceCode).SingleAsync(ct)) : string.Empty;
        var text = seen.Kind == DocumentKind.Msa
            ? ContractTexts.Msa(vendor.Name, vendor.Address, clock.GetUtcNow())
            : ContractTexts.Sow(vendor.Name, vendor.Address, service, await LinesAsync(term!, false, ct), clock.GetUtcNow());
        var document = await documents.SaveTextAsync(new NewDocument(ContractType, id, me.SubjectId, seen.Kind, seen.Kind + "-signed.txt", System.Text.Encoding.UTF8.GetBytes(SignedText(text, signature, me, seen.TemplateVersion)), me.UserId), ct);
        string? problem = "nothing-to-sign";
        IReadOnlyCollection<Guid> joined = [];
        ApplicationRecord? agreed = null;
        var kept = false;
        try
        {
            await session.RunAsync(
                async token =>
                {
                    await session.JoinAsync(db, token);
                    var row = seen.ApplicationId is { } application ? await LockAsync(application, token) : null;
                    var c = await db.Contracts.FromSql($"SELECT * FROM [onboarding].[Contract] WITH (UPDLOCK, ROWLOCK) WHERE [Id] = {id}").SingleAsync(token);
                    if (c.State != ContractState.Sent || (row is not null && row.State != AppState.Contracting))
                    {
                        return;
                    }

                    var current = await db.Terms.SingleOrDefaultAsync(t => t.ContractId == id && !t.IsReplaced, token);
                    if (current?.Id != s.TermId)
                    {
                        problem = "changed-elsewhere";
                        return;
                    }

                    c.State = ContractState.Signed;
                    c.SignedAt = Now;
                    c.ValidFrom = DateOnly.FromDateTime(Now);
                    c.DocumentId = document;
                    c.SignatureDocumentId = signature.Picture;
                    c.SignerIpEnc = ip is null ? null : await pii.ProtectAsync(ip, new PiiLocation(ContractType, "SignerIpEnc", id, me.SubjectId, DataGroup.Contracts), token);
                    if (current is not null)
                    {
                        current.EffectiveFrom = c.ValidFrom;
                    }

                    await db.SaveChangesAsync(token);
                    await audit.WriteAsync(new AuditEvent("contract.sign", ContractType, id) { ActorUserId = me.UserId, FieldGroups = nameof(DataGroup.Contracts), Purpose = c.Kind }, token);
                    if (row is not null)
                    {
                        await MoveAsync(row, "agree", me.UserId, token);
                        agreed = row;
                        joined = await AdvanceAsync(row.VendorId, me.UserId, token);
                    }

                    kept = true;
                    problem = null;
                },
                ct);
        }
        finally
        {
            if (!kept)
            {
                await DropAsync(me, document, signature);
            }
        }

        if (agreed is not null && problem is null)
        {
            foreach (var email in await contacts.EmailsOfRoleAsync("HrTeam", ct))
            {
                await emails.SendAsync(new EmailMessage(email, "A statement of work was signed", $"The vendor signed the statement of work for {ServiceName(agreed.ServiceCode)}: {contacts.WebAddress}/applications/{agreed.RecordKey}\n\nVendor Management Team"), ct);
            }

            await AnnounceAsync(joined, ct);
        }

        return problem;
    }

    /// <summary>The vendor does not agree to the SOW. It goes back to the BU Head.</summary>
    public async Task<string?> ReturnContractAsync(ICurrentUser me, Guid id, ContractReturn back, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        ArgumentNullException.ThrowIfNull(back);
        var reason = back.Reason?.Trim() ?? string.Empty;
        if (reason.Length is < 3 or > 1000)
        {
            return "reason";
        }

        string? problem = "nothing-to-sign";
        ApplicationRecord? done = null;
        await session.RunAsync(
            async token =>
            {
                await session.JoinAsync(db, token);
                db.ChangeTracker.Clear();
                var application = await db.Contracts.Where(c => c.Id == id && c.SubjectId == me.SubjectId && c.Kind == DocumentKind.Sow).Select(c => c.ApplicationId).SingleOrDefaultAsync(token);
                if (application is not { } a || await LockAsync(a, token) is not { } row)
                {
                    return;
                }

                var sow = await db.Contracts.SingleAsync(c => c.Id == id, token);
                if (sow.State != ContractState.Sent || row.State != AppState.Contracting)
                {
                    return;
                }

                if (await db.Terms.Where(t => t.ContractId == id && !t.IsReplaced).Select(t => (Guid?)t.Id).SingleOrDefaultAsync(token) != back.TermId)
                {
                    problem = "changed-elsewhere";
                    return;
                }

                sow.State = ContractState.Returned;
                await ContractMovedAsync(row, me.UserId, "contract-declined", "BuHead", reason, token);
                await audit.WriteAsync(new AuditEvent("contract.return", ContractType, id) { ActorUserId = me.UserId, FieldGroups = nameof(DataGroup.Contracts), Purpose = DocumentKind.Sow }, token);
                problem = null;
                done = row;
            },
            ct);
        if (done is not null)
        {
            await TellContractAsync(done, "decline", ct);
        }

        return problem;
    }

    public async Task<(string FileName, byte[] Content)?> MyContractFileAsync(ICurrentUser me, Guid id, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        var c = await db.Contracts.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id && x.SubjectId == me.SubjectId && x.State == ContractState.Signed, ct);
        return c is null ? null : await OpenContractAsync(me, c, "own-download", ct);
    }

    /// <summary>Signed MSAs and SOWs for Finance and HR (O-06).</summary>
    public async Task<object> SignedContractsAsync(ICurrentUser me, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        var kinds = new List<string>();
        foreach (var kind in new[] { DocumentKind.Msa, DocumentKind.Sow })
        {
            if (await SeesContractAsync(me, kind, ct))
            {
                kinds.Add(kind);
            }
        }

        var rows = await db.Contracts.AsNoTracking().Where(c => kinds.Contains(c.Kind) && c.State == ContractState.Signed).OrderByDescending(c => c.SignedAt).ToListAsync(ct);
        var lines = await details.LinesAsync(me.UserId, [.. rows.Select(r => r.VendorId).Distinct()], ct);
        var ids = rows.Where(r => r.ApplicationId != null).Select(r => r.ApplicationId!.Value).ToList();
        var services = await db.Applications.AsNoTracking().Where(a => ids.Contains(a.Id)).ToDictionaryAsync(a => a.Id, ct);
        await AuditReadAsync(me, "contract.list", null, ct);
        return rows.Select(r => new
        {
            r.Id,
            r.VendorId,
            lines.GetValueOrDefault(r.VendorId)?.Name,
            r.Kind,
            Key = r.ApplicationId is { } a ? services[a].RecordKey : null,
            Service = r.ApplicationId is { } b ? ServiceName(services[b].ServiceCode) : null,
            r.SignedAt,
        });
    }

    public async Task<(string FileName, byte[] Content)?> SignedContractFileAsync(ICurrentUser me, Guid id, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        var c = await db.Contracts.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id && x.State == ContractState.Signed, ct);
        return c is null || c.Kind == Nda || !await SeesContractAsync(me, c.Kind, ct) ? null : await OpenContractAsync(me, c, "review", ct);
    }

    /// <summary>The BU Head enters the capacity, always on the direct route (ONB-04).</summary>
    public async Task<string?> SetCapacityAsync(ICurrentUser me, string key, CapacityBody b, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        ArgumentNullException.ThrowIfNull(b);
        if (await VisibleAsync(me, key, ct) is not { } seen)
        {
            return "not-found";
        }

        string? problem = "not-allowed";
        IReadOnlyCollection<Guid> joined = [];
        await session.RunAsync(
            async token =>
            {
                await session.JoinAsync(db, token);
                var row = (await LockAsync(seen.Id, token))!;
                if (!await MaySetCapacityAsync(me, row, token))
                {
                    return;
                }

                problem = await setup.SetCapacityAsync(me.UserId, row.VendorId, row.ServiceCode, b.Unit, b.PerDay, token);
                if (problem is null)
                {
                    joined = await AdvanceAsync(row.VendorId, me.UserId, token);
                }
            },
            ct);
        await AnnounceAsync(joined, ct);
        return problem;
    }

    public async Task<IReadOnlyCollection<Guid>> AdvanceAsync(Guid vendorId, Guid by, CancellationToken ct)
    {
        await session.JoinAsync(db, ct);
        db.ChangeTracker.Clear();
        var rows = await db.Applications.FromSql($"SELECT * FROM [onboarding].[Application] WITH (UPDLOCK, ROWLOCK) WHERE [VendorId] = {vendorId} AND [State] = 'Onboarding'").ToListAsync(ct);
        if (rows.Count == 0)
        {
            return [];
        }

        var state = await setup.StateAsync(vendorId, ct);
        var joined = new List<Guid>();
        foreach (var row in rows.Where(r => (!r.NeedsBank || state.HasBank) && state.Capacity.Contains(r.ServiceCode)))
        {
            await MoveAsync(row, "join", by, ct);
            joined.Add(row.Id);
        }

        return joined;
    }

    public async Task AnnounceAsync(IReadOnlyCollection<Guid> joined, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(joined);
        foreach (var row in await db.Applications.AsNoTracking().Where(a => joined.Contains(a.Id)).ToListAsync(ct))
        {
            var service = ServiceName(row.ServiceCode);
            await MailUnitAsync(row, "A vendor joined the active roster", $"A vendor for {service} is now part of the active roster and ready for work", ct);
            if (await details.ContactAsync(row.VendorId, ct) is { } vendor && await contacts.EmailOfAsync(vendor.UserId, ct) is { } to)
            {
                await emails.SendAsync(new EmailMessage(to, "You are on the active roster", $"Dear {vendor.Name},\n\nThe onboarding for {service} is complete. You are now part of the active roster. Please keep your capacity and your absences up to date: {contacts.WebAddress}/capacity\n\nBest regards,\nVendor Management Team"), ct);
            }

            if (row.NeedsContract || row.NeedsBank)
            {
                foreach (var email in await contacts.EmailsOfRoleAsync("FinancialTeam", ct))
                {
                    await emails.SendAsync(new EmailMessage(email, "Contract and bank details of a vendor", $"A vendor for {service} completed the onboarding. Please sign in to see the signed contract and to check the bank details: {contacts.WebAddress}/finance\n\nVendor Management Team"), ct);
                }
            }
        }
    }

    public async Task<IReadOnlyCollection<string>> AcceptedServicesAsync(Guid vendorId, CancellationToken ct) =>
        await db.Applications.AsNoTracking().Where(a => a.VendorId == vendorId && (a.State == AppState.Contracting || a.State == AppState.Onboarding || a.State == AppState.Active)).Select(a => a.ServiceCode).ToListAsync(ct);

    public Task<bool> AsksBankAsync(Guid vendorId, CancellationToken ct) =>
        db.Applications.AnyAsync(a => a.VendorId == vendorId && a.NeedsBank && (a.State == AppState.Contracting || a.State == AppState.Onboarding || a.State == AppState.Active), ct);

    private static string StepLabel(string code) => code switch
    {
        AllowReopenReason => "Reopening allowed",
        "terms-proposed" => "Rate entered",
        "contract-sent" => "Contract sent to the vendor",
        "contract-returned" => "Sent back by HR",
        "contract-declined" => "Sent back by the vendor",
        _ => code,
    };

    private static PiiLocation TermPlace(CommercialTerm t, string column) => new(TermType, column, t.Id, t.SubjectId, DataGroup.Contracts);

    private string? TermsProblem(string service, NewTerms? t) => t switch
    {
        null => "terms",
        { Rate: null or <= 0 or > 1_000_000 } => "rate",
        { Rate: { } rate } when decimal.Round(rate, 4) != rate => "rate",
        { BudgetHours: <= 0 or > 10_000 } => "hours",
        _ when Missing("billingUnits:" + service, t.Unit) || Missing("currencies", t.Currency) || Missing("paymentTerms", t.PaymentTerm) => "terms",
        _ => null,
    };

    private bool Missing(string list, string? code) => lists.Get(list).All(i => i.Code != code);

    private string NameIn(string list, string code) => lists.Name(list, code);

    private async Task<CommercialTerm> TermAsync(ICurrentUser me, Contract sow, NewTerms t, CancellationToken ct)
    {
        var id = SequentialId.Create(clock.GetUtcNow());
        Task<EncryptedValue> Protect(string value, string column) => pii.ProtectAsync(value, new PiiLocation(TermType, column, id, sow.SubjectId, DataGroup.Contracts), ct);
        return new CommercialTerm
        {
            Id = id,
            ContractId = sow.Id,
            SubjectId = sow.SubjectId,
            UnitCode = t.Unit!,
            RateEnc = await Protect(t.Rate!.Value.ToString("0.####", CultureInfo.InvariantCulture), "RateEnc"),
            CurrencyCode = t.Currency!,
            BudgetHoursEnc = t.BudgetHours is { } hours ? await Protect(hours.ToString("0.##", CultureInfo.InvariantCulture), "BudgetHoursEnc") : null,
            PaymentTermEnc = await Protect(t.PaymentTerm!, "PaymentTermEnc"),
            ProposedByUserId = me.UserId,
            ProposedAt = Now,
        };
    }

    private async Task<List<TermLine>> LinesAsync(CommercialTerm t, bool staff, CancellationToken ct)
    {
        var lines = new List<TermLine>
        {
            new("Rate", await pii.UnprotectAsync(t.RateEnc, TermPlace(t, "RateEnc"), ct) + " " + t.CurrencyCode),
            new("Counted in", NameIn("workUnits", t.UnitCode)),
            new("Payment", NameIn("paymentTerms", await pii.UnprotectAsync(t.PaymentTermEnc, TermPlace(t, "PaymentTermEnc"), ct))),
        };
        if (staff && t.BudgetHoursEnc is not null)
        {
            lines.Add(new TermLine("Budget hours", await pii.UnprotectAsync(t.BudgetHoursEnc, TermPlace(t, "BudgetHoursEnc"), ct)));
        }

        return lines;
    }

    /// <summary>What staff may see and do about the contract, or null when there is none.</summary>
    private async Task<object?> ContractAsync(ICurrentUser me, ApplicationRecord row, CancellationToken ct)
    {
        var sow = await db.Contracts.AsNoTracking().SingleOrDefaultAsync(c => c.ApplicationId == row.Id && c.Kind == DocumentKind.Sow, ct);
        if (sow is null && row.State != AppState.Contracting)
        {
            return null;
        }

        var msa = await db.Contracts.AsNoTracking().Where(c => c.VendorId == row.VendorId && c.Kind == DocumentKind.Msa).OrderByDescending(c => c.SentAt).FirstOrDefaultAsync(ct);
        var term = sow is null ? null : await db.Terms.AsNoTracking().SingleOrDefaultAsync(t => t.ContractId == sow.Id && !t.IsReplaced, ct);
        var sees = await permissions.FieldAsync(me.UserId, "VM-026", ct) is 'F' or 'E' or 'V';
        var actions = await ContractActionsAsync(me, row, sow, ct);
        var files = new List<DetailFile>();
        if (msa?.State == ContractState.Signed && await SeesContractAsync(me, DocumentKind.Msa, ct))
        {
            files.Add(new DetailFile(DocumentKind.Msa, "Signed MSA"));
        }

        if (sow?.State == ContractState.Signed && await SeesContractAsync(me, DocumentKind.Sow, ct))
        {
            files.Add(new DetailFile(DocumentKind.Sow, "Signed SOW"));
        }

        return new
        {
            State = sow?.State ?? "None",
            Msa = msa?.State ?? "None",
            TermId = term?.Id,
            Terms = sees && term is not null ? await LinesAsync(term, true, ct) : null,
            Hidden = !sees,
            sow?.SignedAt,
            Files = files,
            Actions = actions,
            Units = actions.Contains("propose") ? lists.Get("billingUnits:" + row.ServiceCode) : null,
            Currencies = actions.Contains("propose") ? lists.Get("currencies") : null,
            PaymentTerms = actions.Contains("propose") ? lists.Get("paymentTerms") : null,
        };
    }

    /// <summary>Bank details and capacity as staff see them: given or not, and the capacity.</summary>
    private async Task<object?> LastStepAsync(ICurrentUser me, ApplicationRecord row, CancellationToken ct)
    {
        if (row.State is not (AppState.Contracting or AppState.Onboarding or AppState.Active))
        {
            return null;
        }

        var state = await setup.StateAsync(row.VendorId, ct);
        var capacity = (await setup.RosterAsync([row.VendorId], ct)).GetValueOrDefault(row.VendorId)?.Capacity.FirstOrDefault(c => c.Service == row.ServiceCode);
        return new
        {
            row.NeedsContract,
            row.NeedsBank,
            state.HasBank,
            Capacity = capacity is null ? null : new { capacity.Unit, UnitName = NameIn("workUnits", capacity.Unit), capacity.PerDay },
            Units = lists.Get("capacityUnits:" + row.ServiceCode),
            MaySetCapacity = await MaySetCapacityAsync(me, row, ct),
        };
    }

    private async Task<bool> HeadsAsync(ICurrentUser me, ApplicationRecord row, CancellationToken ct) =>
        row.BusinessUnitId is { } unit && await MayAsync(me, "applications.bu", ct) && (await units.OfAsync(me.UserId, "BuHead", ct)).Contains(unit);

    private async Task<bool> MaySetCapacityAsync(ICurrentUser me, ApplicationRecord row, CancellationToken ct) =>
        row.State is AppState.Onboarding or AppState.Active && await HeadsAsync(me, row, ct);

    private async Task<List<string>> ContractActionsAsync(ICurrentUser me, ApplicationRecord row, Contract? sow, CancellationToken ct)
    {
        var actions = new List<string>();
        if (row.State != AppState.Contracting)
        {
            return actions;
        }

        if (sow?.State is null or ContractState.Proposed or ContractState.Returned && await HeadsAsync(me, row, ct))
        {
            actions.Add("propose");
        }

        if (sow?.State is ContractState.Proposed or ContractState.Sent && await MayAsync(me, "applications.hr", ct))
        {
            if (sow.State == ContractState.Proposed)
            {
                actions.Add("send");
            }

            actions.Add("return");
        }

        return actions;
    }

    /// <summary>One MSA covers all services of a vendor.</summary>
    private async Task OfferMsaAsync(ICurrentUser me, ApplicationRecord row, CancellationToken ct)
    {
        var msa = await db.Contracts.SingleOrDefaultAsync(c => c.VendorId == row.VendorId && c.Kind == DocumentKind.Msa && c.TemplateVersion == ContractTexts.Version, ct);
        if (msa is null)
        {
            msa = new Contract { Id = SequentialId.Create(clock.GetUtcNow()), VendorId = row.VendorId, SubjectId = row.SubjectId, Kind = DocumentKind.Msa, TemplateVersion = ContractTexts.Version, State = ContractState.Sent };
            db.Contracts.Add(msa);
        }

        if (msa.State != ContractState.Signed)
        {
            msa.State = ContractState.Sent;
            msa.SentByUserId = me.UserId;
            msa.SentAt = Now;
        }
    }

    /// <summary>A step inside "Contract and rates": written down, and the next person gets two working days.</summary>
    private async Task ContractMovedAsync(ApplicationRecord row, Guid by, string code, string next, string? reason, CancellationToken ct)
    {
        var change = new StateChange { Id = SequentialId.Create(clock.GetUtcNow()), ApplicationId = row.Id, SubjectId = row.SubjectId, FromState = row.State, ToState = row.State, ByUserId = by, ChangedAt = await StepTimeAsync(row.Id, ct), ReasonCode = code };
        if (reason is not null)
        {
            change.ReasonEnc = await pii.ProtectAsync(reason, ReasonPlace(change), ct);
        }

        db.StateChanges.Add(change);
        row.WaitsFor = next;
        row.DueAt = calendar.AddWorkingDays(Now, 2);
        await db.SaveChangesAsync(ct);
        await reminders.CancelAsync(RecordType, row.Id, ct);
        await reminders.PlanAsync(ReminderContract, RecordType, row.Id, row.DueAt.Value, ct);
    }

    /// <summary>A withdrawn application leaves nothing to sign.</summary>
    private async Task CancelContractsAsync(ApplicationRecord row, CancellationToken ct)
    {
        await db.Contracts.Where(c => c.ApplicationId == row.Id && c.State != ContractState.Signed).ExecuteUpdateAsync(u => u.SetProperty(c => c.State, ContractState.Cancelled), ct);
        if (!await db.Contracts.AnyAsync(c => c.VendorId == row.VendorId && c.Kind == DocumentKind.Sow && c.State == ContractState.Sent, ct))
        {
            await db.Contracts.Where(c => c.VendorId == row.VendorId && c.Kind == DocumentKind.Msa && c.State == ContractState.Sent).ExecuteUpdateAsync(u => u.SetProperty(c => c.State, ContractState.Cancelled), ct);
        }
    }

    private async Task<bool> SeesContractAsync(ICurrentUser me, string kind, CancellationToken ct) =>
        await permissions.FieldAsync(me.UserId, kind == DocumentKind.Msa ? "DOC-MSA" : "DOC-SOW", ct) is 'F' or 'E' or 'V';

    private async Task<(string FileName, byte[] Content)?> ContractFileAsync(ICurrentUser me, ApplicationRecord row, string kind, CancellationToken ct)
    {
        if (!await SeesContractAsync(me, kind, ct))
        {
            return null;
        }

        var c = await db.Contracts.AsNoTracking().Where(x => x.VendorId == row.VendorId && x.Kind == kind && x.State == ContractState.Signed && (kind == DocumentKind.Msa || x.ApplicationId == row.Id)).OrderByDescending(x => x.SignedAt).FirstOrDefaultAsync(ct);
        return c is null ? null : await OpenContractAsync(me, c, "review", ct);
    }

    private async Task<(string FileName, byte[] Content)?> OpenContractAsync(ICurrentUser me, Contract c, string purpose, CancellationToken ct) =>
        c.DocumentId is { } d && await documents.FindAsync(d, c.SubjectId, ct) is { } info && await documents.OpenAsync(d, c.SubjectId, me.UserId, purpose, ct) is { } content ? (info.FileName, content) : null;

    private async Task MailUnitAsync(ApplicationRecord row, string subject, string text, CancellationToken ct)
    {
        foreach (var email in row.BusinessUnitId is { } unit ? await units.EmailsAsync(unit, "BuHead", ct) : [])
        {
            await emails.SendAsync(new EmailMessage(email, subject, $"{text}: {contacts.WebAddress}/applications/{row.RecordKey}\n\nVendor Management Team"), ct);
        }
    }

    private async Task TellContractAsync(ApplicationRecord row, string action, CancellationToken ct)
    {
        var service = ServiceName(row.ServiceCode);
        var link = $"{contacts.WebAddress}/applications/{row.RecordKey}";
        if (action == "propose")
        {
            foreach (var email in await contacts.EmailsOfRoleAsync("HrTeam", ct))
            {
                await emails.SendAsync(new EmailMessage(email, "A rate waits for your check", $"The BU entered the rate for a vendor for {service}. Please check it and send the contract: {link}\n\nVendor Management Team"), ct);
            }
        }
        else if (action == "send")
        {
            if (await details.ContactAsync(row.VendorId, ct) is { } vendor && await contacts.EmailOfAsync(vendor.UserId, ct) is { } to)
            {
                await emails.SendAsync(new EmailMessage(to, "Onboarding process", $"Dear {vendor.Name},\n\nAs part of the onboarding process for {service}, we request you to review and sign the contract and to give your bank and capacity details. Please sign in here: {contacts.WebAddress}/contracts\n\nBest regards,\nVendor Management Team"), ct);
            }

            await MailUnitAsync(row, "Onboarding process", $"The contract for a vendor for {service} was sent for signature", ct);
        }
        else
        {
            await MailUnitAsync(row, "A contract was sent back", $"The contract for a vendor for {service} was sent back. Please read the reason and enter the rate again", ct);
            if (action == "decline")
            {
                foreach (var email in await contacts.EmailsOfRoleAsync("HrTeam", ct))
                {
                    await emails.SendAsync(new EmailMessage(email, "A contract was sent back", $"The vendor sent the contract for {service} back: {link}\n\nVendor Management Team"), ct);
                }
            }
        }
    }
}
