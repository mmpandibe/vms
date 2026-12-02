using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Vms.Contracts;
using Vms.Privacy.Application;
using Vms.Privacy.Data;
using Vms.Privacy.Endpoints;
using Vms.Security;
using Vms.Shared;

namespace Vms.Privacy;

/// <summary>Consent, data requests, retention and PII keys.</summary>
public sealed class PrivacyModule : IVmsModule
{
    public string Name => "Privacy";

    public string Schema => "privacy";

    public void AddServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddVmsDbContext<PrivacyDbContext>(PrivacyDbContext.SchemaName);
        services.AddScoped<ISubjects, Subjects>();
        services.AddScoped<Consents>();
        services.AddScoped<IConsents>(p => p.GetRequiredService<Consents>());
        services.AddScoped<Retention>();
        services.AddScoped<DataRequests>();
        services.AddScoped<RetentionRun>();
        services.AddHostedService<RetentionWorker>();
    }

    public void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
        PrivacyEndpoints.Map(endpoints);
    }
}
