using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using QRCoder;
using Vms.Contracts;
using Vms.Identity.Data;
using Vms.Identity.Domain;
using Vms.Security;
using Vms.Security.Data;
using Vms.Shared;

namespace Vms.Identity.Application;

public static class MfaKind
{
    public const string App = "app";
    public const string Passkey = "passkey";
    public const string Pending = "app-pending";
}

public sealed class Mfa
{
    private readonly IdentityDbContext db;
    private readonly DbSession session;
    private readonly IPiiProtector pii;
    private readonly IAuditLog audit;
    private readonly IEmails emails;
    private readonly OneTimeCodes codes;
    private readonly TimeProvider clock;

    internal Mfa(IdentityDbContext db, DbSession session, IPiiProtector pii, IAuditLog audit, IEmails emails, OneTimeCodes codes, TimeProvider clock) =>
        (this.db, this.session, this.pii, this.audit, this.emails, this.codes, this.clock) = (db, session, pii, audit, emails, codes, clock);

    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public async Task<object> OverviewAsync(ActiveSession current, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(current);
        var methods = await db.MfaMethods.AsNoTracking().Where(m => m.UserId == current.UserId && m.Kind != MfaKind.Pending)
            .OrderBy(m => m.CreatedAt).Select(m => new { m.Id, m.Kind, m.CreatedAt, m.LastUsedAt }).ToListAsync(ct);
        var left = await db.RecoveryCodes.CountAsync(c => c.UserId == current.UserId && c.UsedAt == null, ct);
        return new { Methods = methods, RecoveryCodesLeft = left, Required = current.IsMfaRequired };
    }

    /// <summary>A new app secret, shown once. It counts only after a code from the app confirms it.</summary>
    public async Task<object> StartAppAsync(ActiveSession current, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(current);
        var secret = Totp.NewSecret();
        var id = SequentialId.Create(clock.GetUtcNow());
        var email = string.Empty;
        await session.RunAsync(
            async token =>
            {
                await session.JoinAsync(db, token);
                await db.MfaMethods.Where(m => m.UserId == current.UserId && m.Kind == MfaKind.Pending).ExecuteDeleteAsync(token);
                db.MfaMethods.Add(new MfaMethod
                {
                    Id = id,
                    UserId = current.UserId,
                    SubjectId = current.SubjectId,
                    Kind = MfaKind.Pending,
                    SecretEnc = await pii.ProtectAsync(Convert.ToBase64String(secret), Places.MfaSecret(id, current.SubjectId), token),
                    CreatedAt = Now,
                });
                await db.SaveChangesAsync(token);
                email = await EmailAsync(current.UserId, token);
            },
            ct);
        var key = Totp.Base32(secret);
        var uri = $"otpauth://totp/VMS:{Uri.EscapeDataString(email)}?secret={key}&issuer=VMS";
        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(uri, QRCodeGenerator.ECCLevel.M);
        using var png = new PngByteQRCode(data);
        return new { Key = string.Join(' ', key.Chunk(4).Select(c => new string(c))), Image = "data:image/png;base64," + Convert.ToBase64String(png.GetGraphic(5)) };
    }

    /// <summary>Returns new recovery codes, or null when the code is wrong.</summary>
    public async Task<IReadOnlyList<string>?> ConfirmAppAsync(ActiveSession current, string? code, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(current);
        IReadOnlyList<string>? result = null;
        await session.RunAsync(
            async token =>
            {
                await session.JoinAsync(db, token);
                var m = await db.MfaMethods.SingleOrDefaultAsync(x => x.UserId == current.UserId && x.Kind == MfaKind.Pending && x.CreatedAt > Now.AddMinutes(-20), token);
                if (m is null)
                {
                    return;
                }

                var secret = Convert.FromBase64String(await pii.UnprotectAsync(m.SecretEnc!, Places.MfaSecret(m.Id, m.SubjectId), token));
                if (Totp.Match(secret, code ?? string.Empty, clock.GetUtcNow(), null) is not { } step)
                {
                    return;
                }

                // One app at a time: a new one replaces the old one.
                await db.MfaMethods.Where(x => x.UserId == current.UserId && x.Kind == MfaKind.App).ExecuteDeleteAsync(token);
                m.Kind = MfaKind.App;
                m.LastStep = step;
                await db.SaveChangesAsync(token);
                await audit.WriteAsync(new AuditEvent("mfa.add", "identity.MfaMethod", m.Id) { ActorUserId = current.UserId, Purpose = MfaKind.App }, token);
                result = await NewCodesAsync(current.UserId, token);
            },
            ct);
        if (result is not null)
        {
            await NoticeAsync(current.UserId, "An authenticator app was added to your VMS account.", ct);
        }

        return result;
    }

    public async Task<IReadOnlyList<string>> RenewCodesAsync(ActiveSession current, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(current);
        IReadOnlyList<string> result = [];
        await session.RunAsync(
            async token =>
            {
                await session.JoinAsync(db, token);
                result = await NewCodesAsync(current.UserId, token);
                await audit.WriteAsync(new AuditEvent("mfa.recovery-codes", "identity.User", current.UserId) { ActorUserId = current.UserId }, token);
            },
            ct);
        return result;
    }

    /// <summary>Returns null when done, or a problem code.</summary>
    public async Task<string?> RemoveAsync(ActiveSession current, Guid id, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(current);
        string? problem = null;
        await session.RunAsync(
            async token =>
            {
                await session.JoinAsync(db, token);
                var all = await db.MfaMethods.Where(m => m.UserId == current.UserId && m.Kind != MfaKind.Pending).ToListAsync(token);
                var one = all.SingleOrDefault(m => m.Id == id);
                problem = one is null ? "not-found" : current.IsMfaRequired && all.Count == 1 ? "last-method" : null;
                if (problem is not null)
                {
                    return;
                }

                db.MfaMethods.Remove(one!);
                await db.SaveChangesAsync(token);
                if (all.Count == 1)
                {
                    await db.RecoveryCodes.Where(c => c.UserId == current.UserId).ExecuteDeleteAsync(token);
                }

                await audit.WriteAsync(new AuditEvent("mfa.remove", "identity.MfaMethod", id) { ActorUserId = current.UserId, Purpose = one!.Kind }, token);
            },
            ct);
        if (problem is null)
        {
            await NoticeAsync(current.UserId, "A second sign-in step was removed from your VMS account.", ct);
        }

        return problem;
    }

    /// <summary>Saves a new passkey. Gives recovery codes when there were none.</summary>
    public async Task<IReadOnlyList<string>> AddPasskeyAsync(ActiveSession current, UserPasskeyInfo passkey, UserPasskeyStore store, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(current);
        ArgumentNullException.ThrowIfNull(store);
        IReadOnlyList<string> result = [];
        await session.RunAsync(
            async token =>
            {
                await session.JoinAsync(db, token);
                var user = await db.Users.SingleAsync(u => u.Id == current.UserId, token);
                await store.AddOrUpdatePasskeyAsync(user, passkey, token);
                await audit.WriteAsync(new AuditEvent("mfa.add", "identity.User", current.UserId) { ActorUserId = current.UserId, Purpose = MfaKind.Passkey }, token);
                if (!await db.RecoveryCodes.AnyAsync(c => c.UserId == current.UserId && c.UsedAt == null, token))
                {
                    result = await NewCodesAsync(current.UserId, token);
                }
            },
            ct);
        await NoticeAsync(current.UserId, "A passkey was added to your VMS account.", ct);
        return result;
    }

    internal async Task<string> EmailAsync(Guid userId, CancellationToken ct)
    {
        var user = await db.Users.AsNoTracking().SingleAsync(u => u.Id == userId, ct);
        return await pii.UnprotectAsync(user.EmailEnc, Places.UserEmail(user), ct);
    }

    private async Task<IReadOnlyList<string>> NewCodesAsync(Guid userId, CancellationToken ct)
    {
        await db.RecoveryCodes.Where(c => c.UserId == userId).ExecuteDeleteAsync(ct);
        var list = Enumerable.Range(0, 10).Select(_ => OneTimeCodes.NewRecoveryCode()).ToList();
        foreach (var code in list)
        {
            db.RecoveryCodes.Add(new RecoveryCode { Id = SequentialId.Create(clock.GetUtcNow()), UserId = userId, CodeHash = await codes.HashAsync("recovery", userId, OneTimeCodes.Clean(code), ct) });
        }

        await db.SaveChangesAsync(ct);
        return list;
    }

    private async Task NoticeAsync(Guid userId, string text, CancellationToken ct) =>
        await emails.SendAsync(new EmailMessage(await EmailAsync(userId, ct), "Your VMS sign-in was changed", text + " If it was not you, reset your password and contact support."), ct);
}
