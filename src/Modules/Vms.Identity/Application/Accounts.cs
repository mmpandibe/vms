using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Vms.Contracts;
using Vms.Identity.Data;
using Vms.Identity.Domain;
using Vms.Security;
using Vms.Security.Data;
using Vms.Security.Keys;
using Vms.Shared;

namespace Vms.Identity.Application;

public sealed record SignUpRequest(string? Kind, string? CompanyName, string? Email, string? Password, string? Country, bool Accepted);

/// <summary>Sign-up, email check, reset and password change. Answers never show whether an email has an account.</summary>
public sealed class Accounts
{
    private static readonly TimeSpan CodeLife = TimeSpan.FromMinutes(15);
    private static readonly TimeSpan ResetLife = TimeSpan.FromMinutes(30);
    private readonly IdentityDbContext db;
    private readonly DbSession session;
    private readonly IPiiProtector pii;
    private readonly IFingerprints fingerprints;
    private readonly ISubjects subjects;
    private readonly ISubjectKeys keys;
    private readonly IConsents consents;
    private readonly IEmails emails;
    private readonly IAuditLog audit;
    private readonly Passwords passwords;
    private readonly OneTimeCodes codes;
    private readonly Sessions sessions;
    private readonly IdentitySettings settings;
    private readonly TimeProvider clock;

    internal Accounts(IdentityDbContext db, DbSession session, IPiiProtector pii, IFingerprints fingerprints, ISubjects subjects, ISubjectKeys keys, IConsents consents, IEmails emails, IAuditLog audit, Passwords passwords, OneTimeCodes codes, Sessions sessions, IOptions<IdentitySettings> settings, TimeProvider clock)
    {
        (this.db, this.session, this.pii, this.fingerprints, this.subjects, this.keys, this.consents, this.emails, this.audit, this.passwords, this.codes, this.sessions, this.settings, this.clock) =
            (db, session, pii, fingerprints, subjects, keys, consents, emails, audit, passwords, codes, sessions, settings.Value, clock);
    }

    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public static Dictionary<string, string[]> Check(SignUpRequest r)
    {
        ArgumentNullException.ThrowIfNull(r);
        var e = new Dictionary<string, string[]>();
        if (r.Kind is not ("individual" or "company"))
        {
            e["kind"] = ["choose"];
        }

        if (r.Kind == "company" && (string.IsNullOrWhiteSpace(r.CompanyName) || r.CompanyName.Length > 100))
        {
            e["companyName"] = ["required"];
        }

        if (!IsEmail(r.Email))
        {
            e["email"] = ["format"];
        }

        if (PasswordRules.Problem(r.Password ?? string.Empty, r.Email ?? string.Empty) is { } problem)
        {
            e["password"] = [problem];
        }

        if (r.Country is not { Length: 2 } || !r.Country.All(char.IsAsciiLetterUpper))
        {
            e["country"] = ["choose"];
        }

        if (!r.Accepted)
        {
            e["accepted"] = ["required"];
        }

        return e;
    }

    /// <summary>Gives an ID for the code step. It is the same kind of answer whether or not the email has an account.</summary>
    public async Task<Guid> SignUpAsync(SignUpRequest r, string? ip, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(r);
        var email = r.Email!.Trim();
        var fp = await fingerprints.ComputeAsync(FingerprintField.Email, email, ct);
        var hash = passwords.Hash(r.Password!);
        var id = SequentialId.Create(clock.GetUtcNow());
        var code = OneTimeCodes.NewDigits();
        var exists = await db.Users.AnyAsync(u => u.EmailFp == fp, ct);
        if (exists)
        {
            await emails.SendAsync(
                new EmailMessage(email, "You already have a VMS account", $"Someone, perhaps you, tried to sign up with this email. You already have an account.\n\nSign in or reset your password: {settings.WebAddress}/sign-in\n\nIf it was not you, you need to do nothing."),
                ct);
            return id;
        }

        await session.RunAsync(
            async token =>
            {
                var subject = await subjects.CreateAsync(SubjectType.Vendor, token);
                await session.JoinAsync(db, token);
                var details = JsonSerializer.Serialize(new { r.Kind, CompanyName = r.Kind == "company" ? r.CompanyName!.Trim() : null, r.Country });
                db.PendingSignUps.Add(new PendingSignUp
                {
                    Id = id,
                    SubjectId = subject,
                    EmailEnc = await pii.ProtectAsync(email, Places.PendingEmail(id, subject), token),
                    EmailFp = fp,
                    PasswordHash = hash,
                    DetailsEnc = await pii.ProtectAsync(details, Places.PendingDetails(id, subject), token),
                    IpEnc = ip is null ? null : await pii.ProtectAsync(ip, Places.PendingIp(id, subject), token),
                    CodeHash = await codes.HashAsync("sign-up", id, code, token),
                    CreatedAt = Now,
                    ExpiresAt = Now + CodeLife,
                });
                await db.SaveChangesAsync(token);
            },
            ct);
        await emails.SendAsync(
            new EmailMessage(email, "Your VMS code", $"Your code is {code}\n\nIt works for 15 minutes. If you did not sign up, ignore this email."),
            ct);
        return id;
    }

    /// <summary>Creates the account when the code is right.</summary>
    public async Task<bool> VerifyAsync(Guid id, string? code, CancellationToken ct)
    {
        var ok = false;
        await session.RunAsync(
            async token =>
            {
                await session.JoinAsync(db, token);

                // Counting first means that parallel guesses cannot pass the limit.
                var counted = await db.PendingSignUps.Where(p => p.Id == id && p.ExpiresAt > Now && p.Attempts < OneTimeCodes.MaxAttempts)
                    .ExecuteUpdateAsync(u => u.SetProperty(p => p.Attempts, p => p.Attempts + 1), token);
                if (counted == 0)
                {
                    return;
                }

                var pending = await db.PendingSignUps.SingleAsync(p => p.Id == id, token);
                if (!await codes.MatchesAsync(pending.CodeHash, "sign-up", id, OneTimeCodes.Clean(code), token) || await db.Users.AnyAsync(u => u.EmailFp == pending.EmailFp, token))
                {
                    return;
                }

                var email = await pii.UnprotectAsync(pending.EmailEnc, Places.PendingEmail(id, pending.SubjectId), token);
                var details = await pii.UnprotectAsync(pending.DetailsEnc, Places.PendingDetails(id, pending.SubjectId), token);
                var ip = pending.IpEnc is null ? null : await pii.UnprotectAsync(pending.IpEnc, Places.PendingIp(id, pending.SubjectId), token);
                var userId = SequentialId.Create(clock.GetUtcNow());
                db.Users.Add(new User
                {
                    Id = userId,
                    SubjectId = pending.SubjectId,
                    UserType = "Vendor",
                    State = "Active",
                    EmailEnc = await pii.ProtectAsync(email, Places.UserEmail(userId, pending.SubjectId), token),
                    EmailFp = pending.EmailFp,
                    SignUpDetailsEnc = await pii.ProtectAsync(details, Places.UserDetails(userId, pending.SubjectId), token),
                    PasswordHash = pending.PasswordHash,
                    SecurityStamp = Guid.NewGuid().ToString("N"),
                    CreatedAt = Now,
                });
                db.PendingSignUps.Remove(pending);
                await db.SaveChangesAsync(token);
                await consents.RecordAsync(pending.SubjectId, "policy", new DateTimeOffset(pending.CreatedAt, TimeSpan.Zero), ip, token);
                await audit.WriteAsync(new AuditEvent("account.create", "identity.User", userId) { ActorUserId = userId, FieldGroups = "Profile" }, token);
                ok = true;
            },
            ct);
        return ok;
    }

    public async Task StartResetAsync(string? email, CancellationToken ct)
    {
        if (!IsEmail(email))
        {
            return;
        }

        var fp = await fingerprints.ComputeAsync(FingerprintField.Email, email!, ct);
        var user = await db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.EmailFp == fp && u.State == "Active", ct);
        if (user is null)
        {
            return;
        }

        var id = SequentialId.Create(clock.GetUtcNow());
        var secret = OneTimeCodes.NewToken();
        await session.RunAsync(
            async token =>
            {
                await session.JoinAsync(db, token);
                await db.EmailCodes.Where(c => c.UserId == user.Id && c.UsedAt == null).ExecuteUpdateAsync(u => u.SetProperty(c => c.UsedAt, Now), token);
                db.EmailCodes.Add(new EmailCode { Id = id, EmailFp = fp, UserId = user.Id, Purpose = "reset", CodeHash = await codes.HashAsync("reset", id, secret, token), ExpiresAt = Now + ResetLife });
                await db.SaveChangesAsync(token);
                await audit.WriteAsync(new AuditEvent("password.reset-requested", "identity.User", user.Id), token);
            },
            ct);

        // After "#" the browser does not send it to any server.
        await emails.SendAsync(
            new EmailMessage(email!.Trim(), "Reset your VMS password", $"Open this link within 30 minutes to choose a new password:\n\n{settings.WebAddress}/reset-password#id={id:D}&key={secret}\n\nIf you did not ask for this, ignore this email."),
            ct);
    }

    /// <summary>Returns null when done, or a problem code.</summary>
    public async Task<string?> FinishResetAsync(Guid id, string? key, string? password, CancellationToken ct)
    {
        string? problem = "link";
        await session.RunAsync(
            async token =>
            {
                await session.JoinAsync(db, token);
                var counted = await db.EmailCodes.Where(c => c.Id == id && (c.Purpose == "reset" || c.Purpose == "invite") && c.UsedAt == null && c.ExpiresAt > Now && c.Attempts < OneTimeCodes.MaxAttempts)
                    .ExecuteUpdateAsync(u => u.SetProperty(c => c.Attempts, c => c.Attempts + 1), token);
                if (counted == 0)
                {
                    return;
                }

                var row = await db.EmailCodes.AsNoTracking().SingleAsync(c => c.Id == id, token);
                if (!await codes.MatchesAsync(row.CodeHash, row.Purpose, id, key ?? string.Empty, token))
                {
                    return;
                }

                var user = await db.Users.SingleAsync(u => u.Id == row.UserId, token);
                if (user.State != (row.Purpose == "invite" ? "Invited" : "Active"))
                {
                    return;
                }

                problem = PasswordRules.Problem(password ?? string.Empty, await pii.UnprotectAsync(user.EmailEnc, Places.UserEmail(user), token));
                if (problem is not null)
                {
                    // A weak password does not use up the link.
                    await db.EmailCodes.Where(c => c.Id == id).ExecuteUpdateAsync(u => u.SetProperty(c => c.Attempts, c => c.Attempts - 1), token);
                    return;
                }

                await db.EmailCodes.Where(c => c.Id == id).ExecuteUpdateAsync(u => u.SetProperty(c => c.UsedAt, Now), token);
                user.State = "Active";
                await SetPasswordAsync(user, password!, null, row.Purpose == "invite" ? "account.activate" : "password.reset", token);
            },
            ct);
        return problem;
    }

    public async Task<string?> ChangePasswordAsync(ActiveSession current, string? oldPassword, string? newPassword, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(current);
        string? problem = null;
        string? email = null;
        await session.RunAsync(
            async token =>
            {
                await session.JoinAsync(db, token);
                var user = await db.Users.SingleAsync(u => u.Id == current.UserId, token);
                if (!passwords.Check(user.PasswordHash, oldPassword ?? string.Empty, out _))
                {
                    problem = "wrong-password";
                    return;
                }

                email = await pii.UnprotectAsync(user.EmailEnc, Places.UserEmail(user), token);
                problem = PasswordRules.Problem(newPassword ?? string.Empty, email);
                if (problem is null)
                {
                    await SetPasswordAsync(user, newPassword!, current.Id, "password.change", token);
                }
            },
            ct);
        if (problem is null)
        {
            await emails.SendAsync(new EmailMessage(email!, "Your VMS password was changed", $"Your password was changed and other sessions were ended. If it was not you, reset it now: {settings.WebAddress}/reset-password"), ct);
        }

        return problem;
    }

    /// <summary>Removes sign-ups that were never confirmed, and their keys.</summary>
    public async Task<int> RemoveExpiredAsync(CancellationToken ct)
    {
        var before = Now.AddHours(-24);
        var old = await db.PendingSignUps.AsNoTracking().Where(p => p.ExpiresAt < before).Select(p => new { p.Id, p.SubjectId }).Take(200).ToListAsync(ct);
        foreach (var p in old)
        {
            await db.PendingSignUps.Where(x => x.Id == p.Id).ExecuteDeleteAsync(ct);
            await keys.DestroyAsync(p.SubjectId, DataGroup.Profile, WellKnown.SystemUser, null, ct);
            await keys.DestroyAsync(p.SubjectId, DataGroup.Communication, WellKnown.SystemUser, null, ct);
        }

        return old.Count;
    }

    internal static bool IsEmail(string? email) => email is { Length: <= 254 } && new EmailAddressAttribute().IsValid(email.Trim()) && email.Trim().All(c => !char.IsControl(c) && c != ' ');

    private async Task SetPasswordAsync(User user, string password, Guid? keepSession, string action, CancellationToken ct)
    {
        user.PasswordHash = passwords.Hash(password);
        user.SecurityStamp = Guid.NewGuid().ToString("N");
        user.FailedCount = 0;
        user.LockedUntil = null;
        await db.SaveChangesAsync(ct);
        await sessions.EndAsync(user.Id, null, keepSession, "password-changed", ct);
        await audit.WriteAsync(new AuditEvent(action, "identity.User", user.Id) { ActorUserId = user.Id }, ct);
    }
}
