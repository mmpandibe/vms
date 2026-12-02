using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Vms.Contracts;
using Vms.Performance.Application;

namespace Vms.Performance.Endpoints;

internal static class PerformanceEndpoints
{
    public static void Map(IEndpointRouteBuilder endpoints)
    {
        var staff = endpoints.MapGroup("/performance");
        staff.MapPost("/search", async (ScoreSearch q, PerformanceDesk p, ICurrentUser me, CancellationToken ct) => Results.Ok(await p.SearchAsync(me, q, ct))).RequireAction("performance.read");
        staff.MapGet("/vendors/{key}", async (string key, PerformanceDesk p, ICurrentUser me, CancellationToken ct) => Found(await p.ReadAsync(me, key, ct))).RequireAction("performance.read");
        staff.MapPut("/vendors/{key}/ratings", async (string key, RatingBody b, PerformanceDesk p, ICurrentUser me, CancellationToken ct) => Done(await p.RateAsync(me, key, b, ct))).RequireAction("performance.rate");
        staff.MapPost("/vendors/{key}/ai", async (string key, AiBody b, PerformanceDesk p, ICurrentUser me, CancellationToken ct) => Done(await p.AskAiAsync(me, key, b.Process, ct))).RequireAction("performance.rate").RequireRateLimiting("upload");
        staff.MapDelete("/vendors/{key}/ai", async (string key, PerformanceDesk p, ICurrentUser me, CancellationToken ct) => Done(await p.RejectAiAsync(me, key, ct))).RequireAction("performance.rate");
        staff.MapGet("/contests", async (PerformanceDesk p, ICurrentUser me, CancellationToken ct) => Results.Ok(await p.ContestsAsync(me, ct))).RequireAction("performance.decide");
        staff.MapGet("/contests/{key}", async (string key, PerformanceDesk p, ICurrentUser me, CancellationToken ct) => Found(await p.ReadContestAsync(me, key, ct))).RequireAction("performance.decide");
        staff.MapPost("/contests/{key}/decide", async (string key, ContestDecision d, PerformanceDesk p, ICurrentUser me, CancellationToken ct) => Done(await p.DecideAsync(me, key, d, ct))).RequireAction("performance.decide");
        staff.MapGet("/rules", async (PerformanceDesk p, ICurrentUser me, CancellationToken ct) => Results.Ok(await p.RulesAsync(me, ct))).RequireAction("performance.rules");
        staff.MapPut("/rules/{id:guid}", async (Guid id, RuleBody b, PerformanceDesk p, ICurrentUser me, CancellationToken ct) => Done(await p.SetRuleAsync(me, id, b, ct))).RequireAction("performance.rules");
        staff.MapPost("/measures", async (MeasureSearch q, PerformanceDesk p, ICurrentUser me, CancellationToken ct) => await p.MeasuresAsync(me, q, ct) is { } found ? Results.Ok(found) : Done("period")).RequireAction("measures.read");
        var own = endpoints.MapGroup("/my-performance").RequireAction("registration.self");
        own.MapGet(string.Empty, async (PerformanceDesk p, ICurrentUser me, CancellationToken ct) => Results.Ok(await p.MineAsync(me, ct)));
        own.MapPost("/contests", async (NewContest n, PerformanceDesk p, ICurrentUser me, CancellationToken ct) => Done(await p.ContestAsync(me, n, ct)));
    }

    private static IResult Found(object? found) => found is null ? Results.NotFound() : Results.Ok(found);

    private static IResult Done(string? problem) => problem is null ? Results.NoContent() : Results.Problem(
        statusCode: problem == "changed-elsewhere" ? StatusCodes.Status409Conflict : StatusCodes.Status400BadRequest,
        extensions: new Dictionary<string, object?> { ["code"] = problem });

    internal sealed record AiBody(string? Process);
}
