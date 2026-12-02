using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Vms.Audit.Application;
using Vms.Contracts;

namespace Vms.Audit.Endpoints;

internal static class AuditEndpoints
{
    public static void Map(IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/audit");
        group.MapPost("/search", async (AuditQuery q, AuditReader reader, ICurrentUser user, CancellationToken ct) => Results.Ok(await reader.ReadAsync(user.UserId, q, ct))).RequireAction("audit.read");
        group.MapPost("/check", async (IAuditLog audit, CancellationToken ct) => Results.Ok(await audit.CheckAsync(ct))).RequireAction("audit.check");
    }
}
