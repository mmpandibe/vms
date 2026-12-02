using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Vms.Contracts;
using Vms.Security.Data;
using Vms.Support.Data;

namespace Vms.Support.Application;

/// <summary>The copyediting summary before 9 AM (HLP-04) and the open items for Finance every Monday (INV-05). They name no vendor.</summary>
public sealed class DailyMails(SupportDbContext db, DbSession session, IWorkFacts work, IJobAccess jobs, IInvoiceFacts invoices, IContacts contacts, IEmails emails, IWorkCalendar calendar, TimeProvider clock)
{
    private const string Allocation = "allocation";
    private const string OpenItems = "open-items";

    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public async Task RunAsync(CancellationToken ct)
    {
        var today = calendar.DayOf(Now);
        if (!calendar.IsWorkingDay(today) || Now < calendar.EndOf(today.AddDays(-1)).AddHours(8))
        {
            return;
        }

        var last = await db.Runs.AsNoTracking().Where(r => r.Code == Allocation).OrderByDescending(r => r.Day).Select(r => (DateTime?)r.RanAt).FirstOrDefaultAsync(ct);
        if (await ClaimAsync(Allocation, today, ct))
        {
            await SummaryAsync(last is { } l && Now - l < TimeSpan.FromDays(10) ? l : Now.AddDays(-4), ct);
        }

        if (today.DayOfWeek == DayOfWeek.Monday && await ClaimAsync(OpenItems, today, ct))
        {
            await FinanceAsync(ct);
        }
    }

    /// <summary>Claimed first, so that two servers never send the same report.</summary>
    private async Task<bool> ClaimAsync(string code, DateOnly day, CancellationToken ct)
    {
        if (await db.Runs.AsNoTracking().AnyAsync(r => r.Code == code && r.Day == day, ct))
        {
            return false;
        }

        return await session.TryUniqueAsync(
            db,
            async token =>
            {
                db.Runs.Add(new ReportRun { Code = code, Day = day, RanAt = Now });
                await db.SaveChangesAsync(token);
            },
            ct);
    }

    private async Task SummaryAsync(DateTime since, CancellationToken ct)
    {
        var given = await work.AllocatedAsync("CE", since, Now, ct);
        var headers = await jobs.AllAsync(given, ct);
        foreach (var pm in given.Where(headers.ContainsKey).Select(j => headers[j]).GroupBy(j => j.PmUserId))
        {
            if (await contacts.EmailOfAsync(pm.Key, ct) is not { } address)
            {
                continue;
            }

            var lines = pm.OrderBy(j => j.Title, StringComparer.Ordinal).ThenBy(j => j.Article, StringComparer.Ordinal).Select(j => $"{j.Title}, {j.Article}: {contacts.WebAddress}/jobs/{j.Key}");
            await emails.SendAsync(new EmailMessage(address, $"Copyediting: {pm.Count()} files allocated", $"These copyediting files were allocated since the last summary:\n\n{string.Join('\n', lines)}\n\nVendor Management Team"), ct);
        }
    }

    private async Task FinanceAsync(CancellationToken ct)
    {
        var open = await invoices.OpenAsync(ct);
        if (open.Count == 0)
        {
            return;
        }

        var lines = open.Select(o => $"{o.Key}: {o.Status}{(o.PayBy is { } pay ? ", pay by " + pay.ToString("dd-MMM-yyyy", CultureInfo.InvariantCulture) : o.DueAt is { } due ? ", due " + calendar.DayOf(due).ToString("dd-MMM-yyyy", CultureInfo.InvariantCulture) : string.Empty)}");
        foreach (var address in await contacts.EmailsOfRoleAsync("FinancialTeam", ct))
        {
            await emails.SendAsync(new EmailMessage(address, "Payment Status to be updated", $"Dear Finance Team,\n\nThis is the status report of open items. If payment has been made, please mark the invoice as paid: {contacts.WebAddress}/invoices\n\n{string.Join('\n', lines)}\n\nBest regards,\nVendor Management Team"), ct);
        }
    }
}

internal sealed partial class DailyWorker(IServiceScopeFactory scopes, TimeProvider clock, ILogger<DailyWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(10), clock);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<DailyMails>().RunAsync(stoppingToken);
            }
#pragma warning disable CA1031 // The next run tries again
            catch (Exception e) when (e is not OperationCanceledException)
#pragma warning restore CA1031
            {
                Failed(logger, e.GetType().Name);
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Sending daily emails failed: {Type}")]
    private static partial void Failed(ILogger logger, string type);
}
