using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Vms.Contracts;
using Vms.Integration.Application;
using Vms.Integration.Data;

namespace Vms.Integration.Endpoints;

internal static class IntegrationEndpoints
{
    public const string RateLimit = "external";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { NumberHandling = JsonNumberHandling.Strict };

    public static void Map(IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/integration");
        group.MapGet("/clients", async (Clients c, ICurrentUser me, CancellationToken ct) => Results.Ok(await c.ListAsync(me, ct))).RequireAction("integration.manage");
        group.MapPost("/clients", async (ClientBody b, Clients c, ICurrentUser me, HttpContext http, CancellationToken ct) =>
        {
            var (made, errors) = await c.AddAsync(me, b, ct);
            http.Response.Headers.CacheControl = "no-store";
            return errors is null ? Results.Ok(made) : Wrong(errors);
        }).RequireAction("integration.manage", recent: true);
        group.MapPut("/clients/{id:guid}", async (Guid id, ClientBody b, Clients c, ICurrentUser me, CancellationToken ct) =>
        {
            var (problem, errors) = await c.ChangeAsync(me, id, b, ct);
            return errors is null ? Done(problem) : Wrong(errors);
        }).RequireAction("integration.manage", recent: true);
        group.MapPost("/clients/{id:guid}/secret", async (Guid id, Clients c, ICurrentUser me, HttpContext http, CancellationToken ct) =>
        {
            http.Response.Headers.CacheControl = "no-store";
            return await c.RenewAsync(me, id, ct) is { } secret ? Results.Ok(new { secret }) : Done("not-found");
        }).RequireAction("integration.manage", recent: true);
        group.MapPost("/clients/{id:guid}/vendors", async (Guid id, PartnerBody b, Clients c, ICurrentUser me, CancellationToken ct) => Done(await c.AddVendorAsync(me, id, b, ct))).RequireAction("integration.manage");
        group.MapDelete("/clients/{id:guid}/vendors/{scopeId:guid}", async (Guid id, Guid scopeId, Clients c, ICurrentUser me, CancellationToken ct) => Done(await c.RemoveVendorAsync(me, id, scopeId, ct) ? null : "not-found")).RequireAction("integration.manage");
        group.MapPost("/calls/search", async (CallSearch q, Clients c, CancellationToken ct) => Results.Ok(await c.CallsAsync(q, ct))).RequireAction("integration.manage");
        group.MapGet("/calls/{id:guid}/body", async (Guid id, Clients c, ICurrentUser me, CancellationToken ct) => await c.BodyAsync(me, id, ct) is { } body ? Results.Ok(new { body }) : Results.NotFound()).RequireAction("integration.manage");
        group.MapPost("/events/{id:guid}/resend", async (Guid id, Clients c, ICurrentUser me, CancellationToken ct) => Done(await c.ResendAsync(me, id, ct) ? null : "not-found")).RequireAction("integration.manage");
    }

    /// <summary>For other systems. They sign each call and have no session, so these addresses are open and check the signature.</summary>
    public static void MapExternal(IEndpointRouteBuilder endpoints)
    {
        var jobs = endpoints.MapGroup("/ext/v1/jobs").AllowAnonymous().RequireRateLimiting(RateLimit);
        jobs.MapPost(string.Empty, (HttpContext http, ExternalCalls calls, IJobGateway gateway, IJobSetup setup, ICodeLists lists, IntegrationDbContext db, CancellationToken ct) =>
            calls.RunAsync(http, "job.create", null, false, call => CreateAsync(call, gateway, setup, lists, db, ct), ct));
        jobs.MapGet("/{externalId}", (string externalId, HttpContext http, ExternalCalls calls, IJobGateway gateway, IntegrationDbContext db, CancellationToken ct) =>
            calls.RunAsync(http, "job.read", externalId, false, call => ReadAsync(call, externalId, gateway, db, ct), ct));
        jobs.MapPost("/{externalId}/files", (string externalId, bool? last, HttpContext http, ExternalCalls calls, IJobGateway gateway, CancellationToken ct) =>
            calls.RunAsync(http, "job.files", externalId, true, async call => Of(await gateway.AddFileAsync(call.ClientId, externalId, RawBody.FileName(http), call.Body, last ?? true, ct)), ct));
        jobs.MapPut("/{externalId}/allocation", (string externalId, HttpContext http, ExternalCalls calls, IJobGateway gateway, IntegrationDbContext db, CancellationToken ct) =>
            calls.RunAsync(
                http,
                "job.allocation",
                externalId,
                false,
                async call =>
                {
                    if (Read<AllocationIn>(call.Body) is not { VendorCode: { } code })
                    {
                        return Bad("json");
                    }

                    var vendor = await db.Vendors.AsNoTracking().Where(v => v.ClientId == call.ClientId && v.PartnerCode == code).Select(v => (Guid?)v.VendorId).SingleOrDefaultAsync(ct);
                    return vendor is { } id ? Of(await gateway.AllocatedAsync(call.ClientId, externalId, id, ct)) : Bad("vendor-unknown");
                },
                ct));
        jobs.MapPost("/{externalId}/completion", (string externalId, HttpContext http, ExternalCalls calls, IJobGateway gateway, CancellationToken ct) =>
            calls.RunAsync(http, "job.completion", externalId, false, async call => Of(await gateway.CompletedAsync(call.ClientId, externalId, ct)), ct));
        jobs.MapPost("/{externalId}/withdrawal", (string externalId, HttpContext http, ExternalCalls calls, IJobGateway gateway, CancellationToken ct) =>
            calls.RunAsync(
                http,
                "job.withdrawal",
                externalId,
                false,
                async call => Read<WithdrawalIn>(call.Body)?.Reason?.Trim() is { Length: >= 3 and <= 1000 } reason ? Of(await gateway.WithdrawnAsync(call.ClientId, externalId, reason, ct)) : Bad("reason"),
                ct));
    }

    private static async Task<ExternalAnswer> CreateAsync(ExternalCall call, IJobGateway gateway, IJobSetup setup, ICodeLists lists, IntegrationDbContext db, CancellationToken ct)
    {
        if (Read<JobIn>(call.Body) is not { } j)
        {
            return Bad("json");
        }

        if (!Clients.IsExternalId(j.ExternalId))
        {
            return Bad("external-id");
        }

        // A title of another customer looks the same as one that does not exist.
        var title = j.CustomerCode is { } customer && j.TitleCode is { } code ? await setup.TitleByCodeAsync(customer, code, ct) : null;
        if (title is null || !await db.Customers.AnyAsync(c => c.ClientId == call.ClientId && c.CustomerId == title.CustomerId, ct))
        {
            return Bad("title-unknown");
        }

        var known = lists.Get("services").Any(s => s.Code == j.Service);
        if (!known && call.UnknownService != "manual")
        {
            return Bad("service-unknown");
        }

        if (j.DueDate is not { } due || j.Amount is not { } amount || j.Unit is not { } unit || j.ArticleId is not { } article || j.Allocation is not (null or "vms" or "partner"))
        {
            return Bad("missing");
        }

        var (key, problem) = await gateway.CreateAsync(new ExternalJob(call.ClientId, j.ExternalId!, title.Id, known ? j.Service! : "OTHER", known, article, j.Complexity, amount, unit, due, j.Priority ?? "Medium", j.Allocation == "partner"), ct);
        return problem is null ? new ExternalAnswer(StatusCodes.Status201Created, new { externalId = j.ExternalId, key, state = "Received" })
            : ExternalAnswer.Problem(problem is "external-id-used" or "article-used" ? StatusCodes.Status409Conflict : StatusCodes.Status400BadRequest, problem);
    }

    private static async Task<ExternalAnswer> ReadAsync(ExternalCall call, string externalId, IJobGateway gateway, IntegrationDbContext db, CancellationToken ct)
    {
        if (await gateway.FindAsync(call.ClientId, externalId, ct) is not { } found)
        {
            return ExternalAnswer.Problem(StatusCodes.Status404NotFound, "not-found");
        }

        var vendor = found.VendorId is { } v ? await db.Vendors.AsNoTracking().Where(p => p.ClientId == call.ClientId && p.VendorId == v).Select(p => p.PartnerCode).SingleOrDefaultAsync(ct) : null;
        return ExternalAnswer.Ok(new { externalId, key = found.Key, state = found.State, vendorCode = vendor, dueDate = found.Due, changedAt = DateTime.SpecifyKind(found.ChangedAt, DateTimeKind.Utc) });
    }

    private static ExternalAnswer Of(string? problem) => problem switch
    {
        null => ExternalAnswer.Ok(new { status = "ok" }),
        "not-found" => ExternalAnswer.Problem(StatusCodes.Status404NotFound, problem),
        "job-state" => ExternalAnswer.Problem(StatusCodes.Status409Conflict, problem),
        _ => Bad(problem),
    };

    private static ExternalAnswer Bad(string code) => ExternalAnswer.Problem(StatusCodes.Status400BadRequest, code);

    private static T? Read<T>(byte[] body)
        where T : class
    {
        try
        {
            return JsonSerializer.Deserialize<T>(body, Json);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static IResult Wrong(IReadOnlyDictionary<string, string> errors) => Results.ValidationProblem(errors.ToDictionary(e => e.Key, e => new[] { e.Value }));

    private static IResult Done(string? problem) => problem is null ? Results.NoContent() : Results.Problem(
        statusCode: problem == "changed-elsewhere" ? StatusCodes.Status409Conflict : StatusCodes.Status400BadRequest,
        extensions: new Dictionary<string, object?> { ["code"] = problem });

    internal sealed record JobIn(string? ExternalId, string? CustomerCode, string? TitleCode, string? ArticleId, string? Service, int? Complexity, decimal? Amount, string? Unit, DateOnly? DueDate, string? Priority, string? Allocation);

    internal sealed record AllocationIn(string? VendorCode);

    internal sealed record WithdrawalIn(string? Reason);
}
