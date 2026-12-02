using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Vms.Identity.Application;

namespace Vms.Identity.Endpoints;

/// <summary>Reads the session cookie and looks the session up on every request.</summary>
public sealed class SessionAuthentication(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "vms";
    public const string CookieName = "__Host-vms";
    private static readonly object ItemKey = new();

    public static ActiveSession Current(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return Find(context) ?? throw new InvalidOperationException("No session.");
    }

    public static ActiveSession? Find(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return context.Items[ItemKey] as ActiveSession;
    }

    public static void SetCookie(HttpContext context, string token)
    {
        ArgumentNullException.ThrowIfNull(context);
        context.Response.Cookies.Append(CookieName, token, Cookie());
    }

    public static void ClearCookie(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        context.Response.Cookies.Delete(CookieName, Cookie());
    }

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Cookies.TryGetValue(CookieName, out var token) || token.Length > 100)
        {
            return AuthenticateResult.NoResult();
        }

        // Asked for only here, so that requests without a cookie need neither database nor keys.
        var sessions = Context.RequestServices.GetRequiredService<Sessions>();
        var found = await sessions.FindAsync(token, Context.RequestAborted);
        if (found is null)
        {
            return AuthenticateResult.Fail("expired");
        }

        Context.Items[ItemKey] = found;
        var identity = new ClaimsIdentity([new Claim("sub", found.UserId.ToString("N")), new Claim("stage", found.Stage), new Claim("type", found.UserType)], SchemeName);
        return AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), SchemeName));
    }

    protected override Task HandleChallengeAsync(AuthenticationProperties properties) => Answers.Problem(StatusCodes.Status401Unauthorized, "signed-out").ExecuteAsync(Context);

    protected override Task HandleForbiddenAsync(AuthenticationProperties properties) => Answers.Problem(StatusCodes.Status403Forbidden, "not-allowed").ExecuteAsync(Context);

    private static CookieOptions Cookie() => new() { HttpOnly = true, Secure = true, SameSite = SameSiteMode.Strict, Path = "/", IsEssential = true };
}

public static class Answers
{
    /// <summary>A problem with a code that the screen turns into words.</summary>
    public static IResult Problem(int status, string code) =>
        Results.Problem(statusCode: status, extensions: new Dictionary<string, object?> { ["code"] = code });
}
