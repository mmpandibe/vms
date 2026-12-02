using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Vms.Catalog.Application;
using Vms.Contracts;

namespace Vms.Catalog.Endpoints;

internal static class SetupEndpoints
{
    public static void Map(IEndpointRouteBuilder endpoints)
    {
        var customers = endpoints.MapGroup("/customers");
        customers.MapGet(string.Empty, async (Setup s, ICurrentUser me, CancellationToken ct) => Results.Ok(await s.CustomersAsync(me, ct))).RequireAction("setup.read");
        customers.MapPost(string.Empty, async (NewCustomer n, Setup s, ICurrentUser me, CancellationToken ct) =>
        {
            var (id, errors) = await s.AddCustomerAsync(me, n, ct);
            return errors is null ? Results.Ok(new { id }) : Wrong(errors);
        }).RequireAction("setup.customers");
        customers.MapGet("/{id:guid}", async (Guid id, Setup s, ICurrentUser me, CancellationToken ct) => await s.CustomerAsync(me, id, ct) is { } found ? Results.Ok(found) : Results.NotFound()).RequireAction("setup.read");
        customers.MapPut("/{id:guid}", async (Guid id, CustomerChange c, Setup s, ICurrentUser me, CancellationToken ct) => Done(await s.ChangeCustomerAsync(me, id, c, ct))).RequireAction("setup.customers");
        customers.MapPost("/{id:guid}/vendors", async (Guid id, ScopeBody b, Setup s, ICurrentUser me, CancellationToken ct) => Done(await s.AddVendorAsync(me, id, b, ct))).RequireAction("setup.customers");
        customers.MapDelete("/{id:guid}/vendors/{scopeId:guid}", async (Guid id, Guid scopeId, Setup s, ICurrentUser me, CancellationToken ct) => Done(await s.RemoveVendorAsync(me, id, scopeId, ct))).RequireAction("setup.customers");
        customers.MapPost("/{id:guid}/titles", async (Guid id, TitleBody b, Setup s, ICurrentUser me, CancellationToken ct) =>
        {
            var (title, errors, problem) = await s.AddTitleAsync(me, id, b, ct);
            return problem is not null ? Done(problem) : errors is null ? Results.Ok(new { id = title }) : Wrong(errors);
        }).RequireAction("setup.customers");
        customers.MapPut("/{id:guid}/upload-rules/{code}", async (Guid id, string code, UploadBody b, Setup s, ICurrentUser me, CancellationToken ct) => Done(await s.SaveUploadRuleAsync(me, code, id, b, ct))).RequireAction("setup.customers");
        customers.MapDelete("/{id:guid}/upload-rules/{code}", async (Guid id, string code, Setup s, ICurrentUser me, CancellationToken ct) => Done(await s.SaveUploadRuleAsync(me, code, id, null, ct))).RequireAction("setup.customers");
        var titles = endpoints.MapGroup("/titles");
        titles.MapGet("/{id:guid}", async (Guid id, Setup s, ICurrentUser me, CancellationToken ct) => await s.TitleAsync(me, id, ct) is { } found ? Results.Ok(found) : Results.NotFound()).RequireAction("setup.read");
        titles.MapPut("/{id:guid}", async (Guid id, TitleBody b, Setup s, ICurrentUser me, CancellationToken ct) =>
        {
            var (problem, errors) = await s.ChangeTitleAsync(me, id, b, ct);
            return errors is null ? Done(problem) : Wrong(errors);
        }).RequireAction("setup.titles");
        titles.MapPut("/{id:guid}/rules/{code}", async (Guid id, string code, RuleBody b, Setup s, ICurrentUser me, CancellationToken ct) => Done(await s.SaveRuleAsync(me, id, code, b, ct))).RequireAction("setup.titles");
        var uploads = endpoints.MapGroup("/upload-rules");
        uploads.MapGet(string.Empty, async (Setup s, CancellationToken ct) => Results.Ok(await s.UploadRulesAsync(ct))).RequireAction("setup.read");
        uploads.MapPut("/{code}", async (string code, UploadBody b, Setup s, ICurrentUser me, CancellationToken ct) => Done(await s.SaveUploadRuleAsync(me, code, null, b, ct))).RequireAction("setup.customers");
    }

    private static IResult Wrong(IReadOnlyDictionary<string, string> errors) => Results.ValidationProblem(errors.ToDictionary(e => e.Key, e => new[] { e.Value }));

    private static IResult Done(string? problem) => problem is null ? Results.NoContent() : Results.Problem(
        statusCode: problem switch { "changed-elsewhere" => StatusCodes.Status409Conflict, "not-allowed" => StatusCodes.Status403Forbidden, _ => StatusCodes.Status400BadRequest },
        extensions: new Dictionary<string, object?> { ["code"] = problem });
}
