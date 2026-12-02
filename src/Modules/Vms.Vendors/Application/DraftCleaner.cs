using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Vms.Vendors.Application;

internal sealed partial class DraftCleaner(IServiceScopeFactory scopes, TimeProvider clock, ILogger<DraftCleaner> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromHours(6), clock);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<Registration>().RemoveExpiredAsync(stoppingToken);
                await scope.ServiceProvider.GetRequiredService<Invitations>().RemoveOldAsync(stoppingToken);
            }
#pragma warning disable CA1031 // The next run tries again
            catch (Exception e) when (e is not OperationCanceledException)
#pragma warning restore CA1031
            {
                Failed(logger, e.GetType().Name);
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Removing expired drafts failed: {Type}")]
    private static partial void Failed(ILogger logger, string type);
}
