using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Vms.Contracts;
using Vms.Privacy.Data;
using Vms.Privacy.Domain;
using Vms.Security;

namespace Vms.Privacy.Application;

/// <summary>Deletes what approved rules no longer allow to keep: groups whose hold ended, and applicants who were not accepted (R-01R).</summary>
public sealed class RetentionRun(PrivacyDbContext db, Retention retention, DataRequests requests, IOnboardingFacts onboarding, TimeProvider clock)
{
    private static readonly IReadOnlySet<DataGroup> All = new HashSet<DataGroup>(Enum.GetValues<DataGroup>());

    public async Task<int> RunAsync(CancellationToken ct)
    {
        var done = 0;
        var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        foreach (var hold in await db.LegalHolds.AsNoTracking().Where(h => h.HoldUntil <= today).Take(100).ToListAsync(ct))
        {
            var group = Enum.Parse<DataGroup>(hold.GroupCode);
            var code = group switch { DataGroup.IdentityDocuments => "R-03", DataGroup.Finance => "R-04", _ => "R-05" };
            if (await retention.ApprovedMonthsAsync(code, ct) is null)
            {
                continue;
            }

            await requests.EraseAsync(hold.SubjectId, null, new HashSet<DataGroup> { group }, WellKnown.SystemUser, null, ct);
            await db.LegalHolds.Where(h => h.Id == hold.Id).ExecuteDeleteAsync(ct);
            if (!await db.LegalHolds.AnyAsync(h => h.SubjectId == hold.SubjectId, ct))
            {
                await db.Subjects.Where(s => s.Id == hold.SubjectId).ExecuteUpdateAsync(u => u.SetProperty(s => s.ErasedAt, clock.GetUtcNow().UtcDateTime), ct);
            }

            done++;
        }

        if (await retention.ApprovedMonthsAsync("R-01R", ct) is { } months)
        {
            var before = clock.GetUtcNow().UtcDateTime.AddMonths(-months);
            var erased = await db.Subjects.AsNoTracking().Where(s => s.ErasedAt != null).Select(s => s.Id).ToListAsync(ct);
            foreach (var (_, subject, user) in (await onboarding.EndedBeforeAsync(before, ct)).Where(e => !erased.Contains(e.SubjectId)).Take(50))
            {
                await requests.EraseAsync(subject, user, All, WellKnown.SystemUser, null, ct);
                await db.Subjects.Where(s => s.Id == subject).ExecuteUpdateAsync(u => u.SetProperty(s => s.ErasedAt, clock.GetUtcNow().UtcDateTime), ct);
                done++;
            }
        }

        return done;
    }
}

internal sealed partial class RetentionWorker(IServiceScopeFactory scopes, TimeProvider clock, ILogger<RetentionWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromHours(6), clock);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<RetentionRun>().RunAsync(stoppingToken);
            }
#pragma warning disable CA1031 // The next run tries again
            catch (Exception e) when (e is not OperationCanceledException)
#pragma warning restore CA1031
            {
                Failed(logger, e.GetType().Name);
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Applying retention failed: {Type}")]
    private static partial void Failed(ILogger logger, string type);
}
