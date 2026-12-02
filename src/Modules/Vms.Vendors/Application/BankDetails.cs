using System.Text;
using Microsoft.EntityFrameworkCore;
using Vms.Contracts;
using Vms.Security;
using Vms.Security.Data;
using Vms.Shared;
using Vms.Vendors.Data;
using Vms.Vendors.Domain;

namespace Vms.Vendors.Application;

public sealed record NewBank(string? Holder, string? BankName, string? Currency, string? Account, string? Ifsc, string? Iban, string? Swift, string? Routing, string? Aba, string? SortCode);

public sealed record BankDecision(bool Approve, string? Reason);

/// <summary>
/// Bank details with a checked change (ONB-06). New details wait until Finance has checked them, and until then the
/// old ones stay in use. Screens show the last four characters only. The whole values are only in the payee file.
/// </summary>
public sealed class BankDetails(VendorsDbContext db, DbSession session, IPiiProtector pii, IAuditLog audit, IVendorProfiles profiles, IVendorDetails details, IOnboarding onboarding, IPermissions permissions, IContacts contacts, IEmails emails, ICodeLists lists, TimeProvider clock)
{
    private const string Table = "vendors.BankAccount";
    private const string Waiting = "Waiting";
    private const string Active = "Active";
    private const string Rejected = "Rejected";
    private const string Replaced = "Replaced";

    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public async Task<object> MineAsync(ICurrentUser me, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        var vendor = await profiles.OfUserAsync(me.UserId, ct);
        var rows = vendor is null ? [] : await db.BankAccounts.AsNoTracking().Where(b => b.VendorId == vendor.VendorId).OrderByDescending(b => b.RequestedAt).ToListAsync(ct);
        var accounts = new List<object>();
        foreach (var b in rows)
        {
            accounts.Add(new
            {
                b.Id,
                b.State,
                b.CurrencyCode,
                b.RequestedAt,
                b.DecidedAt,
                Number = await MaskedAsync(b, ct),
                BankName = await OpenAsync(b, b.BankNameEnc, "BankNameEnc", ct),
                Reason = b.State == Rejected ? await OpenAsync(b, b.ReasonEnc, "ReasonEnc", ct) : null,
            });
        }

        return new
        {
            Asked = vendor is not null && await onboarding.AsksBankAsync(vendor.VendorId, ct),
            Fields = vendor is null ? [] : BankRules.Fields(vendor.Country),
            vendor?.Country,
            Currencies = lists.Get("currencies"),
            Accounts = accounts,
        };
    }

    /// <summary>Problems per field, or the code "bank-not-needed".</summary>
    public async Task<(string? Problem, IReadOnlyDictionary<string, string>? Errors)> SaveAsync(ICurrentUser me, NewBank b, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        ArgumentNullException.ThrowIfNull(b);
        if (await profiles.OfUserAsync(me.UserId, ct) is not { } vendor || !await onboarding.AsksBankAsync(vendor.VendorId, ct))
        {
            return ("bank-not-needed", null);
        }

        var fields = BankRules.Fields(vendor.Country);
        var values = new Dictionary<string, string>
        {
            ["account"] = BankRules.Clean(b.Account), ["ifsc"] = BankRules.Clean(b.Ifsc), ["iban"] = BankRules.Clean(b.Iban), ["swift"] = BankRules.Clean(b.Swift),
            ["routing"] = BankRules.Clean(b.Routing), ["aba"] = BankRules.Clean(b.Aba), ["sortCode"] = BankRules.Clean(b.SortCode),
        }.Where(v => fields.Contains(v.Key) && v.Value.Length > 0).ToDictionary(v => v.Key, v => v.Value);
        var errors = new Dictionary<string, string>(BankRules.Problems(vendor.Country, values));
        var holder = Tidy(b.Holder);
        var bank = Tidy(b.BankName);
        if (holder.Length is < 2 or > 120 || holder.Any(char.IsControl))
        {
            errors["holder"] = "holder";
        }

        if (bank.Length is < 2 or > 120 || bank.Any(char.IsControl))
        {
            errors["bankName"] = "bank-name";
        }

        if (lists.Get("currencies").All(c => c.Code != b.Currency))
        {
            errors["currency"] = "choose";
        }

        if (errors.Count > 0)
        {
            return (null, errors);
        }

        var id = SequentialId.Create(clock.GetUtcNow());
        async Task<EncryptedValue?> Protect(string column, string? value) => string.IsNullOrEmpty(value) ? null : await pii.ProtectAsync(value, new PiiLocation(Table, column, id, vendor.SubjectId, DataGroup.Finance), ct);
        var row = new BankAccount
        {
            Id = id,
            VendorId = vendor.VendorId,
            SubjectId = vendor.SubjectId,
            HolderNameEnc = (await Protect("HolderNameEnc", holder))!,
            BankNameEnc = await Protect("BankNameEnc", bank),
            AccountNoEnc = await Protect("AccountNoEnc", values.GetValueOrDefault("account")),
            IfscEnc = await Protect("IfscEnc", values.GetValueOrDefault("ifsc")),
            IbanEnc = await Protect("IbanEnc", values.GetValueOrDefault("iban")),
            SwiftBicEnc = await Protect("SwiftBicEnc", values.GetValueOrDefault("swift")),
            RoutingNoEnc = await Protect("RoutingNoEnc", values.GetValueOrDefault("routing")),
            AbaNoEnc = await Protect("AbaNoEnc", values.GetValueOrDefault("aba")),
            SortCodeEnc = await Protect("SortCodeEnc", values.GetValueOrDefault("sortCode")),
            CurrencyCode = b.Currency!,
            State = Waiting,
            RequestedByUserId = me.UserId,
            RequestedAt = Now,
        };
        IReadOnlyCollection<Guid> joined = [];
        var change = false;
        await session.RunAsync(
            async token =>
            {
                await session.JoinAsync(db, token);
                db.ChangeTracker.Clear();
                await LockAsync(vendor.VendorId, token);
                var earlier = await db.BankAccounts.Where(x => x.VendorId == vendor.VendorId).ToListAsync(token);
                change = earlier.Exists(x => x.DecidedAt is not null);
                foreach (var old in earlier.Where(x => x.State == Waiting))
                {
                    old.State = Replaced;
                }

                await db.SaveChangesAsync(token);
                db.BankAccounts.Add(row);
                await db.SaveChangesAsync(token);
                await audit.WriteAsync(new AuditEvent("bank.request", Table, id) { ActorUserId = me.UserId, FieldGroups = nameof(DataGroup.Finance) }, token);
                joined = await onboarding.AdvanceAsync(vendor.VendorId, me.UserId, token);
            },
            ct);
        await TellVendorAsync(vendor.VendorId, "Your bank details were entered", "New bank details were entered in your account. Finance checks them before they are used.", ct);
        if (change)
        {
            foreach (var email in await contacts.EmailsOfRoleAsync("FinancialTeam", ct))
            {
                await emails.SendAsync(new EmailMessage(email, "Bank details wait for a check", $"A vendor changed the bank details. Please check them: {contacts.WebAddress}/finance\n\nVendor Management Team"), ct);
            }
        }

        await onboarding.AnnounceAsync(joined, ct);
        return (null, null);
    }

    /// <summary>For Finance: what waits and what is in use.</summary>
    public async Task<object> ListAsync(ICurrentUser me, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        if (!await SeesAsync(me, ct))
        {
            return Array.Empty<object>();
        }

        var rows = await db.BankAccounts.AsNoTracking().Where(b => b.State == Waiting || b.State == Active).OrderBy(b => b.RequestedAt).ToListAsync(ct);
        var active = rows.Where(r => r.State == Active).ToDictionary(r => r.VendorId);
        var lines = await details.LinesAsync(me.UserId, [.. rows.Select(r => r.VendorId).Distinct()], ct);
        var result = new List<object>();
        foreach (var b in rows.OrderBy(r => r.State == Active))
        {
            var holder = await OpenAsync(b, b.HolderNameEnc, "HolderNameEnc", ct);
            var line = lines.GetValueOrDefault(b.VendorId);
            result.Add(new
            {
                b.Id,
                b.VendorId,
                line?.Name,
                line?.Country,
                b.State,
                b.CurrencyCode,
                b.RequestedAt,
                b.DecidedAt,
                Holder = holder,
                SameName = Plain(holder) == Plain(line?.Name),
                BankName = await OpenAsync(b, b.BankNameEnc, "BankNameEnc", ct),
                Number = await MaskedAsync(b, ct),
                Before = b.State == Waiting && active.TryGetValue(b.VendorId, out var old) ? await MaskedAsync(old, ct) : null,
            });
        }

        await session.RunAsync(t => audit.WriteAsync(new AuditEvent("bank.list", Table, null) { ActorUserId = me.UserId, FieldGroups = nameof(DataGroup.Finance) }, t), ct);
        return result;
    }

    /// <summary>The only place with the whole values (D-10, UI-17). Each file is logged.</summary>
    public async Task<(string FileName, byte[] Content)?> PayeeFileAsync(ICurrentUser me, Guid id, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        var b = await db.BankAccounts.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id && (x.State == Waiting || x.State == Active), ct);
        if (b is null || !await SeesAsync(me, ct) || await db.Vendors.AsNoTracking().SingleOrDefaultAsync(v => v.Id == b.VendorId, ct) is not { } vendor)
        {
            return null;
        }

        var rows = new List<(string Label, string? Value)> { ("Vendor key", vendor.RecordKey), ("State of the bank details", b.State == Active ? "Checked" : "Not checked yet") };
        if (await details.ReadAsync(me.UserId, b.VendorId, ct) is { } detail)
        {
            var wanted = new HashSet<string> { "Name", "Address", "PAN", "GSTIN" };
            rows.AddRange(detail.Sections.SelectMany(s => s.Items).Where(i => wanted.Contains(i.Label)).Select(i => (i.Label, (string?)i.Value)));
        }

        rows.AddRange(
        [
            ("Account holder", await OpenAsync(b, b.HolderNameEnc, "HolderNameEnc", ct)),
            ("Bank", await OpenAsync(b, b.BankNameEnc, "BankNameEnc", ct)),
            ("Account number", await OpenAsync(b, b.AccountNoEnc, "AccountNoEnc", ct)),
            ("IFSC", await OpenAsync(b, b.IfscEnc, "IfscEnc", ct)),
            ("IBAN", await OpenAsync(b, b.IbanEnc, "IbanEnc", ct)),
            ("SWIFT/BIC", await OpenAsync(b, b.SwiftBicEnc, "SwiftBicEnc", ct)),
            ("Routing number", await OpenAsync(b, b.RoutingNoEnc, "RoutingNoEnc", ct)),
            ("ABA number", await OpenAsync(b, b.AbaNoEnc, "AbaNoEnc", ct)),
            ("Sort code", await OpenAsync(b, b.SortCodeEnc, "SortCodeEnc", ct)),
            ("Currency", b.CurrencyCode),
        ]);
        var text = new StringBuilder("\uFEFFField,Value\r\n");
        foreach (var (label, value) in rows.Where(r => !string.IsNullOrEmpty(r.Value)))
        {
            text.Append(Cell(label)).Append(',').Append(Cell(value!)).Append("\r\n");
        }

        await session.RunAsync(t => audit.WriteAsync(new AuditEvent("bank.payee-file", Table, id) { ActorUserId = me.UserId, FieldGroups = nameof(DataGroup.Finance), Purpose = "payment" }, t), ct);
        return ($"payee-{vendor.RecordKey}.csv", Encoding.UTF8.GetBytes(text.ToString()));
    }

    /// <summary>Problems: not-found, reason, second-person.</summary>
    public async Task<string?> DecideAsync(ICurrentUser me, Guid id, BankDecision d, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        ArgumentNullException.ThrowIfNull(d);
        var reason = d.Reason?.Trim() ?? string.Empty;
        if (!d.Approve && reason.Length is < 3 or > 1000)
        {
            return "reason";
        }

        string? problem = "not-found";
        Guid vendorId = default;
        await session.RunAsync(
            async token =>
            {
                await session.JoinAsync(db, token);
                db.ChangeTracker.Clear();
                vendorId = await db.BankAccounts.Where(b => b.Id == id).Select(b => b.VendorId).SingleOrDefaultAsync(token);
                if (vendorId == default)
                {
                    return;
                }

                await LockAsync(vendorId, token);
                var row = await db.BankAccounts.SingleAsync(b => b.Id == id, token);
                if (row.State != Waiting)
                {
                    return;
                }

                if (row.RequestedByUserId == me.UserId)
                {
                    problem = "second-person";
                    return;
                }

                if (d.Approve)
                {
                    foreach (var old in await db.BankAccounts.Where(b => b.VendorId == vendorId && b.State == Active).ToListAsync(token))
                    {
                        old.State = Replaced;
                        old.EffectiveTo = Now;
                    }

                    // The old one ends first, because only one may be in use.
                    await db.SaveChangesAsync(token);
                    row.EffectiveFrom = Now;
                }
                else
                {
                    row.ReasonEnc = await pii.ProtectAsync(reason, Place(row, "ReasonEnc"), token);
                }

                row.State = d.Approve ? Active : Rejected;
                row.ApprovedByUserId = me.UserId;
                row.DecidedAt = Now;
                await db.SaveChangesAsync(token);
                await audit.WriteAsync(new AuditEvent(d.Approve ? "bank.approve" : "bank.reject", Table, id) { ActorUserId = me.UserId, FieldGroups = nameof(DataGroup.Finance) }, token);
                problem = null;
            },
            ct);
        if (problem is null)
        {
            await TellVendorAsync(vendorId, d.Approve ? "Your bank details were checked" : "Please correct your bank details", d.Approve ? "Finance checked your bank details. They are now used for payments." : "Finance could not confirm your bank details. Please sign in, read the reason and enter them again.", ct);
        }

        return problem;
    }

    private static string Tidy(string? value) => string.Join(' ', (value ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries));

    private static string Plain(string? value) => string.Concat((value ?? string.Empty).Where(char.IsLetterOrDigit)).ToUpperInvariant();

    private static PiiLocation Place(BankAccount b, string column) => new(Table, column, b.Id, b.SubjectId, DataGroup.Finance);

    /// <summary>A cell that starts like a formula is written as text. Numbers stay text too, so that no zero gets lost.</summary>
    private static string Cell(string value)
    {
        var text = value.Length > 0 && "=+-@\t\r".Contains(value[0], StringComparison.Ordinal) ? "'" + value : value.Length > 5 && value.All(char.IsAsciiDigit) ? "\t" + value : value;
        return "\"" + text.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";
    }

    private async Task<bool> SeesAsync(ICurrentUser me, CancellationToken ct) => await permissions.FieldAsync(me.UserId, "VM-023", ct) is 'F' or 'E' or 'V';

    private Task<Vendor> LockAsync(Guid vendorId, CancellationToken ct) => db.Vendors.FromSql($"SELECT * FROM [vendors].[Vendor] WITH (UPDLOCK, ROWLOCK) WHERE [Id] = {vendorId}").AsNoTracking().SingleAsync(ct);

    private async Task<string> MaskedAsync(BankAccount b, CancellationToken ct) =>
        Masks.LastFour(await OpenAsync(b, b.IbanEnc, "IbanEnc", ct) ?? await OpenAsync(b, b.AccountNoEnc, "AccountNoEnc", ct) ?? string.Empty);

    private async Task<string?> OpenAsync(BankAccount b, EncryptedValue? value, string column, CancellationToken ct) => value is null ? null : await pii.UnprotectAsync(value, Place(b, column), ct);

    private async Task TellVendorAsync(Guid vendorId, string subject, string text, CancellationToken ct)
    {
        if (await details.ContactAsync(vendorId, ct) is { } vendor && await contacts.EmailOfAsync(vendor.UserId, ct) is { } to)
        {
            await emails.SendAsync(new EmailMessage(to, subject, $"Dear {vendor.Name},\n\n{text} {contacts.WebAddress}/bank\n\nIf you did not do this, please change your password and contact us at once.\n\nBest regards,\nVendor Management Team"), ct);
        }
    }
}
