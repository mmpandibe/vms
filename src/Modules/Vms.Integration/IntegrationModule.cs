using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Vms.Contracts;
using Vms.Integration.Application;
using Vms.Integration.Data;
using Vms.Integration.Endpoints;
using Vms.Security;
using Vms.Shared;

namespace Vms.Integration;

/// <summary>External systems.</summary>
public sealed class IntegrationModule : IVmsModule
{
    public string Name => "Integration";

    public string Schema => "integration";

    public void AddServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddVmsDbContext<IntegrationDbContext>(IntegrationDbContext.SchemaName);
        services.AddScoped<Clients>();
        services.AddScoped<ExternalCalls>();
        services.AddScoped<JobEvents>();
        services.AddScoped<IJobEvents>(p => p.GetRequiredService<JobEvents>());
        services.AddSingleton<ClientRates>();
        services.AddHostedService<EventWorker>();
        services.AddHttpClient(JobEvents.HttpName, c => c.Timeout = TimeSpan.FromSeconds(10)).ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { AllowAutoRedirect = false, UseCookies = false });

        // Before the signature is checked, calls are limited by the address they come from.
        services.Configure<RateLimiterOptions>(o => o.AddPolicy(IntegrationEndpoints.RateLimit, http => RateLimitPartition.GetFixedWindowLimiter(
            http.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions { PermitLimit = configuration.GetValue("Integration:CallsPerMinute", 600), Window = TimeSpan.FromMinutes(1) })));
    }

    public void MapEndpoints(IEndpointRouteBuilder endpoints) => IntegrationEndpoints.Map(endpoints);

    public void MapExternalEndpoints(IEndpointRouteBuilder endpoints) => IntegrationEndpoints.MapExternal(endpoints);
}
