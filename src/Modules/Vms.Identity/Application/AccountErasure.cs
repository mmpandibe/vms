using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Vms.Identity.Data;
using Vms.Security;
using Vms.Security.Data;

namespace Vms.Identity.Application;

/// <summary>The account is closed for good: sessions end, sign-in methods go, and the password can never match again.</summary>
internal sealed class AccountErasure(IdentityDbContext db, DbSession session) : IErasureStep
{
    public Task EraseAsync(Guid subjectId, Guid? userId, IReadOnlySet<DataGroup> groups, CancellationToken ct) => !groups.Contains(DataGroup.Profile) ? Task.CompletedTask : session.RunAsync(
        async t =>
        {
            await session.JoinAsync(db, t);
            var users = await db.Users.Where(u => u.SubjectId == subjectId || u.Id == userId).Select(u => u.Id).ToListAsync(t);
            await db.Sessions.Where(s => users.Contains(s.UserId)).ExecuteDeleteAsync(t);
            await db.MfaMethods.Where(m => users.Contains(m.UserId)).ExecuteDeleteAsync(t);
            await db.RecoveryCodes.Where(r => users.Contains(r.UserId)).ExecuteDeleteAsync(t);
            await db.EmailCodes.Where(c => c.UserId != null && users.Contains(c.UserId.Value)).ExecuteDeleteAsync(t);
            await db.SignInAttempts.Where(a => a.SubjectId == subjectId).ExecuteDeleteAsync(t);
            await db.PendingSignUps.Where(p => p.SubjectId == subjectId).ExecuteDeleteAsync(t);
            var never = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
            await db.Users.Where(u => users.Contains(u.Id)).ExecuteUpdateAsync(u => u.SetProperty(x => x.State, "Erased").SetProperty(x => x.PasswordHash, never).SetProperty(x => x.SecurityStamp, never), t);
        },
        ct);
}
