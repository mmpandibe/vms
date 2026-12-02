using Microsoft.EntityFrameworkCore;
using Vms.Contracts;
using Vms.Notifications.Data;
using Vms.Security.Data;
using Vms.Shared;

namespace Vms.Notifications.Application;

internal sealed class Reminders(NotificationsDbContext db, DbSession session, IEnumerable<IReminderSender> senders, TimeProvider clock) : IReminders
{
    private const int MaxAttempts = 5;

    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public async Task PlanAsync(string rule, string recordType, Guid recordId, DateTime dueAt, CancellationToken ct)
    {
        await session.JoinAsync(db, ct);
        db.Chasers.Add(new Chaser { Id = SequentialId.Create(clock.GetUtcNow()), RuleCode = rule, RecordType = recordType, RecordId = recordId, DueAt = dueAt, LevelNo = 1 });
        await db.SaveChangesAsync(ct);
    }

    public async Task CancelAsync(string recordType, Guid recordId, CancellationToken ct)
    {
        await session.JoinAsync(db, ct);
        var now = Now;
        await db.Chasers.Where(c => c.RecordType == recordType && c.RecordId == recordId && c.SentAt == null && c.CancelledAt == null).ExecuteUpdateAsync(u => u.SetProperty(c => c.CancelledAt, now), ct);
    }

    /// <summary>Sends what is due. A failing one is tried again later, at most five times.</summary>
    public async Task<int> SendDueAsync(CancellationToken ct)
    {
        var now = Now;
        var due = await db.Chasers.AsNoTracking().Where(c => c.DueAt <= now && c.SentAt == null && c.CancelledAt == null && c.Attempts < MaxAttempts).OrderBy(c => c.DueAt).Take(100).ToListAsync(ct);
        var sent = 0;
        foreach (var chaser in due)
        {
            // Claimed first, so that two servers never send the same reminder.
            var claimed = await db.Chasers.Where(c => c.Id == chaser.Id && c.SentAt == null && c.CancelledAt == null && c.Attempts == chaser.Attempts)
                .ExecuteUpdateAsync(u => u.SetProperty(c => c.Attempts, c => c.Attempts + 1).SetProperty(c => c.SentAt, now), ct);
            if (claimed == 0 || senders.SingleOrDefault(s => s.Handles(chaser.RuleCode)) is not { } sender)
            {
                continue;
            }

            try
            {
                await sender.SendAsync(chaser.RuleCode, chaser.RecordId, ct);
                sent++;
            }
#pragma warning disable CA1031 // One failing reminder must not stop the others
            catch (Exception e) when (e is not OperationCanceledException)
#pragma warning restore CA1031
            {
                var later = now.AddMinutes(15);
                await db.Chasers.Where(c => c.Id == chaser.Id).ExecuteUpdateAsync(u => u.SetProperty(c => c.SentAt, (DateTime?)null).SetProperty(c => c.DueAt, later), ct);
            }
        }

        return sent;
    }
}
