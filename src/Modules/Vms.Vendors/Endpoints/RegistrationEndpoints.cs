using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Vms.Contracts;
using Vms.Vendors.Application;

namespace Vms.Vendors.Endpoints;

internal static class RegistrationEndpoints
{
    public const string RateLimit = "upload";
    private const long MaxBody = (10 * 1024 * 1024) + 1;
    private const long MaxPicture = (2 * 1024 * 1024) + 1;

    public static void Map(IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/registration").RequireAction("registration.self");

        // After sending, only the state can be read.
        var open = group.MapGroup(string.Empty).AddEndpointFilter(async (context, next) =>
        {
            var services = context.HttpContext.RequestServices;
            return await services.GetRequiredService<Registration>().IsSubmittedAsync(services.GetRequiredService<ICurrentUser>(), context.HttpContext.RequestAborted) ? Problem("already-sent") : await next(context);
        });
        group.MapGet(string.Empty, async (Registration r, ICurrentUser me, CancellationToken ct) => Results.Ok(await r.ViewAsync(me, ct)));
        open.MapPut("/answers", async (AnswerBody b, Registration r, ICurrentUser me, CancellationToken ct) => Done(await r.AnswerAsync(me, b.Version, b.Answers ?? new Dictionary<string, string>(), ct)));
        open.MapPut("/tax", async (TaxChange b, Registration r, ICurrentUser me, CancellationToken ct) => Done(await r.SaveTaxAsync(me, b, ct)));
        open.MapPut("/pictures/{kind}", async (string kind, Registration r, ICurrentUser me, HttpContext http, CancellationToken ct) =>
        {
            var (content, problem) = await RawBody.ReadAsync(http, MaxPicture, ct);
            return problem is not null ? Problem(problem == "file-too-large" ? "picture-too-large" : problem) : await r.SavePictureAsync(me, kind, RawBody.FileName(http), content, ct) is { } p ? Problem(p) : Results.NoContent();
        }).RequireRateLimiting(RateLimit);
        open.MapDelete("/pictures/{kind}", async (string kind, Registration r, ICurrentUser me, CancellationToken ct) => await r.SavePictureAsync(me, kind, string.Empty, null, ct) is { } p ? Problem(p) : Results.NoContent());
        open.MapPost("/submit", async (SubmitBody b, Registration r, ICurrentUser me, CancellationToken ct) =>
        {
            var result = await r.SubmitAsync(me, b.Version, b.Declared, ct);
            return result.Errors is { } e ? Results.ValidationProblem(e.ToDictionary()) : result.Problem is { } p ? Problem(p, p == "changed-elsewhere" ? StatusCodes.Status409Conflict : StatusCodes.Status400BadRequest) : Results.Ok(new { result.Held });
        });
        open.MapPut("/resume", UploadAsync).RequireRateLimiting(RateLimit);
        group.MapGet("/resume", async (Registration r, ICurrentUser me, HttpContext http, CancellationToken ct) =>
        {
            if (await r.DownloadAsync(me, ct) is not { } file)
            {
                return Results.NotFound();
            }

            http.Response.Headers.CacheControl = "no-store";
            return Results.File(file.Content, "application/octet-stream", file.FileName);
        });
        open.MapDelete("/resume", async (Registration r, ICurrentUser me, CancellationToken ct) =>
        {
            await r.RemoveResumeAsync(me, ct);
            return Results.NoContent();
        });
        open.MapPost("/reading", async (Registration r, ICurrentUser me, CancellationToken ct) => await r.ReadAsync(me, ct) is { } p ? Problem(p) : Results.Accepted()).RequireRateLimiting(RateLimit);
        open.MapDelete("/reading", async (Registration r, ICurrentUser me, CancellationToken ct) =>
        {
            await r.StopAsync(me, ct);
            return Results.NoContent();
        });
        open.MapPut("/fields", async (SaveBody b, Registration r, ICurrentUser me, CancellationToken ct) => Done(await r.SaveAsync(me, b.Version, b.Fields ?? [], ct)));
        open.MapPost("/reviewed", async (SaveBody b, Registration r, ICurrentUser me, CancellationToken ct) => Done(await r.FinishReviewAsync(me, b.Version, ct)));
    }

    private static async Task<IResult> UploadAsync(Registration registration, ICurrentUser me, HttpContext http, CancellationToken ct)
    {
        var (content, problem) = await RawBody.ReadAsync(http, MaxBody, ct);
        return problem is not null ? Problem(problem) : await registration.UploadAsync(me, RawBody.FileName(http), content!, ct) is { } p ? Problem(p) : Results.NoContent();
    }

    private static IResult Done(SaveResult r) =>
        r.Errors is { } errors ? Results.ValidationProblem(errors.ToDictionary())
        : r.Problem is { } p ? Problem(p, p == "changed-elsewhere" ? StatusCodes.Status409Conflict : StatusCodes.Status400BadRequest)
        : Results.NoContent();

    private static IResult Problem(string code, int status = StatusCodes.Status400BadRequest) => Results.Problem(statusCode: status, extensions: new Dictionary<string, object?> { ["code"] = code });

    internal sealed record AnswerBody(string? Version, IReadOnlyDictionary<string, string>? Answers);

    internal sealed record SubmitBody(string? Version, bool Declared);

    internal sealed record SaveBody(string? Version, IReadOnlyList<FieldChange>? Fields);
}
