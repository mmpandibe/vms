using System.Net.Mail;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Vms.Contracts;
using Vms.Security;
using Vms.Security.Data;
using Vms.Security.Keys;
using Vms.Shared;
using Vms.Vendors.Data;

namespace Vms.Vendors.Application;

public sealed record NewInvitation(string? Route, string? Kind, string? Name, string? Email, string? Service, Guid? UnitId, bool CustomerChecked, bool ShortForm, bool NeedsContract, bool NeedsBank);

/// <summary>Invitations by HR or a BU Head. The link works once and for seven days.</summary>
public sealed class Invitations(VendorsDbContext db, DbSession session, IPiiProtector pii, IFingerprints fingerprints, ISubjects subjects, IPermissions permissions, IUnits units, IPeople people, IContacts contacts, IEmails emails, IAuditLog audit, ICodeLists lists, IOnboarding onboarding, TimeProvider clock)
{
    private const string RecordType = "vendors.Invitation";
    private static readonly TimeSpan Life = TimeSpan.FromDays(7);
    private static readonly TimeSpan Keep = TimeSpan.FromDays(183);

    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public async Task<object> ListAsync(ICurrentUser me, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        var all = await units.ListAsync(ct);
        var mine = await MineAsync(me, ct);
        var rows = await db.Invitations.AsNoTracking().Where(i => mine == null || mine.Contains(i.BusinessUnitId)).OrderByDescending(i => i.SentAt).Take(500).ToListAsync(ct);
        var access = await permissions.FieldAsync(me.UserId, "VM-030", ct);
        var names = await people.NamesAsync(me.UserId, [.. rows.Select(r => r.InviterUserId).Distinct()], ct);
        var result = new List<object>();
        foreach (var r in rows)
        {
            var sees = access is 'F' or 'E' or 'V' && r.State != "Removed";
            result.Add(new
            {
                r.Id,
                Name = sees ? await OpenAsync(r.NameEnc, "NameEnc", r, ct) : null,
                Email = sees ? await OpenAsync(r.EmailEnc, "EmailEnc", r, ct) : null,
                r.Route,
                r.IsShortForm,
                Service = Service(r.ServiceCode),
                Unit = all.FirstOrDefault(u => u.Id == r.BusinessUnitId)?.Name,
                State = r.State == "Sent" && r.ExpiresAt <= Now ? "Expired" : r.State,
                r.SentAt,
                By = names.GetValueOrDefault(r.InviterUserId),
            });
        }

        return new { Invitations = result, Units = all.Where(u => mine == null || mine.Contains(u.Id)), Services = lists.Get("services").Where(s => s.Code != "OTHER") };
    }

    public async Task<IReadOnlyDictionary<string, string[]>?> CreateAsync(ICurrentUser me, NewInvitation n, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        ArgumentNullException.ThrowIfNull(n);
        var errors = new Dictionary<string, string[]>();
        var name = n.Name?.Trim() ?? string.Empty;
        var email = n.Email?.Trim() ?? string.Empty;
        var mine = await MineAsync(me, ct);
        Check("route", n.Route is "invited" or "direct", "choose");
        Check("kind", n.Kind is "individual" or "company", "choose");
        Check("name", name.Length is > 0 and <= 120 && !name.Any(char.IsControl), "required");
        Check("email", email.Length <= 254 && MailAddress.TryCreate(email, out var m) && m.Address == email && m.Host.Contains('.', StringComparison.Ordinal), "format");
        Check("service", lists.Get("services").Any(s => s.Code == n.Service && s.Code != "OTHER"), "choose");
        Check("unit", n.UnitId is { } unit && (await units.ListAsync(ct)).Any(u => u.Id == unit) && (mine is null || mine.Contains(unit)), "choose");
        Check("customerChecked", n.Route != "direct" || n.CustomerChecked, "customer-check");
        Check("shortForm", n.Route == "direct" || !(n.ShortForm || n.NeedsContract || n.NeedsBank), "choose");
        if (errors.Count > 0)
        {
            return errors;
        }

        var fp = await fingerprints.ComputeAsync(FingerprintField.Email, email, ct);
        if (await db.Invitations.AnyAsync(i => i.EmailFp == fp && i.ServiceCode == n.Service && (i.State == "Accepted" || (i.State == "Sent" && i.ExpiresAt > Now)), ct))
        {
            errors["email"] = ["invited-already"];
            return errors;
        }

        var id = SequentialId.Create(clock.GetUtcNow());
        var token = NewToken();
        await session.RunAsync(
            async t =>
            {
                var subject = await subjects.CreateAsync(SubjectType.Invitee, t);
                await session.JoinAsync(db, t);
                db.Invitations.Add(new Invitation
                {
                    Id = id,
                    SubjectId = subject,
                    Route = n.Route!,
                    VendorKind = n.Kind!,
                    NameEnc = await pii.ProtectAsync(name, Place("NameEnc", id, subject), t),
                    EmailEnc = await pii.ProtectAsync(email, Place("EmailEnc", id, subject), t),
                    EmailFp = fp,
                    InviterUserId = me.UserId,
                    TokenHash = await HashAsync(id, token, t),
                    ServiceCode = n.Service!,
                    BusinessUnitId = n.UnitId!.Value,
                    IsShortForm = n.ShortForm,
                    NeedsContract = n.NeedsContract,
                    NeedsBank = n.NeedsBank,
                    State = "Sent",
                    SentAt = Now,
                    ExpiresAt = Now + Life,
                });
                await db.SaveChangesAsync(t);
                await audit.WriteAsync(new AuditEvent("invitation.send", RecordType, id) { ActorUserId = me.UserId, Purpose = n.Route }, t);
            },
            ct);
        await SendInviteAsync(id, token, name, email, n.Service!, ct);
        return null;

        void Check(string field, bool ok, string problem)
        {
            if (!ok)
            {
                errors[field] = [problem];
            }
        }
    }

    public async Task<bool> CancelAsync(ICurrentUser me, Guid id, CancellationToken ct) => await ChangeAsync(me, id, "invitation.cancel", r => r.State = "Cancelled", ct) is not null;

    /// <summary>A new link; the old one stops working.</summary>
    public async Task<bool> ResendAsync(ICurrentUser me, Guid id, CancellationToken ct)
    {
        var token = NewToken();
        var hash = await HashAsync(id, token, ct);
        if (await ChangeAsync(
            me,
            id,
            "invitation.resend",
            r =>
            {
                r.TokenHash = hash;
                r.SentAt = Now;
                r.ExpiresAt = Now + Life;
            },
            ct) is not { } row)
        {
            return false;
        }

        await SendInviteAsync(id, token, await OpenAsync(row.NameEnc, "NameEnc", row, ct), await OpenAsync(row.EmailEnc, "EmailEnc", row, ct), row.ServiceCode, ct);
        return true;
    }

    /// <summary>What the person sees before answering: only what they need to decide.</summary>
    public async Task<object?> OpenLinkAsync(Guid id, string? key, CancellationToken ct) =>
        await FindByLinkAsync(id, key, ct) is { } row ? new { Service = Service(row.ServiceCode), row.Route } : null;

    public async Task<bool> AnswerAsync(Guid id, string? key, bool accept, CancellationToken ct)
    {
        if (await FindByLinkAsync(id, key, ct) is null)
        {
            return false;
        }

        Invitation? row = null;
        await session.RunAsync(
            async token =>
            {
                await session.JoinAsync(db, token);
                db.ChangeTracker.Clear();
                var locked = await LockAsync(id, token);
                if (locked is not { State: "Sent" } || locked.ExpiresAt <= Now)
                {
                    return;
                }

                locked.State = accept ? "Accepted" : "Declined";
                locked.RespondedAt = Now;
                await db.SaveChangesAsync(token);
                await audit.WriteAsync(new AuditEvent(accept ? "invitation.accept" : "invitation.decline", RecordType, id), token);
                row = locked;
                if (accept)
                {
                    await StartForKnownVendorAsync(locked, token);
                }
            },
            ct);
        if (row is null)
        {
            return false;
        }

        await SendAnswerAsync(row, accept, ct);
        return true;
    }

    /// <summary>Invitations that this account accepted and has not used yet.</summary>
    public async Task<IReadOnlyList<Invitation>> AcceptedAsync(Guid userId, CancellationToken ct)
    {
        if (await contacts.EmailOfAsync(userId, ct) is not { } email)
        {
            return [];
        }

        var fp = await fingerprints.ComputeAsync(FingerprintField.Email, email, ct);
        return await db.Invitations.AsNoTracking().Where(i => i.EmailFp == fp && i.State == "Accepted").ToListAsync(ct);
    }

    /// <summary>Marks them used, in the running transaction.</summary>
    public Task UseAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct) => db.Invitations.Where(i => ids.Contains(i.Id) && i.State == "Accepted").ExecuteUpdateAsync(u => u.SetProperty(i => i.State, "Used"), ct);

    /// <summary>Names and emails of unanswered, declined or cancelled invitations are removed after six months (R-07).</summary>
    public async Task<int> RemoveOldAsync(CancellationToken ct)
    {
        var limit = Now - Keep;
        var count = 0;
        await session.RunAsync(
            async token =>
            {
                await session.JoinAsync(db, token);
                count = await db.Invitations.Where(i => i.SentAt < limit && i.State != "Used" && i.State != "Accepted").ExecuteDeleteAsync(token);
                if (count > 0)
                {
                    await audit.WriteAsync(new AuditEvent("invitation.expire", RecordType, null) { ActorUserId = WellKnown.SystemUser }, token);
                }
            },
            ct);
        return count;
    }

    private static string NewToken() => Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32));

    private static PiiLocation Place(string column, Guid id, Guid subject) => new(RecordType, column, id, subject, DataGroup.Profile);

    private Task<byte[]> HashAsync(Guid id, string token, CancellationToken ct) => fingerprints.ComputeRawAsync(FingerprintField.OneTimeCode, Encoding.UTF8.GetBytes("invitation:" + id.ToString("N") + ":" + token), ct);

    private string Service(string code) => lists.Name("services", code);

    private Task<string> OpenAsync(EncryptedValue value, string column, Invitation r, CancellationToken ct) => pii.UnprotectAsync(value, Place(column, r.Id, r.SubjectId), ct);

    /// <summary>Null for HR, who work for all units.</summary>
    private async Task<IReadOnlyCollection<Guid>?> MineAsync(ICurrentUser me, CancellationToken ct) =>
        (await permissions.RolesAsync(me.UserId, ct)).Contains("HrTeam") ? null : await units.OfAsync(me.UserId, "BuHead", ct);

    private Task<Invitation?> LockAsync(Guid id, CancellationToken ct) => db.Invitations.FromSql($"SELECT * FROM [vendors].[Invitation] WITH (UPDLOCK, ROWLOCK) WHERE [Id] = {id}").SingleOrDefaultAsync(ct);

    private async Task<Invitation?> FindByLinkAsync(Guid id, string? key, CancellationToken ct)
    {
        var row = await db.Invitations.AsNoTracking().SingleOrDefaultAsync(i => i.Id == id, ct);
        var hash = await HashAsync(id, key ?? string.Empty, ct);
        return row is { State: "Sent" } && row.ExpiresAt > Now && CryptographicOperations.FixedTimeEquals(hash, row.TokenHash) ? row : null;
    }

    private async Task<Invitation?> ChangeAsync(ICurrentUser me, Guid id, string action, Action<Invitation> change, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        var mine = await MineAsync(me, ct);
        Invitation? done = null;
        await session.RunAsync(
            async token =>
            {
                await session.JoinAsync(db, token);
                db.ChangeTracker.Clear();
                var row = await LockAsync(id, token);
                if (row is not { State: "Sent" } || (mine is not null && !mine.Contains(row.BusinessUnitId)))
                {
                    return;
                }

                change(row);
                await db.SaveChangesAsync(token);
                await audit.WriteAsync(new AuditEvent(action, RecordType, id) { ActorUserId = me.UserId }, token);
                done = row;
            },
            ct);
        return done;
    }

    /// <summary>A vendor who is registered already needs no new form; the service is added.</summary>
    private async Task StartForKnownVendorAsync(Invitation i, CancellationToken ct)
    {
        if (await contacts.VendorOfEmailAsync(await OpenAsync(i.EmailEnc, "EmailEnc", i, ct), ct) is not { } account
            || await db.Vendors.AsNoTracking().SingleOrDefaultAsync(v => v.UserId == account.UserId, ct) is not { } vendor)
        {
            return;
        }

        if (!await db.Services.AnyAsync(s => s.VendorId == vendor.Id && s.ServiceCode == i.ServiceCode, ct))
        {
            db.Services.Add(new VendorService { Id = SequentialId.Create(clock.GetUtcNow()), VendorId = vendor.Id, ServiceCode = i.ServiceCode, State = "Applied" });
        }

        i.State = "Used";
        await db.SaveChangesAsync(ct);
        await onboarding.StartAsync(new NewApplications(vendor.Id, vendor.SubjectId, account.UserId, [new NewApplication(i.ServiceCode, i.Route, i.BusinessUnitId, i.IsShortForm, i.NeedsContract, i.NeedsBank)], false), ct);
    }

    private Task SendInviteAsync(Guid id, string token, string name, string email, string service, CancellationToken ct) => emails.SendAsync(
        new EmailMessage(email, "Invitation to join as a vendor for production services", $"Dear {name},\n\nWe are delighted to invite you to join the company as a vendor for our production services ({Service(service)}).\n\nPlease accept or decline the invitation within 7 days:\n{contacts.WebAddress}/invitation#id={id:D}&key={token}\n\nBest regards,\nVendor Management Team"),
        ct);

    private async Task SendAnswerAsync(Invitation i, bool accept, CancellationToken ct)
    {
        var name = await OpenAsync(i.NameEnc, "NameEnc", i, ct);
        var email = await OpenAsync(i.EmailEnc, "EmailEnc", i, ct);
        var next = !accept ? "We noticed that you have chosen to decline the invitation. Thank you for your response."
            : i.State == "Used" ? $"We noticed that you have chosen to accept the invitation. The service was added to your account: {contacts.WebAddress}/onboarding"
            : $"We noticed that you have chosen to accept the invitation. Thank you for confirming. Please create an account with this email address and complete the required details: {contacts.WebAddress}/sign-up";
        await emails.SendAsync(new EmailMessage(email, accept ? "Confirmation of invite acceptance" : "Confirmation of invite rejection", $"Dear {name},\n\n{next}\n\nBest regards,\nVendor Management Team"), ct);
        var staff = new HashSet<string>(await contacts.EmailsOfRoleAsync("HrTeam", ct));
        if (await contacts.EmailOfAsync(i.InviterUserId, ct) is { } inviter)
        {
            staff.Add(inviter);
        }

        foreach (var to in staff)
        {
            await emails.SendAsync(new EmailMessage(to, accept ? "Invitation accepted" : "Invitation declined", $"An invitation for {Service(i.ServiceCode)} was {(accept ? "accepted" : "declined")}. See {contacts.WebAddress}/invitations"), ct);
        }
    }
}
