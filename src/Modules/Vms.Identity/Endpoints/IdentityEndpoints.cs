using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Options;
using Vms.Contracts;
using Vms.Identity.Application;
using Vms.Identity.Data;

namespace Vms.Identity.Endpoints;

internal static class IdentityEndpoints
{
    public const string RateLimit = "auth";
    private const string PasskeyCookie = "__Host-vms-pk";

    public static void Map(IEndpointRouteBuilder endpoints)
    {
        var open = endpoints.MapGroup("/identity").AllowAnonymous();
        open.MapGet("/session", SessionAsync);
        var limited = open.MapGroup(string.Empty).RequireRateLimiting(RateLimit);

        limited.MapPost("/sign-up", async (SignUpRequest r, Accounts accounts, HttpContext http, CancellationToken ct) =>
        {
            var errors = Accounts.Check(r);
            return errors.Count > 0 ? Results.ValidationProblem(errors) : Results.Ok(new { Id = await accounts.SignUpAsync(r, Ip(http), ct) });
        });
        limited.MapPost("/sign-up/verify", async (CodeRequest r, Accounts accounts, CancellationToken ct) =>
            await accounts.VerifyAsync(r.Id, r.Code, ct) ? Results.NoContent() : Answers.Problem(400, "wrong-code"));
        limited.MapPost("/sign-in", async (SignInRequest r, SignIn signIn, HttpContext http, CancellationToken ct) =>
            Finish(http, await signIn.PasswordAsync(r.Email, r.Password, Ip(http), ct), "sign-in-failed"));
        limited.MapPost("/reset", async (EmailRequest r, Accounts accounts, CancellationToken ct) =>
        {
            await accounts.StartResetAsync(r.Email, ct);
            return Results.NoContent();
        });
        limited.MapPost("/reset/finish", async (ResetRequest r, Accounts accounts, CancellationToken ct) =>
            await accounts.FinishResetAsync(r.Id, r.Key, r.Password, ct) is { } problem ? Answers.Problem(400, problem) : Results.NoContent());
        limited.MapPost("/passkey/sign-in/options", async (IPasskeyHandler<User> handler, HttpContext http, IDataProtectionProvider protection) =>
        {
            var o = await handler.MakeRequestOptionsAsync(null, http);
            KeepState(http, protection, "sign-in", o.AssertionState!);
            return Results.Text(o.RequestOptionsJson, "application/json");
        });
        limited.MapPost("/passkey/sign-in", async (PasskeyRequest r, IPasskeyHandler<User> handler, UserPasskeyStore store, SignIn signIn, HttpContext http, IDataProtectionProvider protection, CancellationToken ct) =>
        {
            var state = TakeState(http, protection, "sign-in");
            var result = state is null ? null : await handler.PerformAssertionAsync(new PasskeyAssertionContext { HttpContext = http, CredentialJson = r.Credential ?? "{}", AssertionState = state });
            if (result is not { Succeeded: true })
            {
                return Answers.Problem(401, "passkey-failed");
            }

            await store.AddOrUpdatePasskeyAsync(result.User, result.Passkey, ct);
            return Finish(http, await signIn.PasskeyAsync(result.User.Id, SessionAuthentication.Find(http)?.Id, Ip(http), ct), "passkey-failed");
        });

        // A half-open session may only finish its second step or sign out.
        var half = endpoints.MapGroup("/identity").RequireAuthorization(Policies.AnyStage);
        half.MapPost("/second-step", async (SecondStepRequest r, SignIn signIn, HttpContext http, CancellationToken ct) =>
        {
            var s = SessionAuthentication.Current(http);
            return s.Stage != SessionStage.Mfa || r.Kind is not ("totp" or "recovery")
                ? Answers.Problem(400, "not-expected")
                : Finish(http, await signIn.SecondStepAsync(s, r.Kind, r.Code, Ip(http), ct), "wrong-code");
        }).RequireRateLimiting(RateLimit);
        half.MapPost("/sign-out", async (Sessions sessions, HttpContext http) =>
        {
            var s = SessionAuthentication.Current(http);

            // Signing out is finished even when the person closes the page at once.
            await sessions.EndWithAuditAsync(s.UserId, s.Id, null, "sign-out", CancellationToken.None);
            SessionAuthentication.ClearCookie(http);
            return Results.NoContent();
        });

        half.MapPost("/policies/accept", async (SignIn signIn, HttpContext http, CancellationToken ct) =>
        {
            var s = SessionAuthentication.Current(http);
            return s.Stage == SessionStage.Policy ? Finish(http, await signIn.AcceptPoliciesAsync(s, Ip(http), ct), "failed") : Answers.Problem(400, "not-expected");
        });

        // Adding a second factor is also possible in the "setup" stage, where it is required first.
        var setup = endpoints.MapGroup("/identity/mfa").RequireAuthorization(Policies.FullOrSetup).AddEndpointFilter(RecentAsync);
        setup.MapPost("/app/start", async (Mfa mfa, HttpContext http, CancellationToken ct) => Results.Ok(await mfa.StartAppAsync(SessionAuthentication.Current(http), ct)));
        setup.MapPost("/app/confirm", async (CodeOnly r, Mfa mfa, SignIn signIn, HttpContext http, CancellationToken ct) =>
        {
            var s = SessionAuthentication.Current(http);
            var codes = await mfa.ConfirmAppAsync(s, r.Code, ct);
            return codes is null ? Answers.Problem(400, "wrong-code") : await UpgradeAsync(http, s, signIn, codes, ct);
        }).RequireRateLimiting(RateLimit);
        setup.MapPost("/passkey/options", async (IPasskeyHandler<User> handler, Mfa mfa, HttpContext http, IDataProtectionProvider protection, CancellationToken ct) =>
        {
            var s = SessionAuthentication.Current(http);
            var name = await mfa.EmailAsync(s.UserId, ct);
            var o = await handler.MakeCreationOptionsAsync(new PasskeyUserEntity { Id = s.UserId.ToString("N"), Name = name, DisplayName = name }, http);
            KeepState(http, protection, "add", o.AttestationState!);
            return Results.Text(o.CreationOptionsJson, "application/json");
        });
        setup.MapPost("/passkey", async (PasskeyRequest r, IPasskeyHandler<User> handler, UserPasskeyStore store, Mfa mfa, SignIn signIn, HttpContext http, IDataProtectionProvider protection, CancellationToken ct) =>
        {
            var s = SessionAuthentication.Current(http);
            var state = TakeState(http, protection, "add");
            var result = state is null ? null : await handler.PerformAttestationAsync(new PasskeyAttestationContext { HttpContext = http, CredentialJson = r.Credential ?? "{}", AttestationState = state });
            return result is { Succeeded: true } && result.UserEntity.Id == s.UserId.ToString("N")
                ? await UpgradeAsync(http, s, signIn, await mfa.AddPasskeyAsync(s, result.Passkey, store, ct), ct)
                : Answers.Problem(400, "passkey-failed");
        });

        var full = endpoints.MapGroup("/identity").RequireAuthorization();
        full.MapGet("/mfa", async (Mfa mfa, HttpContext http, CancellationToken ct) => Results.Ok(await mfa.OverviewAsync(SessionAuthentication.Current(http), ct)));
        full.MapPost("/prove", async (ProveRequest r, SignIn signIn, HttpContext http, CancellationToken ct) =>
            await signIn.ProveAsync(SessionAuthentication.Current(http), r.Kind, r.Value, ct) ? Results.NoContent() : Answers.Problem(400, "wrong")).RequireRateLimiting(RateLimit);
        full.MapGet("/sessions", async (Sessions sessions, HttpContext http, CancellationToken ct) => Results.Ok(await sessions.ListAsync(SessionAuthentication.Current(http), ct)));
        full.MapPost("/keep", () => Results.NoContent());
        var recent = full.MapGroup(string.Empty).AddEndpointFilter(RecentAsync);
        recent.MapDelete("/mfa/{id:guid}", async (Guid id, Mfa mfa, HttpContext http, CancellationToken ct) =>
            await mfa.RemoveAsync(SessionAuthentication.Current(http), id, ct) is { } problem ? Answers.Problem(400, problem) : Results.NoContent());
        recent.MapPost("/mfa/recovery-codes", async (Mfa mfa, HttpContext http, CancellationToken ct) => Results.Ok(new { Codes = await mfa.RenewCodesAsync(SessionAuthentication.Current(http), ct) }));
        recent.MapPost("/password", async (PasswordRequest r, Accounts accounts, HttpContext http, CancellationToken ct) =>
            await accounts.ChangePasswordAsync(SessionAuthentication.Current(http), r.Old, r.New, ct) is { } problem ? Answers.Problem(400, problem) : Results.NoContent()).RequireRateLimiting(RateLimit);
        full.MapDelete("/sessions/{id:guid}", async (Guid id, Sessions sessions, HttpContext http, CancellationToken ct) =>
        {
            await sessions.EndWithAuditAsync(SessionAuthentication.Current(http).UserId, id, null, "ended-by-user", ct);
            return Results.NoContent();
        });
        full.MapPost("/sessions/end-others", async (Sessions sessions, HttpContext http, CancellationToken ct) =>
        {
            var s = SessionAuthentication.Current(http);
            await sessions.EndWithAuditAsync(s.UserId, null, s.Id, "ended-by-user", ct);
            return Results.NoContent();
        });
    }

    private static async Task<IResult> SessionAsync(HttpContext http, IAntiforgery antiforgery, Mfa mfa, IPermissions permissions, IOptions<IdentitySettings> settings, CancellationToken ct)
    {
        var tokens = antiforgery.GetAndStoreTokens(http);
        http.Response.Cookies.Append("XSRF-TOKEN", tokens.RequestToken!, new CookieOptions { Secure = true, SameSite = SameSiteMode.Strict, Path = "/", HttpOnly = false, IsEssential = true });
        var s = SessionAuthentication.Find(http);
        return s is null
            ? Results.Ok(new { Stage = "out" })
            : Results.Ok(new { s.Stage, Type = s.UserType, Email = s.Stage == SessionStage.Full ? await mfa.EmailAsync(s.UserId, ct) : null, Actions = s.Stage == SessionStage.Full ? await permissions.ActionsAsync(s.UserId, ct) : [], settings.Value.IdleMinutes, s.EndsAt });
    }

    private static IResult Finish(HttpContext http, SignInOutcome? result, string problem)
    {
        if (result is null)
        {
            return Answers.Problem(401, problem);
        }

        SessionAuthentication.SetCookie(http, result.Token);
        return Results.Ok(new { result.Stage });
    }

    /// <summary>After a required second factor was added, the limited session becomes a full one with a new token.</summary>
    private static async Task<IResult> UpgradeAsync(HttpContext http, ActiveSession s, SignIn signIn, IReadOnlyList<string> codes, CancellationToken ct)
    {
        if (s.Stage == SessionStage.Setup && await signIn.SetUpDoneAsync(s, Ip(http), ct) is { } result)
        {
            SessionAuthentication.SetCookie(http, result.Token);
        }

        return Results.Ok(new { Codes = codes });
    }

    private static async ValueTask<object?> RecentAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var http = context.HttpContext;
        var settings = (IOptions<IdentitySettings>)http.RequestServices.GetService(typeof(IOptions<IdentitySettings>))!;
        var clock = (TimeProvider)http.RequestServices.GetService(typeof(TimeProvider))!;
        return SessionAuthentication.Current(http).StrongAt < clock.GetUtcNow().UtcDateTime.AddMinutes(-settings.Value.RecentMinutes)
            ? Answers.Problem(403, "prove-again")
            : await next(context);
    }

    private static string? Ip(HttpContext http) => http.Connection.RemoteIpAddress?.ToString();

    private static void KeepState(HttpContext http, IDataProtectionProvider protection, string purpose, string state) =>
        http.Response.Cookies.Append(PasskeyCookie, protection.CreateProtector("passkey", purpose).ToTimeLimitedDataProtector().Protect(state, TimeSpan.FromMinutes(5)), new CookieOptions { HttpOnly = true, Secure = true, SameSite = SameSiteMode.Strict, Path = "/", MaxAge = TimeSpan.FromMinutes(5), IsEssential = true });

    private static string? TakeState(HttpContext http, IDataProtectionProvider protection, string purpose)
    {
        if (!http.Request.Cookies.TryGetValue(PasskeyCookie, out var value))
        {
            return null;
        }

        http.Response.Cookies.Delete(PasskeyCookie, new CookieOptions { HttpOnly = true, Secure = true, SameSite = SameSiteMode.Strict, Path = "/" });
        try
        {
            return protection.CreateProtector("passkey", purpose).ToTimeLimitedDataProtector().Unprotect(value);
        }
        catch (System.Security.Cryptography.CryptographicException)
        {
            return null;
        }
    }

    internal sealed record CodeRequest(Guid Id, string? Code);

    internal sealed record CodeOnly(string? Code);

    internal sealed record SignInRequest(string? Email, string? Password);

    internal sealed record EmailRequest(string? Email);

    internal sealed record ResetRequest(Guid Id, string? Key, string? Password);

    internal sealed record PasskeyRequest(string? Credential);

    internal sealed record SecondStepRequest(string? Kind, string? Code);

    internal sealed record ProveRequest(string? Kind, string? Value);

    internal sealed record PasswordRequest(string? Old, string? New);
}

public static class Policies
{
    public const string AnyStage = "any-stage";
    public const string FullOrSetup = "full-or-setup";
}
