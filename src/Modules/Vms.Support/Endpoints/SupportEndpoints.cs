using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Vms.Contracts;
using Vms.Support.Application;

namespace Vms.Support.Endpoints;

internal static class SupportEndpoints
{
    public static void Map(IEndpointRouteBuilder endpoints)
    {
        // Everybody who is signed in: numbers of their own work, public help texts and their own question.
        endpoints.MapGet("/start", async (HelpDesk h, ICurrentUser me, CancellationToken ct) => Results.Ok(await h.StartAsync(me, ct)));
        var help = endpoints.MapGroup("/help");
        help.MapGet(string.Empty, async (HelpDesk h, ICurrentUser me, CancellationToken ct) => Results.Ok(await h.HelpAsync(me, ct)));
        help.MapPost("/ai", async (QuestionBody b, HelpDesk h, ICurrentUser me, CancellationToken ct) => Done(await h.AskAsync(me, b.Question, ct))).RequireRateLimiting("upload");
        help.MapPut("/ai", async (UsefulBody b, HelpDesk h, ICurrentUser me, CancellationToken ct) => Done(await h.JudgeAsync(me, b.Useful, ct)));
        var staff = endpoints.MapGroup("/help/requests").RequireAction("support.read");
        staff.MapGet(string.Empty, async (Tickets t, ICurrentUser me, CancellationToken ct) => Results.Ok(await t.ListAsync(me, false, ct)));
        staff.MapGet("/{key}", async (string key, Tickets t, ICurrentUser me, CancellationToken ct) => await t.ReadAsync(me, key, false, ct) is { } found ? Results.Ok(found) : Results.NotFound());
        staff.MapPost("/{key}", async (string key, TicketText b, Tickets t, ICurrentUser me, CancellationToken ct) => Done(await t.WriteAsync(me, key, b, false, ct)));
        var own = endpoints.MapGroup("/my-help").RequireAction("registration.self");
        own.MapGet(string.Empty, async (Tickets t, ICurrentUser me, CancellationToken ct) => Results.Ok(await t.ListAsync(me, true, ct)));
        own.MapGet("/{key}", async (string key, Tickets t, ICurrentUser me, CancellationToken ct) => await t.ReadAsync(me, key, true, ct) is { } found ? Results.Ok(found) : Results.NotFound());
        own.MapPost("/{key}", async (string key, TicketText b, Tickets t, ICurrentUser me, CancellationToken ct) => Done(await t.WriteAsync(me, key, b, true, ct)));
        own.MapPost(string.Empty, async (NewTicket n, Tickets t, ICurrentUser me, CancellationToken ct) =>
        {
            var (key, problem) = await t.AddAsync(me, n, ct);
            return problem is null ? Results.Ok(new { key }) : Done(problem);
        }).RequireRateLimiting("upload");
        var reports = endpoints.MapGroup("/reports").RequireAction("reports.read");
        reports.MapGet(string.Empty, async (HelpDesk h, ICurrentUser me, CancellationToken ct) => Results.Ok(await h.ReportsAsync(me, ct)));
        reports.MapPost("/{code}", async (string code, ReportBody b, HelpDesk h, ICurrentUser me, CancellationToken ct) =>
            await h.RunAsync(me, code, b, false, ct) is not { } run ? Results.NotFound() : run.Table is { } table ? Results.Ok(new { run.Name, table.Columns, table.Rows }) : Done(run.Problem));
        reports.MapPost("/{code}/csv", async (string code, ReportBody b, HelpDesk h, ICurrentUser me, HttpContext http, CancellationToken ct) =>
        {
            if (await h.RunAsync(me, code, b, true, ct) is not { } run)
            {
                return Results.NotFound();
            }

            http.Response.Headers.CacheControl = "no-store";
            return run.Table is { } table ? Results.File(HelpDesk.Csv(table), "application/octet-stream", code + ".csv") : Done(run.Problem);
        });
    }

    private static IResult Done(string? problem) => problem is null ? Results.NoContent() : Results.Problem(
        statusCode: problem == "changed-elsewhere" ? StatusCodes.Status409Conflict : StatusCodes.Status400BadRequest,
        extensions: new Dictionary<string, object?> { ["code"] = problem });

    internal sealed record QuestionBody(string? Question);

    internal sealed record UsefulBody(bool Useful);
}
