using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Vms.Contracts;
using Vms.Feedback.Application;

namespace Vms.Feedback.Endpoints;

internal static class FeedbackEndpoints
{
    public static void Map(IEndpointRouteBuilder endpoints)
    {
        var staff = endpoints.MapGroup("/feedback");
        staff.MapPost("/search", async (FeedbackSearch q, FeedbackThreads f, ICurrentUser me, CancellationToken ct) => Results.Ok(await f.SearchAsync(me, q, ct))).RequireAction("feedback.read");
        staff.MapGet("/{key}", async (string key, FeedbackThreads f, ICurrentUser me, CancellationToken ct) => await f.ReadAsync(me, key, ct) is { } found ? Results.Ok(found) : Results.NotFound()).RequireAction("feedback.read");
        staff.MapGet("/of-job/{key}", async (string key, FeedbackThreads f, ICurrentUser me, CancellationToken ct) => await f.OfJobAsync(me, key, ct) is { } found ? Results.Ok(found) : Results.NotFound()).RequireAction("feedback.read");
        staff.MapPost("/of-job/{key}", async (string key, NewFeedback n, FeedbackThreads f, ICurrentUser me, CancellationToken ct) =>
        {
            var (made, problem) = await f.OpenAsync(me, key, n, ct);
            return problem is null ? Results.Ok(new { key = made }) : Done(problem);
        }).RequireAction("feedback.write");
        staff.MapPost("/of-job/{key}/ai", async (string key, DraftBody b, FeedbackThreads f, ICurrentUser me, CancellationToken ct) => Done(await f.AskAiAsync(me, key, b, ct))).RequireAction("feedback.write").RequireRateLimiting("upload");
        staff.MapGet("/of-job/{key}/ai", async (string key, FeedbackThreads f, ICurrentUser me, CancellationToken ct) => await f.AiAsync(me, key, ct) is { } found ? Results.Ok(found) : Results.NotFound()).RequireAction("feedback.write");
        staff.MapPut("/of-job/{key}/ai", async (string key, UsefulBody b, FeedbackThreads f, ICurrentUser me, CancellationToken ct) => Done(await f.JudgeAiAsync(me, key, b.Useful, ct))).RequireAction("feedback.write");
        staff.MapPost("/{key}/messages", async (string key, MessageBody b, FeedbackThreads f, ICurrentUser me, CancellationToken ct) => Done(await f.WriteAsync(me, key, b, ct))).RequireAction("feedback.write");
        staff.MapPut("/{key}/type", async (string key, TypeBody b, FeedbackThreads f, ICurrentUser me, CancellationToken ct) => Done(await f.SetTypeAsync(me, key, b, ct))).RequireAction("feedback.write");
        staff.MapPost("/{key}/close", async (string key, VersionBody b, FeedbackThreads f, ICurrentUser me, CancellationToken ct) => Done(await f.CloseAsync(me, key, b.Version, ct))).RequireAction("feedback.write");
        var own = endpoints.MapGroup("/my-feedback").RequireAction("registration.self");
        own.MapGet(string.Empty, async (FeedbackThreads f, ICurrentUser me, CancellationToken ct) => Results.Ok(await f.MineAsync(me, ct)));
        own.MapGet("/{key}", async (string key, FeedbackThreads f, ICurrentUser me, CancellationToken ct) => await f.ReadMineAsync(me, key, ct) is { } found ? Results.Ok(found) : Results.NotFound());
        own.MapPost("/{key}/messages", async (string key, MessageBody b, FeedbackThreads f, ICurrentUser me, CancellationToken ct) => Done(await f.ReplyAsync(me, key, b, ct)));
    }

    private static IResult Done(string? problem) => problem is null ? Results.NoContent() : Results.Problem(
        statusCode: problem == "changed-elsewhere" ? StatusCodes.Status409Conflict : StatusCodes.Status400BadRequest,
        extensions: new Dictionary<string, object?> { ["code"] = problem });

    internal sealed record UsefulBody(bool Useful);

    internal sealed record VersionBody(string? Version);
}
