using System.Security.Cryptography;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Vms.Contracts;
using Vms.Identity.Data;
using Vms.Security;
using Vms.Security.Data;
using Vms.Shared;

namespace Vms.Identity.Application;

public static class SessionStage
{
    public const string Full = "full";
    public const string Mfa = "mfa";
    public const string Setup = "setup";

    /// <summary>Signed in, but a current policy must be accepted first.</summary>
    public const string Policy = "policy";
}

public sealed record ActiveSession(Guid Id, Guid UserId, Guid SubjectId, string UserType, string Stage, DateTime StrongAt, DateTime EndsAt, bool IsMfaRequired);

/// <summary>Sessions are kept on the server, so they can be ended at once.</summary>
public sealed class Sessions(IdentityDbContext db, DbSession session, IPiiProtector pii, IAuditLog audit, IOptions<IdentitySettings> settings, TimeProvider clock)
{
    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    /// <summary>Starts a session in the running transaction and gives its secret token once.</summary>
    internal async Task<string> StartAsync(User user, string stage, string? ip, CancellationToken ct)
    {
        await session.JoinAsync(db, ct);
        var token = RandomNumberGenerator.GetBytes(32);
        var id = SequentialId.Create(clock.GetUtcNow());
        db.Sessions.Add(new Session
        {
            Id = id,
            UserId = user.Id,
            SubjectId = user.SubjectId,
            TokenHash = SHA256.HashData(token),
            StageCode = stage,
            StrongAt = Now,
            CreatedAt = Now,
            LastSeenAt = Now,
            EndsAt = Now.AddHours(settings.Value.SessionHours),
            IpEnc = ip is null ? null : await pii.ProtectAsync(ip, Places.SessionIp(id, user.SubjectId), ct),
        });
        await db.SaveChangesAsync(ct);
        return WebEncoders.Base64UrlEncode(token);
    }

    public async Task<ActiveSession?> FindAsync(string token, CancellationToken ct)
    {
        byte[] hash;
        try
        {
            hash = SHA256.HashData(WebEncoders.Base64UrlDecode(token));
        }
        catch (FormatException)
        {
            return null;
        }

        var idleSince = Now.AddMinutes(-settings.Value.IdleMinutes);
        var now = Now;
        var found = await (from s in db.Sessions.AsNoTracking()
                           join u in db.Users.AsNoTracking() on s.UserId equals u.Id
                           where s.TokenHash == hash && s.EndReason == null && s.EndsAt > now && s.LastSeenAt > idleSince && u.State == "Active"
                           select new { Session = s, u.UserType, u.IsMfaRequired }).SingleOrDefaultAsync(ct);
        if (found is null)
        {
            return null;
        }

        if (found.Session.LastSeenAt < now.AddMinutes(-1))
        {
            await db.Sessions.Where(s => s.Id == found.Session.Id).ExecuteUpdateAsync(u => u.SetProperty(s => s.LastSeenAt, now), ct);
        }

        var x = found.Session;
        return new ActiveSession(x.Id, x.UserId, x.SubjectId, found.UserType, x.StageCode, x.StrongAt, x.EndsAt, found.IsMfaRequired);
    }

    /// <summary>Ends sessions in the running transaction.</summary>
    internal async Task EndAsync(Guid userId, Guid? only, Guid? except, string reason, CancellationToken ct)
    {
        await session.JoinAsync(db, ct);
        await db.Sessions.Where(s => s.UserId == userId && s.EndReason == null && (only == null || s.Id == only) && (except == null || s.Id != except))
            .ExecuteUpdateAsync(u => u.SetProperty(s => s.EndReason, reason), ct);
    }

    public Task EndWithAuditAsync(Guid userId, Guid? only, Guid? except, string reason, CancellationToken ct) => session.RunAsync(
        async token =>
        {
            await EndAsync(userId, only, except, reason, token);
            await audit.WriteAsync(new AuditEvent("session.end", "identity.Session", only) { ActorUserId = userId, Result = reason }, token);
        },
        ct);

    internal async Task ProveAsync(Guid sessionId, CancellationToken ct)
    {
        await session.JoinAsync(db, ct);
        await db.Sessions.Where(s => s.Id == sessionId).ExecuteUpdateAsync(u => u.SetProperty(s => s.StrongAt, Now), ct);
    }

    public async Task<IReadOnlyList<object>> ListAsync(ActiveSession current, CancellationToken ct)
    {
        var now = Now;
        var idleSince = now.AddMinutes(-settings.Value.IdleMinutes);
        var rows = await db.Sessions.AsNoTracking()
            .Where(s => s.UserId == current.UserId && s.EndReason == null && s.EndsAt > now && s.LastSeenAt > idleSince)
            .OrderByDescending(s => s.LastSeenAt).ToListAsync(ct);
        var list = new List<object>();
        foreach (var s in rows)
        {
            var ip = s.IpEnc is null ? null : await pii.UnprotectAsync(s.IpEnc, Places.SessionIp(s.Id, s.SubjectId), ct);
            list.Add(new { s.Id, s.CreatedAt, s.LastSeenAt, Ip = ip, IsCurrent = s.Id == current.Id });
        }

        return list;
    }
}
