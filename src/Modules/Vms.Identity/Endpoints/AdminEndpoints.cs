using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Vms.Contracts;
using Vms.Identity.Application;

namespace Vms.Identity.Endpoints;

internal static class AdminEndpoints
{
    public static void Map(IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/admin");
        group.MapPost("/users/search", async (UserSearch q, UserAdmin admin, ICurrentUser me, CancellationToken ct) => Results.Ok(await admin.SearchAsync(me.UserId, q, ct))).RequireAction("users.read");
        group.MapGet("/users/{id:guid}", async (Guid id, UserAdmin admin, ICurrentUser me, CancellationToken ct) =>
            await admin.DetailAsync(me.UserId, id, ct) is { } detail ? Results.Ok(detail) : Results.NotFound()).RequireAction("users.read");
        group.MapGet("/lists", async (UserAdmin admin, CancellationToken ct) => Results.Ok(await admin.ListsAsync(ct))).RequireAction("users.read");
        group.MapPost("/users", async (NewStaff n, UserAdmin admin, ICurrentUser me, CancellationToken ct) => Done(await admin.CreateAsync(me.UserId, n, ct))).RequireAction("users.manage", recent: true);
        group.MapPost("/users/{id:guid}/roles", async (Guid id, RoleBody r, UserAdmin admin, ICurrentUser me, CancellationToken ct) => Done(await admin.RequestRoleAsync(me.UserId, id, r.Role, r.BusinessUnitId, ct))).RequireAction("roles.request", recent: true);
        group.MapDelete("/user-roles/{id:guid}", async (Guid id, UserAdmin admin, ICurrentUser me, CancellationToken ct) => Done(await admin.EndRoleAsync(me.UserId, id, ct))).RequireAction("users.manage", recent: true);
        group.MapPost("/users/{id:guid}/invite", async (Guid id, UserAdmin admin, ICurrentUser me, CancellationToken ct) => Done(await admin.InviteAgainAsync(me.UserId, id, ct))).RequireAction("users.manage", recent: true);
        group.MapPost("/users/{id:guid}/suspend", async (Guid id, UserAdmin admin, ICurrentUser me, CancellationToken ct) => Done(await admin.SetStateAsync(me.UserId, id, true, ct))).RequireAction("users.manage", recent: true);
        group.MapPost("/users/{id:guid}/reactivate", async (Guid id, UserAdmin admin, ICurrentUser me, CancellationToken ct) => Done(await admin.SetStateAsync(me.UserId, id, false, ct))).RequireAction("users.manage", recent: true);
        group.MapPost("/units", async (UnitBody u, UserAdmin admin, ICurrentUser me, CancellationToken ct) => await admin.AddUnitAsync(me.UserId, u.Name, ct) ? Results.NoContent() : Answers.Problem(400, "unit")).RequireAction("users.manage", recent: true);
        group.MapGet("/role-requests", async (UserAdmin admin, ICurrentUser me, CancellationToken ct) => Results.Ok(await admin.OpenRequestsAsync(me.UserId, ct))).RequireAction("roles.approve");
        group.MapPost("/role-requests/{id:guid}/approve", async (Guid id, UserAdmin admin, ICurrentUser me, CancellationToken ct) => Done(await admin.DecideAsync(me.UserId, id, true, ct))).RequireAction("roles.approve", recent: true);
        group.MapPost("/role-requests/{id:guid}/refuse", async (Guid id, UserAdmin admin, ICurrentUser me, CancellationToken ct) => Done(await admin.DecideAsync(me.UserId, id, false, ct))).RequireAction("roles.approve", recent: true);
    }

    private static IResult Done(string? problem) => problem is null ? Results.NoContent() : Answers.Problem(400, problem);

    internal sealed record RoleBody(string? Role, Guid? BusinessUnitId);

    internal sealed record UnitBody(string? Name);
}
