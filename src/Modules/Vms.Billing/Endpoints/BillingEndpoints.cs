using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Vms.Billing.Application;
using Vms.Contracts;

namespace Vms.Billing.Endpoints;

internal static class BillingEndpoints
{
    public static void Map(IEndpointRouteBuilder endpoints)
    {
        var staff = endpoints.MapGroup("/invoices");
        staff.MapPost("/search", async (InvoiceSearch q, Invoices i, ICurrentUser me, CancellationToken ct) => Results.Ok(await i.SearchAsync(me, q, ct))).RequireAction("invoices.read");
        staff.MapPost("/prepare", async (PrepareBody b, Invoices i, ICurrentUser me, CancellationToken ct) => Results.Ok(new { made = await i.PrepareAsync(me, b.Running, ct) })).RequireAction("invoices.check");
        staff.MapGet("/{key}", async (string key, Invoices i, ICurrentUser me, CancellationToken ct) => Found(await i.ReadAsync(me, key, ct))).RequireAction("invoices.read");
        staff.MapPut("/{key}/lines/{id:guid}", async (string key, Guid id, UnitsBody b, Invoices i, ICurrentUser me, CancellationToken ct) => Done(await i.SetUnitsAsync(me, key, id, b, ct))).RequireAction("invoices.check");
        staff.MapPut("/{key}/rate", async (string key, RateBody b, Invoices i, ICurrentUser me, CancellationToken ct) => Done(await i.SetRateAsync(me, key, b, ct))).RequireAction("invoices.rate");
        staff.MapPost("/{key}/approve", async (string key, VersionBody b, Invoices i, ICurrentUser me, CancellationToken ct) => Done(await i.ApproveAsync(me, key, b.Version, ct))).RequireAction("invoices.check");
        staff.MapPost("/{key}/finance", async (string key, InvoiceDecision d, Invoices i, ICurrentUser me, CancellationToken ct) => Done(await i.FinanceAsync(me, key, d, ct))).RequireAction("invoices.finance", recent: true);
        staff.MapPost("/{key}/paid", async (string key, PaymentBody b, Invoices i, ICurrentUser me, CancellationToken ct) => Done(await i.PayAsync(me, key, b, ct))).RequireAction("invoices.finance", recent: true);
        staff.MapPost("/{key}/ai", async (string key, Invoices i, ICurrentUser me, CancellationToken ct) => Done(await i.AskAiAsync(me, key, ct))).RequireAction("invoices.read").RequireRateLimiting("upload");
        staff.MapPut("/{key}/ai", async (string key, UsefulBody b, Invoices i, ICurrentUser me, CancellationToken ct) => Done(await i.JudgeAiAsync(me, key, b.Useful, ct))).RequireAction("invoices.read");
        var own = endpoints.MapGroup("/my-invoices").RequireAction("registration.self");
        own.MapGet(string.Empty, async (Invoices i, ICurrentUser me, CancellationToken ct) => Results.Ok(await i.MineAsync(me, ct)));
        own.MapGet("/{key}", async (string key, Invoices i, ICurrentUser me, CancellationToken ct) => Found(await i.ReadMineAsync(me, key, ct)));
        own.MapPost("/{key}/answer", async (string key, InvoiceDecision d, Invoices i, ICurrentUser me, CancellationToken ct) => Done(await i.AnswerAsync(me, key, d, ct)));
    }

    private static IResult Found(object? found) => found is null ? Results.NotFound() : Results.Ok(found);

    private static IResult Done(string? problem) => problem is null ? Results.NoContent() : Results.Problem(
        statusCode: problem == "changed-elsewhere" ? StatusCodes.Status409Conflict : StatusCodes.Status400BadRequest,
        extensions: new Dictionary<string, object?> { ["code"] = problem });

    internal sealed record VersionBody(string? Version);

    internal sealed record UsefulBody(bool Useful);
}
