using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Vms.Audit.Application;
using Vms.Audit.Data;
using Vms.Audit.Endpoints;
using Vms.Contracts;
using Vms.Security;
using Vms.Shared;

namespace Vms.Audit;

/// <summary>Append-only audit log.</summary>
public sealed class AuditModule : IVmsModule
{
    public string Name => "Audit";

    public string Schema => "audit";

    public void AddServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddVmsDbContext<AuditDbContext>(AuditDbContext.SchemaName);
        services.AddScoped<IAuditLog, AuditLog>();
        services.AddScoped<AuditReader>();
    }

    public void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
        AuditEndpoints.Map(endpoints);
    }
}
