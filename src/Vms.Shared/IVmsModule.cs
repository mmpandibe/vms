using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Vms.Shared;

/// <summary>One module of the application. The host finds modules by this interface.</summary>
public interface IVmsModule
{
    string Name { get; }

    /// <summary>The database schema the module owns.</summary>
    string Schema { get; }

    void AddServices(IServiceCollection services, IConfiguration configuration);

    void MapEndpoints(IEndpointRouteBuilder endpoints);

    /// <summary>Addresses for other systems, outside the addresses of the web app.</summary>
    void MapExternalEndpoints(IEndpointRouteBuilder endpoints)
    {
    }
}
