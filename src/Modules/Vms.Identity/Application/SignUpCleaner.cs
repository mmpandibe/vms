using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Vms.Identity.Application;

/// <summary>Removes unconfirmed sign-ups every hour.</summary>
internal sealed partial class SignUpCleaner(IServiceScopeFactory scopes, TimeProvider clock, ILogger<SignUpCleaner> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromHours(1), clock);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<Accounts>().RemoveExpiredAsync(stoppingToken);
            }
#pragma warning disable CA1031 // The next run tries again; the app must not stop
            catch (Exception e) when (e is not OperationCanceledException)
#pragma warning restore CA1031
            {
                Failed(logger, e.GetType().Name);
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Removing expired sign-ups failed: {Type}")]
    private static partial void Failed(ILogger logger, string type);
}
