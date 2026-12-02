using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Vms.Billing.Application;

/// <summary>Prepares the invoices of periods that are over. It approves nothing.</summary>
internal sealed partial class InvoiceWorker(IServiceScopeFactory scopes, TimeProvider clock, ILogger<InvoiceWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromHours(1), clock);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<Invoices>().PrepareAsync(null, false, stoppingToken);
            }
#pragma warning disable CA1031 // The next run tries again
            catch (Exception e) when (e is not OperationCanceledException)
#pragma warning restore CA1031
            {
                Failed(logger, e.GetType().Name);
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Preparing invoices failed: {Type}")]
    private static partial void Failed(ILogger logger, string type);
}
