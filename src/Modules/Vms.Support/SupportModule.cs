using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Vms.Contracts;
using Vms.Security;
using Vms.Shared;
using Vms.Support.Application;
using Vms.Support.Data;
using Vms.Support.Endpoints;

namespace Vms.Support;

/// <summary>Help requests, dashboards and reports.</summary>
public sealed class SupportModule : IVmsModule
{
    public string Name => "Support";

    public string Schema => "support";

    public void AddServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddVmsDbContext<SupportDbContext>(SupportDbContext.SchemaName);
        services.AddScoped<Tickets>();
        services.AddScoped<IStartPart>(p => p.GetRequiredService<Tickets>());
        services.AddScoped<HelpDesk>();
        services.AddScoped<DailyMails>();
        services.AddHostedService<DailyWorker>();
    }

    public void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
        SupportEndpoints.Map(endpoints);
    }
}
