using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Vms.Contracts;
using Vms.Security;
using Vms.Shared;
using Vms.Work.Application;
using Vms.Work.Data;
using Vms.Work.Endpoints;

namespace Vms.Work;

/// <summary>Jobs, allocation, return and quality check.</summary>
public sealed class WorkModule : IVmsModule
{
    public string Name => "Work";

    public string Schema => "work";

    public void AddServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddVmsDbContext<WorkDbContext>(WorkDbContext.SchemaName);
        services.Configure<RateLimiterOptions>(o => o.AddPolicy(JobEndpoints.RateLimit, http => RateLimitPartition.GetFixedWindowLimiter(
            http.User.Identity?.Name ?? http.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions { PermitLimit = configuration.GetValue("Work:UploadsPerMinute", 120), Window = TimeSpan.FromMinutes(1) })));
        services.AddScoped<Jobs>();
        services.AddScoped<IJobGateway>(p => p.GetRequiredService<Jobs>());
        services.AddScoped<IJobAccess>(p => p.GetRequiredService<Jobs>());
        services.AddScoped<IStartPart>(p => p.GetRequiredService<Jobs>());
        services.AddScoped<IReport>(p => p.GetRequiredService<Jobs>());
        services.AddScoped<IWorkFacts, WorkFacts>();
        services.AddScoped<IWorkLoad, WorkLoad>();
        services.AddScoped<IReminderSender, JobReminders>();
    }

    public void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
        JobEndpoints.Map(endpoints);
    }
}
