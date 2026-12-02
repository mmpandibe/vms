using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Vms.Contracts;
using Vms.Work.Application;

namespace Vms.Work.Endpoints;

internal static class JobEndpoints
{
    /// <summary>Many files come in one after the other, so this allows more than a person's own uploads.</summary>
    public const string RateLimit = "job-upload";
    private const long Max = (100L * 1024 * 1024) + 1;

    public static void Map(IEndpointRouteBuilder endpoints)
    {
        var jobs = endpoints.MapGroup("/jobs");
        jobs.MapGet("/options", async (Jobs j, ICurrentUser me, CancellationToken ct) => Results.Ok(await j.OptionsAsync(me, ct))).RequireAction("jobs.read");
        jobs.MapPost("/search", async (JobSearch q, Jobs j, ICurrentUser me, CancellationToken ct) => Results.Ok(await j.SearchAsync(me, q, ct))).RequireAction("jobs.read");
        jobs.MapGet("/{key}", async (string key, Jobs j, ICurrentUser me, CancellationToken ct) => await j.DetailAsync(me, key, ct) is { } found ? Results.Ok(found) : Results.NotFound()).RequireAction("jobs.read");
        jobs.MapPut(string.Empty, async ([AsParameters] NewJob n, Jobs j, ICurrentUser me, HttpContext http, CancellationToken ct) =>
        {
            var (content, problem) = await RawBody.ReadAsync(http, Max, ct);
            if (problem is not null)
            {
                return Done(problem);
            }

            var (job, wrong) = await j.AddAsync(me, n, RawBody.FileName(http), content!, ct);
            return wrong is null ? Results.Ok(job) : Done(wrong);
        }).RequireAction("jobs.manage").RequireRateLimiting(RateLimit);
        jobs.MapPut("/{key}/files", async (string key, Jobs j, ICurrentUser me, HttpContext http, CancellationToken ct) =>
        {
            var (content, problem) = await RawBody.ReadAsync(http, Max, ct);
            return Done(problem ?? await j.AddFileAsync(me, key, RawBody.FileName(http), content!, ct));
        }).RequireAction("jobs.manage").RequireRateLimiting(RateLimit);
        jobs.MapGet("/{key}/files/{id:guid}", async (string key, Guid id, Jobs j, ICurrentUser me, HttpContext http, CancellationToken ct) => Download(http, await j.FileAsync(me, key, id, ct))).RequireAction("jobs.files");
        jobs.MapPost("/zip", async (KeysBody b, Jobs j, ICurrentUser me, HttpContext http, CancellationToken ct) => Zip(http, await j.ZipAsync(me, b.Keys ?? [], ct))).RequireAction("jobs.files");
        jobs.MapPost("/{key}/assign", async (string key, AssignBody b, Jobs j, ICurrentUser me, CancellationToken ct) => Done(await j.AssignAsync(me, key, b, ct))).RequireAction("jobs.manage");
        jobs.MapPost("/{key}/retry", async (string key, Jobs j, ICurrentUser me, CancellationToken ct) => Done(await j.RetryAsync(me, key, ct))).RequireAction("jobs.manage");
        jobs.MapPost("/bulk-assign", async (BulkBody b, Jobs j, ICurrentUser me, CancellationToken ct) => Results.Ok(await j.BulkAssignAsync(me, b, ct))).RequireAction("jobs.manage");
        jobs.MapPost("/candidates", async (KeysBody b, Jobs j, ICurrentUser me, CancellationToken ct) => Results.Ok(await j.BulkCandidatesAsync(me, b.Keys ?? [], ct))).RequireAction("jobs.manage");
        jobs.MapPost("/{key}/ai", async (string key, Jobs j, ICurrentUser me, CancellationToken ct) => Done(await j.AskAiAsync(me, key, ct))).RequireAction("jobs.manage").RequireRateLimiting(RateLimit);
        jobs.MapPost("/{key}/check", async (string key, QcBody b, Jobs j, ICurrentUser me, CancellationToken ct) => Done(await j.CheckAsync(me, key, b, ct))).RequireAction("jobs.qc");
        jobs.MapPost("/{key}/threshold", async (string key, ThresholdBody b, Jobs j, ICurrentUser me, CancellationToken ct) => Done(await j.DecideThresholdAsync(me, key, b, ct))).RequireAction("jobs.manage");
        jobs.MapPost("/{key}/withdraw", async (string key, WithdrawBody b, Jobs j, ICurrentUser me, CancellationToken ct) => Done(await j.WithdrawAsync(me, key, b, ct))).RequireAction("jobs.manage");
        var own = endpoints.MapGroup("/assignments").RequireAction("registration.self");
        own.MapGet(string.Empty, async (Jobs j, ICurrentUser me, CancellationToken ct) => Results.Ok(await j.MineAsync(me, ct)));
        own.MapGet("/{key}/files/{id:guid}", async (string key, Guid id, Jobs j, ICurrentUser me, HttpContext http, CancellationToken ct) => Download(http, await j.MyFileAsync(me, key, id, ct)));
        own.MapPut("/{key}/result", async (string key, Jobs j, ICurrentUser me, HttpContext http, CancellationToken ct) =>
        {
            var (content, problem) = await RawBody.ReadAsync(http, Max, ct);
            return Done(problem ?? await j.AddResultAsync(me, key, RawBody.FileName(http), content!, ct));
        }).RequireRateLimiting(RateLimit);
        own.MapDelete("/{key}/result/{id:guid}", async (string key, Guid id, Jobs j, ICurrentUser me, CancellationToken ct) => Done(await j.RemoveResultAsync(me, key, id, ct) ? null : "not-found"));
        own.MapPost("/{key}/send", async (string key, SendBody b, Jobs j, ICurrentUser me, CancellationToken ct) => Done(await j.SendAsync(me, key, b, ct)));
        own.MapPost("/{key}/reject", async (string key, ReasonBody b, Jobs j, ICurrentUser me, CancellationToken ct) => Done(await j.RejectAsync(me, key, b, ct)));
        own.MapPost("/zip", async (KeysBody b, Jobs j, ICurrentUser me, HttpContext http, CancellationToken ct) => Zip(http, await j.MyZipAsync(me, b.Keys ?? [], ct)));
    }

    private static IResult Zip(HttpContext http, (byte[]? Content, string? Problem) zip) => zip.Problem is null ? Download(http, ("jobs.zip", zip.Content!)) : Done(zip.Problem);

    private static IResult Download(HttpContext http, (string FileName, byte[] Content)? file)
    {
        if (file is not { } f)
        {
            return Results.NotFound();
        }

        http.Response.Headers.CacheControl = "no-store";
        return Results.File(f.Content, "application/octet-stream", f.FileName);
    }

    private static IResult Done(string? problem) => problem is null ? Results.NoContent() : Results.Problem(
        statusCode: problem switch { "changed-elsewhere" => StatusCodes.Status409Conflict, _ => StatusCodes.Status400BadRequest },
        extensions: new Dictionary<string, object?> { ["code"] = problem });

    internal sealed record KeysBody(IReadOnlyList<string>? Keys);
}
