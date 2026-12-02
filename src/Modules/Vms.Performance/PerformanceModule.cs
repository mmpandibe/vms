using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Vms.Contracts;
using Vms.Performance.Application;
using Vms.Performance.Data;
using Vms.Performance.Endpoints;
using Vms.Security;
using Vms.Shared;

namespace Vms.Performance;

/// <summary>Scores and measures.</summary>
public sealed class PerformanceModule : IVmsModule
{
    public string Name => "Performance";

    public string Schema => "performance";

    public void AddServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddVmsDbContext<PerformanceDbContext>(PerformanceDbContext.SchemaName);
        services.AddScoped<Scores>();
        services.AddScoped<IScores>(p => p.GetRequiredService<Scores>());
        services.AddScoped<PerformanceDesk>();
        services.AddScoped<IStartPart>(p => p.GetRequiredService<PerformanceDesk>());
    }

    public void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
        PerformanceEndpoints.Map(endpoints);
    }
}
