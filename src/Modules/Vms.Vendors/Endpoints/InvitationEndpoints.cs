using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Vms.Contracts;
using Vms.Vendors.Application;

namespace Vms.Vendors.Endpoints;

internal static class InvitationEndpoints
{
    public static void Map(IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/invitations");
        group.MapGet(string.Empty, async (Invitations i, ICurrentUser me, CancellationToken ct) => Results.Ok(await i.ListAsync(me, ct))).RequireAction("invitations.send");
        group.MapPost(string.Empty, async (NewInvitation n, Invitations i, ICurrentUser me, CancellationToken ct) =>
            await i.CreateAsync(me, n, ct) is { } errors ? Results.ValidationProblem(errors.ToDictionary()) : Results.NoContent()).RequireAction("invitations.send");
        group.MapPost("/{id:guid}/cancel", async (Guid id, Invitations i, ICurrentUser me, CancellationToken ct) => await i.CancelAsync(me, id, ct) ? Results.NoContent() : Problem("not-found")).RequireAction("invitations.send");
        group.MapPost("/{id:guid}/resend", async (Guid id, Invitations i, ICurrentUser me, CancellationToken ct) => await i.ResendAsync(me, id, ct) ? Results.NoContent() : Problem("not-found")).RequireAction("invitations.send");

        // The link itself is the proof. The same limit as for signing in slows down guessing.
        var open = group.MapGroup("/answer").AllowAnonymous().RequireRateLimiting("auth");
        open.MapPost("/open", async (Link l, Invitations i, CancellationToken ct) => await i.OpenLinkAsync(l.Id, l.Key, ct) is { } view ? Results.Ok(view) : Problem("link"));
        open.MapPost("/accept", async (Link l, Invitations i, CancellationToken ct) => await i.AnswerAsync(l.Id, l.Key, true, ct) ? Results.NoContent() : Problem("link"));
        open.MapPost("/decline", async (Link l, Invitations i, CancellationToken ct) => await i.AnswerAsync(l.Id, l.Key, false, ct) ? Results.NoContent() : Problem("link"));
    }

    private static IResult Problem(string code) => Results.Problem(statusCode: StatusCodes.Status400BadRequest, extensions: new Dictionary<string, object?> { ["code"] = code });

    internal sealed record Link(Guid Id, string? Key);
}
