using Microsoft.AspNetCore.Antiforgery;

namespace Vms.Api;

public static class CrossSiteProtection
{
    /// <summary>Every change through the application API needs the anti-forgery token.</summary>
    public static IApplicationBuilder UseCrossSiteProtection(this IApplicationBuilder app) => app.Use(async (context, next) =>
    {
        var changes = !(HttpMethods.IsGet(context.Request.Method) || HttpMethods.IsHead(context.Request.Method) || HttpMethods.IsOptions(context.Request.Method));
        if (changes && context.Request.Path.StartsWithSegments("/api", StringComparison.OrdinalIgnoreCase)
            && !await context.RequestServices.GetRequiredService<IAntiforgery>().IsRequestValidAsync(context))
        {
            await Results.Problem(statusCode: StatusCodes.Status400BadRequest, extensions: new Dictionary<string, object?> { ["code"] = "reload" }).ExecuteAsync(context);
            return;
        }

        await next(context);
    });
}
