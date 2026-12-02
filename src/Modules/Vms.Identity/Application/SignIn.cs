using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Vms.Contracts;
using Vms.Identity.Data;
using Vms.Identity.Domain;
using Vms.Security;
using Vms.Security.Data;
using Vms.Security.Keys;
using Vms.Shared;

namespace Vms.Identity.Application;

/// <summary>The new session token and what the person must do next.</summary>
public sealed record SignInOutcome(string Token, string Stage)
{
    public override string ToString() => Stage;
}

public sealed class SignIn
{
    private readonly IdentityDbContext db;
    private readonly DbSession session;
    private readonly IPiiProtector pii;
    private readonly IFingerprints fingerprints;
    private readonly IAuditLog audit;
    private readonly Passwords passwords;
    private readonly OneTimeCodes codes;
    private readonly Sessions sessions;
    private readonly IConsents consents;
    private readonly TimeProvider clock;

    internal SignIn(IdentityDbContext db, DbSession session, IPiiProtector pii, IFingerprints fingerprints, IAuditLog audit, Passwords passwords, OneTimeCodes codes, Sessions sessions, IConsents consents, TimeProvider clock)
    {
        (this.db, this.session, this.pii, this.fingerprints, this.audit, this.passwords, this.codes, this.sessions, this.consents, this.clock) =
            (db, session, pii, fingerprints, audit, passwords, codes, sessions, consents, clock);
    }

    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    /// <summary>First step. Null for a wrong email, wrong password or locked account: the answer is the same.</summary>
    public async Task<SignInOutcome?> PasswordAsync(string? email, string? password, string? ip, CancellationToken ct)
    {
        var fp = await fingerprints.ComputeAsync(FingerprintField.Email, email ?? string.Empty, ct);
        var known = await db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.EmailFp == fp, ct);
        var right = passwords.Check(known?.PasswordHash, password ?? string.Empty, out var needsNewHash);
        SignInOutcome? result = null;
        await session.RunAsync(
            async token =>
            {
                await session.JoinAsync(db, token);
                if (known is null)
                {
                    await LogAsync(null, fp, "unknown", ip, token);
                    return;
                }

                var user = await LockRowAsync(known.Id, token);
                if (user.State != "Active" || user.LockedUntil > Now)
                {
                    await LogAsync(user, fp, "locked", ip, token);
                    return;
                }

                if (!right || user.PasswordHash != known.PasswordHash)
                {
                    await FailAsync(user, fp, "password", ip, token);
                    return;
                }

                if (needsNewHash)
                {
                    user.PasswordHash = passwords.Hash(password!);
                }

                var hasMethod = await db.MfaMethods.AnyAsync(m => m.UserId == user.Id && m.Kind != MfaKind.Pending, token);
                var stage = hasMethod ? SessionStage.Mfa : user.IsMfaRequired ? SessionStage.Setup : await ReadyAsync(user, token);
                result = new SignInOutcome(await sessions.StartAsync(user, stage, ip, token), stage);
                if (stage is SessionStage.Full or SessionStage.Policy)
                {
                    await DoneAsync(user, "password", token);
                }

                await LogAsync(user, fp, stage is SessionStage.Full or SessionStage.Policy ? "ok" : "second-step", ip, token);
            },
            ct);
        return result;
    }

    /// <summary>Second step. Ends the half-open session and starts a full one with a new token.</summary>
    public async Task<SignInOutcome?> SecondStepAsync(ActiveSession half, string kind, string? code, string? ip, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(half);
        SignInOutcome? result = null;
        await session.RunAsync(
            async token =>
            {
                await session.JoinAsync(db, token);
                var user = await LockRowAsync(half.UserId, token);
                if (user.State != "Active" || user.LockedUntil > Now)
                {
                    return;
                }

                if (!await CheckCodeAsync(user, kind, code, token))
                {
                    await FailAsync(user, user.EmailFp, kind, ip, token);
                    return;
                }

                result = await FullAsync(user, half.Id, kind, ip, token);
            },
            ct);
        return result;
    }

    /// <summary>A passkey proves the device and the person, so it counts as both steps.</summary>
    public Task<SignInOutcome?> PasskeyAsync(Guid userId, Guid? replaces, string? ip, CancellationToken ct) => ReplaceAsync(userId, replaces, "passkey", ip, ct);

    /// <summary>The person has just set up the second step that their role needs.</summary>
    public Task<SignInOutcome?> SetUpDoneAsync(ActiveSession setup, string? ip, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(setup);
        return ReplaceAsync(setup.UserId, setup.Id, "second-step-set-up", ip, ct);
    }

    /// <summary>Records that the current policies were accepted and opens the rest of the app.</summary>
    public async Task<SignInOutcome> AcceptPoliciesAsync(ActiveSession current, string? ip, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(current);
        SignInOutcome? result = null;
        await session.RunAsync(
            async token =>
            {
                await session.JoinAsync(db, token);
                await consents.RecordAsync(current.SubjectId, "policy", clock.GetUtcNow(), ip, token);
                var user = await LockRowAsync(current.UserId, token);
                await sessions.EndAsync(user.Id, current.Id, null, "replaced", token);
                result = new SignInOutcome(await sessions.StartAsync(user, SessionStage.Full, ip, token), SessionStage.Full);
                await audit.WriteAsync(new AuditEvent("consent.give", "privacy.Consent", null) { ActorUserId = user.Id, Purpose = "policy" }, token);
            },
            ct);
        return result!;
    }

    /// <summary>Proves again who is there, for sensitive actions.</summary>
    public async Task<bool> ProveAsync(ActiveSession current, string? kind, string? value, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(current);
        var ok = false;
        await session.RunAsync(
            async token =>
            {
                await session.JoinAsync(db, token);
                var user = await LockRowAsync(current.UserId, token);
                if (user.LockedUntil > Now)
                {
                    return;
                }

                // With a second factor set up, the password alone is not enough.
                var hasApp = await db.MfaMethods.AnyAsync(m => m.UserId == user.Id && m.Kind == MfaKind.App, token);
                ok = kind switch
                {
                    "totp" => await CheckCodeAsync(user, "totp", value, token),
                    "password" => !hasApp && passwords.Check(user.PasswordHash, value ?? string.Empty, out _),
                    _ => false,
                };
                if (!ok)
                {
                    await FailAsync(user, user.EmailFp, "prove", null, token);
                    return;
                }

                user.FailedCount = 0;
                await db.SaveChangesAsync(token);
                await sessions.ProveAsync(current.Id, token);
            },
            ct);
        return ok;
    }

    private async Task<SignInOutcome?> ReplaceAsync(Guid userId, Guid? replaces, string method, string? ip, CancellationToken ct)
    {
        SignInOutcome? result = null;
        await session.RunAsync(
            async token =>
            {
                await session.JoinAsync(db, token);
                var user = await LockRowAsync(userId, token);
                if (user.State == "Active")
                {
                    result = await FullAsync(user, replaces, method, ip, token);
                }
            },
            ct);
        return result;
    }

    private async Task<string> ReadyAsync(User user, CancellationToken ct) => await consents.MustAcceptAsync(user.SubjectId, ct) ? SessionStage.Policy : SessionStage.Full;

    private async Task<bool> CheckCodeAsync(User user, string kind, string? code, CancellationToken ct)
    {
        if (kind == "totp")
        {
            foreach (var m in await db.MfaMethods.Where(m => m.UserId == user.Id && m.Kind == MfaKind.App).ToListAsync(ct))
            {
                var secret = Convert.FromBase64String(await pii.UnprotectAsync(m.SecretEnc!, Places.MfaSecret(m.Id, m.SubjectId), ct));
                if (Totp.Match(secret, code ?? string.Empty, clock.GetUtcNow(), m.LastStep) is { } step)
                {
                    m.LastStep = step;
                    m.LastUsedAt = Now;
                    await db.SaveChangesAsync(ct);
                    return true;
                }
            }

            return false;
        }

        if (kind == "recovery")
        {
            var hash = await codes.HashAsync("recovery", user.Id, OneTimeCodes.Clean(code), ct);
            var used = await db.RecoveryCodes.Where(c => c.UserId == user.Id && c.CodeHash == hash && c.UsedAt == null)
                .ExecuteUpdateAsync(u => u.SetProperty(c => c.UsedAt, Now), ct);
            return used == 1;
        }

        return false;
    }

    private async Task<SignInOutcome> FullAsync(User user, Guid? replaces, string kind, string? ip, CancellationToken ct)
    {
        if (replaces is { } old)
        {
            await sessions.EndAsync(user.Id, old, null, "replaced", ct);
        }

        var stage = await ReadyAsync(user, ct);
        var result = new SignInOutcome(await sessions.StartAsync(user, stage, ip, ct), stage);
        await DoneAsync(user, kind, ct);
        await LogAsync(user, user.EmailFp, "ok", ip, ct);
        return result;
    }

    private async Task DoneAsync(User user, string kind, CancellationToken ct)
    {
        user.FailedCount = 0;
        user.LockedUntil = null;
        user.LastSignInAt = Now;
        await db.SaveChangesAsync(ct);
        await audit.WriteAsync(new AuditEvent("sign-in", "identity.User", user.Id) { ActorUserId = user.Id, Purpose = kind }, ct);
    }

    private async Task FailAsync(User user, byte[] fp, string kind, string? ip, CancellationToken ct)
    {
        user.FailedCount++;
        if (Lockout.WaitAfter(user.FailedCount) is { } wait)
        {
            user.LockedUntil = Now + wait;
            await audit.WriteAsync(new AuditEvent("account.locked", "identity.User", user.Id) { Result = string.Create(CultureInfo.InvariantCulture, $"{wait.TotalMinutes} min") }, ct);
        }

        await db.SaveChangesAsync(ct);
        await LogAsync(user, fp, "failed-" + kind, ip, ct);
    }

    /// <summary>Reads the user with a lock, so that parallel guesses are counted one after another.</summary>
    private async Task<User> LockRowAsync(Guid id, CancellationToken ct)
    {
        db.ChangeTracker.Clear();
        return await db.Users.FromSql($"SELECT * FROM [identity].[User] WITH (UPDLOCK, ROWLOCK) WHERE [Id] = {id}").SingleAsync(ct);
    }

    private async Task LogAsync(User? user, byte[] fp, string result, string? ip, CancellationToken ct)
    {
        var id = SequentialId.Create(clock.GetUtcNow());
        var subject = user?.SubjectId ?? WellKnown.OrganizationSubject;
        db.SignInAttempts.Add(new SignInAttempt
        {
            Id = id,
            SubjectId = subject,
            UserId = user?.Id,
            EmailFp = fp,
            AttemptAt = Now,
            ResultCode = result,
            IpEnc = ip is null ? null : await pii.ProtectAsync(ip, Places.AttemptIp(id, subject), ct),
        });
        await db.SaveChangesAsync(ct);
    }
}
