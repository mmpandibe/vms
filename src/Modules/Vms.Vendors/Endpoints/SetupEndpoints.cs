using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Vms.Contracts;
using Vms.Vendors.Application;

namespace Vms.Vendors.Endpoints;

/// <summary>Bank details, capacity and absences.</summary>
internal static class SetupEndpoints
{
    public static void Map(IEndpointRouteBuilder endpoints)
    {
        var bank = endpoints.MapGroup("/bank");
        bank.MapGet(string.Empty, async (BankDetails b, ICurrentUser me, CancellationToken ct) => Results.Ok(await b.MineAsync(me, ct))).RequireAction("registration.self");
        bank.MapPost(string.Empty, async (NewBank body, BankDetails b, ICurrentUser me, CancellationToken ct) =>
        {
            var (problem, errors) = await b.SaveAsync(me, body, ct);
            return errors is null ? Done(problem) : Results.ValidationProblem(errors.ToDictionary(e => e.Key, e => new[] { e.Value }));
        }).RequireAction("registration.self", recent: true);

        var own = endpoints.MapGroup("/capacity").RequireAction("registration.self");
        own.MapGet(string.Empty, async (OwnCapacity c, ICurrentUser me, CancellationToken ct) => Results.Ok(await c.ReadAsync(me, ct)));
        own.MapPut("/{code}", async (string code, OwnCapacityBody body, OwnCapacity c, ICurrentUser me, CancellationToken ct) => Done(await c.SetAsync(me, code, body, ct)));
        var absences = endpoints.MapGroup("/absences").RequireAction("registration.self");
        absences.MapPost(string.Empty, async (OwnAbsenceBody body, OwnCapacity c, ICurrentUser me, CancellationToken ct) => Done(await c.AddAsync(me, body, ct)));
        absences.MapDelete("/{id:guid}", async (Guid id, OwnCapacity c, ICurrentUser me, CancellationToken ct) => Done(await c.RemoveAsync(me, id, ct) ? null : "not-found"));

        var finance = endpoints.MapGroup("/finance/bank");
        finance.MapGet(string.Empty, async (BankDetails b, ICurrentUser me, CancellationToken ct) => Results.Ok(await b.ListAsync(me, ct))).RequireAction("finance.bank");
        finance.MapPost("/{id:guid}/decision", async (Guid id, BankDecision body, BankDetails b, ICurrentUser me, CancellationToken ct) => Done(await b.DecideAsync(me, id, body, ct))).RequireAction("finance.bank", recent: true);
        finance.MapPost("/{id:guid}/file", async (Guid id, BankDetails b, ICurrentUser me, HttpContext http, CancellationToken ct) =>
        {
            if (await b.PayeeFileAsync(me, id, ct) is not { } file)
            {
                return Results.NotFound();
            }

            http.Response.Headers.CacheControl = "no-store";
            return Results.File(file.Content, "application/octet-stream", file.FileName);
        }).RequireAction("finance.bank", recent: true);
    }

    private static IResult Done(string? problem) => problem is null ? Results.NoContent() : Results.Problem(
        statusCode: StatusCodes.Status400BadRequest,
        extensions: new Dictionary<string, object?> { ["code"] = problem });
}
