using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Vms.Contracts;
using Vms.Onboarding.Application;

namespace Vms.Onboarding.Endpoints;

internal static class OnboardingEndpoints
{
    private const string RateLimit = "upload";
    private const long MaxTest = (10 * 1024 * 1024) + 1;
    private const long MaxCorrections = (5 * 1024 * 1024) + 1;

    public static void Map(IEndpointRouteBuilder endpoints)
    {
        MapReviews(endpoints);
        MapContracts(endpoints);
        var assessments = endpoints.MapGroup("/assessments").RequireAction("registration.self");
        assessments.MapGet(string.Empty, async (Applications a, ICurrentUser me, CancellationToken ct) => Results.Ok(await a.MyAssessmentsAsync(me, ct)));
        assessments.MapGet("/{id:guid}/files/{kind}", async (Guid id, string kind, Applications a, ICurrentUser me, HttpContext http, CancellationToken ct) => Download(http, await a.MyFileAsync(me, id, kind, ct)));
        assessments.MapPut("/{id:guid}/result", async (Guid id, Applications a, ICurrentUser me, HttpContext http, CancellationToken ct) =>
        {
            var (content, problem) = await RawBody.ReadAsync(http, MaxTest, ct);
            return Done(problem ?? await a.UploadResultAsync(me, id, RawBody.FileName(http), content!, ct));
        }).RequireRateLimiting(RateLimit);
        assessments.MapPost("/{id:guid}/send", async (Guid id, Applications a, ICurrentUser me, CancellationToken ct) => Done(await a.SendResultAsync(me, id, ct)));
        var own = endpoints.MapGroup("/onboarding").RequireAction("registration.self");
        own.MapGet(string.Empty, async (Applications a, ICurrentUser me, CancellationToken ct) => Results.Ok(await a.StatusAsync(me, ct)));
        own.MapPost("/{id:guid}/withdraw", async (Guid id, Applications a, ICurrentUser me, CancellationToken ct) => await a.WithdrawAsync(me, id, ct) ? Results.NoContent() : Problem("not-found"));
        own.MapGet("/nda", async (Applications a, ICurrentUser me, CancellationToken ct) => await a.NdaAsync(me, ct) is { } nda ? Results.Ok(nda) : Results.NotFound());
        own.MapPost("/nda", async (Signature s, Applications a, ICurrentUser me, HttpContext http, CancellationToken ct) =>
            await a.SignAsync(me, s, http.Connection.RemoteIpAddress?.ToString(), ct) is { } p ? Problem(p) : Results.NoContent());
        own.MapGet("/nda/signed", async (Applications a, ICurrentUser me, HttpContext http, CancellationToken ct) =>
        {
            if (await a.SignedNdaAsync(me, ct) is not { } file)
            {
                return Results.NotFound();
            }

            http.Response.Headers.CacheControl = "no-store";
            return Results.File(file.Content, "application/octet-stream", file.FileName);
        });
    }

    private static void MapContracts(IEndpointRouteBuilder endpoints)
    {
        var own = endpoints.MapGroup("/contracts").RequireAction("registration.self");
        own.MapGet(string.Empty, async (Applications a, ICurrentUser me, HttpContext http, CancellationToken ct) =>
        {
            http.Response.Headers.CacheControl = "no-store";
            return Results.Ok(await a.MyContractsAsync(me, ct));
        });
        own.MapPost("/{id:guid}/sign", async (Guid id, ContractSignature s, Applications a, ICurrentUser me, HttpContext http, CancellationToken ct) => Done(await a.SignContractAsync(me, id, s, http.Connection.RemoteIpAddress?.ToString(), ct)));
        own.MapPost("/{id:guid}/return", async (Guid id, ContractReturn b, Applications a, ICurrentUser me, CancellationToken ct) => Done(await a.ReturnContractAsync(me, id, b, ct)));
        own.MapGet("/{id:guid}/file", async (Guid id, Applications a, ICurrentUser me, HttpContext http, CancellationToken ct) => Download(http, await a.MyContractFileAsync(me, id, ct)));
        var group = endpoints.MapGroup("/applications");
        group.MapPost("/{key}/contract", async (string key, ContractStep s, Applications a, ICurrentUser me, CancellationToken ct) => Done(await a.ContractStepAsync(me, key, s, ct))).RequireAction("applications.read");
        group.MapPut("/{key}/capacity", async (string key, CapacityBody b, Applications a, ICurrentUser me, CancellationToken ct) => Done(await a.SetCapacityAsync(me, key, b, ct))).RequireAction("applications.bu");
        var finance = endpoints.MapGroup("/finance/contracts").RequireAction("contracts.read");
        finance.MapGet(string.Empty, async (Applications a, ICurrentUser me, CancellationToken ct) => Results.Ok(await a.SignedContractsAsync(me, ct)));
        finance.MapGet("/{id:guid}/file", async (Guid id, Applications a, ICurrentUser me, HttpContext http, CancellationToken ct) => Download(http, await a.SignedContractFileAsync(me, id, ct)));
        var roster = endpoints.MapGroup("/roster");
        roster.MapPost("/search", async (RosterSearch q, Applications a, ICurrentUser me, CancellationToken ct) => Results.Ok(await a.RosterAsync(me, q, ct))).RequireAction("roster.read");
        roster.MapPost("/{key}/absences", async (string key, AbsenceBody b, Applications a, ICurrentUser me, CancellationToken ct) => Done(await a.AddAbsenceAsync(me, key, b, ct))).RequireAction("roster.absence");
        roster.MapDelete("/{key}/absences/{id:guid}", async (string key, Guid id, Applications a, ICurrentUser me, CancellationToken ct) => Done(await a.RemoveAbsenceAsync(me, key, id, ct))).RequireAction("roster.absence");
    }

    private static void MapReviews(IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/applications");
        group.MapPost("/search", async (ApplicationSearch q, Applications a, ICurrentUser me, CancellationToken ct) => Results.Ok(await a.SearchAsync(me, q, ct))).RequireAction("applications.read");
        group.MapPost("/export", async (ApplicationSearch q, Applications a, ICurrentUser me, HttpContext http, CancellationToken ct) =>
        {
            http.Response.Headers.CacheControl = "no-store";
            return Results.File(await a.ExportAsync(me, q, ct), "application/octet-stream", "applications.csv");
        }).RequireAction("applications.export");
        group.MapGet("/{key}", async (string key, Applications a, ICurrentUser me, CancellationToken ct) => await a.DetailAsync(me, key, ct) is { } detail ? Results.Ok(detail) : Results.NotFound()).RequireAction("applications.read");
        group.MapPost("/{key}/decision", async (string key, Decision d, Applications a, ICurrentUser me, CancellationToken ct) => Done(await a.DecideAsync(me, key, d, ct))).RequireAction("applications.read");
        group.MapPut("/{key}/priority", async (string key, PriorityBody b, Applications a, ICurrentUser me, CancellationToken ct) => await a.SetPriorityAsync(me, key, b.Priority, ct) ? Results.NoContent() : Problem("not-found")).RequireAction("applications.hr");
        group.MapPost("/{key}/notes", async (string key, TextBody b, Applications a, ICurrentUser me, CancellationToken ct) => await a.AddNoteAsync(me, key, b.Text, ct) ? Results.NoContent() : Problem("note")).RequireAction("applications.notes");
        group.MapPost("/{key}/allow-reopen", async (string key, TextBody b, Applications a, ICurrentUser me, CancellationToken ct) => Done(await a.AllowReopenAsync(me, key, b.Text, ct))).RequireAction("applications.allow-reopen");
        group.MapGet("/{key}/files/{kind}", async (string key, string kind, Applications a, ICurrentUser me, HttpContext http, CancellationToken ct) =>
        {
            if (await a.FileAsync(me, key, kind, ct) is not { } file)
            {
                return Results.NotFound();
            }

            http.Response.Headers.CacheControl = "no-store";
            return Results.File(file.Content, "application/octet-stream", file.FileName);
        }).RequireAction("applications.read");
        group.MapPost("/{key}/test", async (string key, TestBody b, Applications a, ICurrentUser me, CancellationToken ct) => Done(await a.ChangeTestAsync(me, key, b.TestFileId, b.DueOn, ct))).RequireAction("applications.bu");
        group.MapPut("/{key}/corrections", async (string key, Applications a, ICurrentUser me, HttpContext http, CancellationToken ct) =>
        {
            var (content, problem) = await RawBody.ReadAsync(http, MaxCorrections, ct);
            return Done(problem ?? await a.AddCorrectionsAsync(me, key, RawBody.FileName(http), content!, ct));
        }).RequireAction("applications.bu").RequireRateLimiting(RateLimit);
        group.MapPost("/{key}/ai/{purpose}", async (string key, string purpose, Applications a, ICurrentUser me, CancellationToken ct) => Done(await a.AskAiAsync(me, key, purpose, ct))).RequireAction("applications.read").RequireRateLimiting(RateLimit);
        group.MapPut("/{key}/ai/{purpose}", async (string key, string purpose, UsefulBody b, Applications a, ICurrentUser me, CancellationToken ct) => Done(await a.JudgeAiAsync(me, key, purpose, b.Useful, ct))).RequireAction("applications.read");
        var tests = endpoints.MapGroup("/tests").RequireAction("tests.manage");
        tests.MapGet(string.Empty, async (Applications a, ICurrentUser me, CancellationToken ct) => Results.Ok(await a.TestsAsync(me, ct)));
        tests.MapPut(string.Empty, async (string? name, string? service, Guid? unit, Applications a, ICurrentUser me, HttpContext http, CancellationToken ct) =>
        {
            var (content, problem) = await RawBody.ReadAsync(http, MaxTest, ct);
            return Done(problem ?? await a.AddTestAsync(me, name, service, unit ?? Guid.Empty, RawBody.FileName(http), content!, ct));
        }).RequireRateLimiting(RateLimit);
        tests.MapPost("/{id:guid}/retire", async (Guid id, Applications a, ICurrentUser me, CancellationToken ct) => await a.RetireTestAsync(me, id, ct) ? Results.NoContent() : Problem("not-found"));
        tests.MapGet("/{id:guid}/file", async (Guid id, Applications a, ICurrentUser me, HttpContext http, CancellationToken ct) => Download(http, await a.TestAsync(me, id, ct)));
        var reopen = endpoints.MapGroup("/reopen");
        reopen.MapGet(string.Empty, async (Applications a, ICurrentUser me, CancellationToken ct) => Results.Ok(await a.ReopenableAsync(me, ct))).RequireAction("applications.reopen");
        reopen.MapPost("/{id:guid}", async (Guid id, Applications a, ICurrentUser me, CancellationToken ct) => Done(await a.ReopenAsync(me, id, ct))).RequireAction("applications.reopen", recent: true);
        var services = endpoints.MapGroup("/services");
        services.MapGet(string.Empty, async (Applications a, CancellationToken ct) => Results.Ok(await a.ServiceUnitsAsync(ct))).RequireAction("services.map");
        services.MapPut("/{code}", async (string code, UnitBody b, Applications a, ICurrentUser me, CancellationToken ct) => await a.SetServiceUnitAsync(me, code, b.UnitId, ct) ? Results.NoContent() : Problem("not-found")).RequireAction("services.map");
    }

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
        statusCode: problem switch { "changed-elsewhere" => StatusCodes.Status409Conflict, "not-allowed" => StatusCodes.Status403Forbidden, _ => StatusCodes.Status400BadRequest },
        extensions: new Dictionary<string, object?> { ["code"] = problem });

    private static IResult Problem(string code) => Results.Problem(statusCode: StatusCodes.Status400BadRequest, extensions: new Dictionary<string, object?> { ["code"] = code });

    internal sealed record PriorityBody(string? Priority);

    internal sealed record TextBody(string? Text);

    internal sealed record TestBody(Guid? TestFileId, DateOnly? DueOn);

    internal sealed record UsefulBody(bool Useful);

    internal sealed record UnitBody(Guid? UnitId);
}
