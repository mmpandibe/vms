using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Vms.Assistant.Domain;

namespace Vms.Assistant.Application;

/// <summary>Asks the agents in the background, with a time limit and two more tries.</summary>
internal sealed partial class AgentWorker(AgentQueue queue, IServiceScopeFactory scopes, IOptions<AssistantSettings> settings, TimeProvider clock, ILogger<AgentWorker> logger) : BackgroundService
{
    private const int Tries = 3;

    protected override Task ExecuteAsync(CancellationToken stoppingToken) => Task.WhenAll(Enumerable.Range(0, 4).Select(_ => LoopAsync(stoppingToken)).Append(CleanAsync(stoppingToken)));

    private async Task LoopAsync(CancellationToken ct)
    {
        await foreach (var work in queue.Reader.ReadAllAsync(ct))
        {
            try
            {
                await RunAsync(work, ct);
            }
#pragma warning disable CA1031 // The next piece of work must still run
            catch (Exception e) when (e is not OperationCanceledException || !ct.IsCancellationRequested)
#pragma warning restore CA1031
            {
                Failed(logger, e.GetType().Name);
            }
        }
    }

    private async Task RunAsync(AgentWork work, CancellationToken ct)
    {
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(ct);
        queue.Running[work.RunId] = stop;
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var service = scope.ServiceProvider.GetRequiredService<AssistantService>();
            if (await service.FindAsync(work.SuggestionId, work.SubjectId, ct) is not { State: "Requested" })
            {
                return;
            }

            var purpose = Purposes.All[work.Purpose];
            var agent = service.Agent(work.Purpose);
            var problem = "off";
            for (var attempt = 1; agent is not null && attempt <= Tries; attempt++)
            {
                (var json, problem, var cost) = await AskAsync(agent, purpose, work, stop.Token);
                if (problem == "stopped")
                {
                    return;
                }

                if (json is not null)
                {
                    if (AnswerCheck.Read(purpose, json, service.List) is { } values)
                    {
                        await service.FinishAsync(work.RunId, work.SuggestionId, work.SubjectId, work.UserId, values, null, attempt, cost, ct);
                        return;
                    }

                    problem = "bad-format";
                }
            }

            await service.FinishAsync(work.RunId, work.SuggestionId, work.SubjectId, work.UserId, null, problem, agent is null ? 0 : Tries, null, ct);
        }
        finally
        {
            queue.Running.TryRemove(work.RunId, out _);
        }
    }

    private async Task<(string? Json, string Problem, decimal? Cost)> AskAsync(IAgentClient agent, Purpose purpose, AgentWork work, CancellationToken stop)
    {
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(settings.Value.TimeLimitSeconds), clock);
        using var both = CancellationTokenSource.CreateLinkedTokenSource(stop, limit.Token);
        using var input = JsonSerializer.SerializeToDocument(work.Input);
        using var schema = JsonSerializer.SerializeToDocument(new { fields = purpose.Output.Select(f => new { f.Name, f.MaxLength, f.List }) });
        try
        {
            var result = await agent.RunAsync(new AgentRequest(purpose.Code, purpose.PromptVersion, input, schema), both.Token);
            return (result.Json, string.Empty, result.Cost);
        }
        catch (OperationCanceledException)
        {
            return (null, stop.IsCancellationRequested ? "stopped" : "time-limit", null);
        }
#pragma warning disable CA1031 // Any failure of an agent is a failed try, never more
        catch (Exception e)
#pragma warning restore CA1031
        {
            Failed(logger, e.GetType().Name);
            return (null, "error", null);
        }
    }

    private async Task CleanAsync(CancellationToken ct)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromHours(1), clock);
        while (await timer.WaitForNextTickAsync(ct))
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<AssistantService>().RemoveExpiredAsync(ct);
            }
#pragma warning disable CA1031 // The next run tries again
            catch (Exception e) when (e is not OperationCanceledException)
#pragma warning restore CA1031
            {
                Failed(logger, e.GetType().Name);
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Work for an AI agent failed: {Type}")]
    private static partial void Failed(ILogger logger, string type);
}
