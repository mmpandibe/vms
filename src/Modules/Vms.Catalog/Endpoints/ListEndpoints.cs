using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Vms.Catalog.Application;
using Vms.Contracts;

namespace Vms.Catalog.Endpoints;

internal static class ListEndpoints
{
    public static void Map(IEndpointRouteBuilder endpoints)
    {
        var lists = endpoints.MapGroup("/lists").RequireAction("lists.manage");
        lists.MapGet(string.Empty, async (ListAdmin a, CancellationToken ct) => Results.Ok(await a.ListsAsync(ct)));
        lists.MapPost("/{code}", async (string code, NewItem n, ListAdmin a, ICurrentUser me, CancellationToken ct) => Done(await a.AddAsync(me, code, n, ct)));
        lists.MapPut("/{code}", async (string code, ItemChange c, ListAdmin a, ICurrentUser me, CancellationToken ct) => Done(await a.ChangeAsync(me, code, c, ct)));
        lists.MapPut("/{code}/units", async (string code, ServiceUnits u, ListAdmin a, ICurrentUser me, CancellationToken ct) => Done(await a.SetUnitsAsync(me, code, u, ct)));
        var days = endpoints.MapGroup("/holidays").RequireAction("lists.manage");
        days.MapPost(string.Empty, async (NewHoliday n, ListAdmin a, ICurrentUser me, CancellationToken ct) => Done(await a.AddHolidayAsync(me, n, ct)));
        days.MapDelete("/{id:guid}", async (Guid id, ListAdmin a, ICurrentUser me, CancellationToken ct) => Done(await a.RemoveHolidayAsync(me, id, ct) ? null : "not-found"));
    }

    private static IResult Done(string? problem) => problem is null ? Results.NoContent() : Results.Problem(
        statusCode: StatusCodes.Status400BadRequest,
        extensions: new Dictionary<string, object?> { ["code"] = problem });
}
