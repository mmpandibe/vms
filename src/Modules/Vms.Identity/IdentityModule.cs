using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Vms.Contracts;
using Vms.Identity.Application;
using Vms.Identity.Data;
using Vms.Identity.Endpoints;
using Vms.Security;
using Vms.Security.Data;
using Vms.Security.Keys;
using Vms.Shared;

namespace Vms.Identity;

/// <summary>Accounts, sign-in, MFA, roles and sessions.</summary>
public sealed class IdentityModule : IVmsModule
{
    public string Name => "Identity";

    public string Schema => "identity";

    public void AddServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddVmsDbContext<IdentityDbContext>(IdentityDbContext.SchemaName);
        services.Configure<IdentitySettings>(configuration.GetSection("Identity"));
        services.AddSingleton<Passwords>();
        services.AddScoped<OneTimeCodes>();
        services.AddScoped<Sessions>();
        services.AddScoped(p => new Accounts(Get<IdentityDbContext>(p), Get<DbSession>(p), Get<IPiiProtector>(p), Get<IFingerprints>(p), Get<ISubjects>(p), Get<ISubjectKeys>(p), Get<IConsents>(p), Get<IEmails>(p), Get<IAuditLog>(p), Get<Passwords>(p), Get<OneTimeCodes>(p), Get<Sessions>(p), Get<IOptions<IdentitySettings>>(p), Get<TimeProvider>(p)));
        services.AddScoped(p => new SignIn(Get<IdentityDbContext>(p), Get<DbSession>(p), Get<IPiiProtector>(p), Get<IFingerprints>(p), Get<IAuditLog>(p), Get<Passwords>(p), Get<OneTimeCodes>(p), Get<Sessions>(p), Get<IConsents>(p), Get<TimeProvider>(p)));
        services.AddScoped(p => new UserAdmin(Get<IdentityDbContext>(p), Get<DbSession>(p), Get<IPiiProtector>(p), Get<IFingerprints>(p), Get<ISubjects>(p), Get<ISubjectKeys>(p), Get<IPermissions>(p), Get<IAuditLog>(p), Get<IEmails>(p), Get<Passwords>(p), Get<OneTimeCodes>(p), Get<Sessions>(p), Get<IOptions<IdentitySettings>>(p), Get<TimeProvider>(p)));
        services.AddScoped<IPeople>(p => p.GetRequiredService<UserAdmin>());
        services.AddScoped<ISignUpDetails, SignUpInfo>();
        services.AddScoped<IContacts, Contacts>();
        services.AddScoped<IUnits, Units>();
        services.AddSingleton<RuleCache>();
        services.AddScoped<IPermissions, Permissions>();
        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentUser, CurrentUser>();
        services.AddScoped(p => new Mfa(Get<IdentityDbContext>(p), Get<DbSession>(p), Get<IPiiProtector>(p), Get<IAuditLog>(p), Get<IEmails>(p), Get<OneTimeCodes>(p), Get<TimeProvider>(p)));
        services.AddHostedService<SignUpCleaner>();
        services.AddScoped<IErasureStep, AccountErasure>();

        services.AddIdentityCore<User>().AddUserStore<UserPasskeyStore>();
        services.AddScoped<UserPasskeyStore>();
        services.AddScoped<IPasskeyHandler<User>, PasskeyHandler<User>>();
        services.Configure<IdentityPasskeyOptions>(o =>
        {
            o.UserVerificationRequirement = "required";
            o.ResidentKeyRequirement = "required";
        });

        services.AddAuthentication(SessionAuthentication.SchemeName).AddScheme<AuthenticationSchemeOptions, SessionAuthentication>(SessionAuthentication.SchemeName, null);
        services.AddAuthorizationBuilder()
            .AddPolicy(Policies.AnyStage, p => p.RequireAuthenticatedUser())
            .AddPolicy(Policies.FullOrSetup, p => p.RequireClaim("stage", SessionStage.Full, SessionStage.Setup))
            .SetDefaultPolicy(new AuthorizationPolicyBuilder().RequireClaim("stage", SessionStage.Full).Build())
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireClaim("stage", SessionStage.Full).Build());
        services.AddAntiforgery(o =>
        {
            o.HeaderName = "X-XSRF-TOKEN";
            o.Cookie.Name = "__Host-vms-af";
            o.Cookie.SecurePolicy = CookieSecurePolicy.Always;
            o.Cookie.SameSite = SameSiteMode.Strict;
            o.Cookie.Path = "/";
        });
        services.AddRateLimiter(o =>
        {
            o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            o.AddPolicy(IdentityEndpoints.RateLimit, http => RateLimitPartition.GetFixedWindowLimiter(
                http.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = http.RequestServices.GetRequiredService<IOptions<IdentitySettings>>().Value.AuthRequestsPerMinute,
                    Window = TimeSpan.FromMinutes(1),
                }));
        });
    }

    public void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
        IdentityEndpoints.Map(endpoints);
        AdminEndpoints.Map(endpoints);
    }

    private static T Get<T>(IServiceProvider p)
        where T : notnull => p.GetRequiredService<T>();
}
