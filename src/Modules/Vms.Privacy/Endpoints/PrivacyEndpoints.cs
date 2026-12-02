using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Vms.Contracts;
using Vms.Privacy.Application;

namespace Vms.Privacy.Endpoints;

internal static class PrivacyEndpoints
{
    public static void Map(IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/privacy");
        group.MapGet("/policies", async (Consents consents, CancellationToken ct) =>
            Results.Ok((await consents.CurrentAsync(ct)).Select(p => new { p.Kind, p.Title, p.VersionNo, p.PublishedAt, p.Summary, p.BodyText }))).AllowAnonymous();
        group.MapGet("/consents", async (Consents consents, ICurrentUser user, CancellationToken ct) => Results.Ok(await consents.OverviewAsync(user.SubjectId, ct)));
        group.MapPut("/consents/{purpose}", async (string purpose, Consents consents, ICurrentUser user, CancellationToken ct) =>
            await consents.SetAsync(user.SubjectId, user.UserId, purpose, true, ct) ? Results.NoContent() : Results.NotFound());
        group.MapDelete("/consents/{purpose}", async (string purpose, Consents consents, ICurrentUser user, CancellationToken ct) =>
            await consents.SetAsync(user.SubjectId, user.UserId, purpose, false, ct) ? Results.NoContent() : Results.NotFound());

        // The signed-in person's own requests. Asking needs a fresh sign-in, which confirms who it is.
        group.MapGet("/my-requests", async (DataRequests r, ICurrentUser me, CancellationToken ct) => Results.Ok(await r.MineAsync(me, ct)));
        group.MapPost("/my-requests", async (NewRequest n, DataRequests r, ICurrentUser me, CancellationToken ct) =>
        {
            if (!me.IsRecent)
            {
                return Done("prove-again", StatusCodes.Status403Forbidden);
            }

            var (key, problem) = await r.AddAsync(me, n, ct);
            return problem is null ? Results.Ok(new { key }) : Done(problem);
        }).RequireRateLimiting("upload");
        group.MapPost("/my-requests/{key}/withdraw", async (string key, DataRequests r, ICurrentUser me, CancellationToken ct) => Done(await r.WithdrawAsync(me, key, ct)));
        group.MapPost("/my-data", async (DataRequests r, ICurrentUser me, HttpContext http, CancellationToken ct) =>
        {
            if (!me.IsRecent)
            {
                return Done("prove-again", StatusCodes.Status403Forbidden);
            }

            http.Response.Headers.CacheControl = "no-store";
            return Results.File(await r.CopyAsync(me, ct), "application/octet-stream", "my-data.json");
        }).RequireRateLimiting("upload");
        group.MapGet("/track/{id:guid}", async (Guid id, string? token, DataRequests r, CancellationToken ct) => await r.TrackAsync(id, token, ct) is { } found ? Results.Ok(found) : Results.NotFound()).AllowAnonymous().RequireRateLimiting("upload");

        var staff = endpoints.MapGroup("/privacy/requests");
        staff.MapGet(string.Empty, async (DataRequests r, ICurrentUser me, CancellationToken ct) => Results.Ok(await r.ListAsync(me, ct))).RequireAction("privacy.read");
        staff.MapGet("/{key}", async (string key, DataRequests r, ICurrentUser me, CancellationToken ct) => await r.ReadAsync(me, key, ct) is { } found ? Results.Ok(found) : Results.NotFound()).RequireAction("privacy.read");
        staff.MapPost("/{key}/answer", async (string key, AnswerBody b, DataRequests r, ICurrentUser me, CancellationToken ct) => Done(await r.AnswerAsync(me, key, b, false, ct))).RequireAction("privacy.process");
        staff.MapPost("/{key}/refuse", async (string key, AnswerBody b, DataRequests r, ICurrentUser me, CancellationToken ct) => Done(await r.AnswerAsync(me, key, b, true, ct))).RequireAction("privacy.process");
        staff.MapPost("/{key}/approve", async (string key, StepBody b, DataRequests r, ICurrentUser me, CancellationToken ct) => Done(await r.ApproveAsync(me, key, b.Version, ct))).RequireAction("privacy.process", recent: true);
        staff.MapPost("/{key}/partners", async (string key, StepBody b, DataRequests r, ICurrentUser me, CancellationToken ct) => Done(await r.PartnersAsync(me, key, b, ct))).RequireAction("privacy.process");
        staff.MapPost("/{key}/verify", async (string key, StepBody b, DataRequests r, ICurrentUser me, CancellationToken ct) => Done(await r.VerifyAsync(me, key, b.Version, ct))).RequireAction("privacy.verify", recent: true);

        var rules = endpoints.MapGroup("/privacy/retention");
        rules.MapGet(string.Empty, async (Retention r, ICurrentUser me, CancellationToken ct) => Results.Ok(await r.ListAsync(me, ct))).RequireAction("privacy.read");
        rules.MapPut("/{code}", async (string code, MonthsBody b, Retention r, ICurrentUser me, CancellationToken ct) => Done(await r.SetAsync(me, code, b.Months, ct))).RequireAction("retention.manage", recent: true);
        rules.MapPost("/{code}/approve", async (string code, Retention r, ICurrentUser me, CancellationToken ct) => Done(await r.ApproveAsync(me, code, ct))).RequireAction("retention.approve", recent: true);
    }

    private static IResult Done(string? problem, int? status = null) => problem is null ? Results.NoContent() : Results.Problem(
        statusCode: status ?? (problem == "changed-elsewhere" ? StatusCodes.Status409Conflict : StatusCodes.Status400BadRequest),
        extensions: new Dictionary<string, object?> { ["code"] = problem });
}
