using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Vms.Contracts;

/// <summary>Marks what an address needs. A test checks that every address has such a mark or is listed as open to its own person.</summary>
public sealed record ActionMark(string Action);

public static class RequireActionExtensions
{
    /// <summary>The person needs this right, checked on every request.</summary>
    public static TBuilder RequireAction<TBuilder>(this TBuilder builder, string action, bool recent = false)
        where TBuilder : IEndpointConventionBuilder
    {
        builder.WithMetadata(new ActionMark(action));
        builder.AddEndpointFilter(async (context, next) =>
        {
            var services = context.HttpContext.RequestServices;
            var user = services.GetRequiredService<ICurrentUser>();
            if (!await services.GetRequiredService<IPermissions>().CanAsync(user.UserId, action, context.HttpContext.RequestAborted))
            {
                return Problem(StatusCodes.Status403Forbidden, "not-allowed");
            }

            return recent && !user.IsRecent ? Problem(StatusCodes.Status403Forbidden, "prove-again") : await next(context);
        });
        return builder;
    }

    private static IResult Problem(int status, string code) => Results.Problem(statusCode: status, extensions: new Dictionary<string, object?> { ["code"] = code });
}
