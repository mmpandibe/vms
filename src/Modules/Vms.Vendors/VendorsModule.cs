using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Vms.Contracts;
using Vms.Security;
using Vms.Shared;
using Vms.Vendors.Application;
using Vms.Vendors.Data;
using Vms.Vendors.Endpoints;

namespace Vms.Vendors;

/// <summary>Registration, profile, contacts, bank details and capacity.</summary>
public sealed class VendorsModule : IVmsModule
{
    public string Name => "Vendors";

    public string Schema => "vendors";

    public void AddServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddVmsDbContext<VendorsDbContext>(VendorsDbContext.SchemaName);
        services.AddScoped<Registration>();
        services.AddScoped<IVendorProfiles, VendorProfiles>();
        services.AddScoped<IVendorDetails, VendorDetails>();
        services.AddScoped<IVendorNotes, VendorNotes>();
        services.AddScoped<Invitations>();
        services.AddScoped<IVendorSetup, VendorSetup>();
        services.AddScoped<OwnCapacity>();
        services.AddScoped<BankDetails>();
        services.AddHostedService<DraftCleaner>();
        services.AddScoped<IErasureStep, VendorErasure>();
        services.Configure<RateLimiterOptions>(o => o.AddPolicy(RegistrationEndpoints.RateLimit, http => RateLimitPartition.GetFixedWindowLimiter(
            http.User.Identity?.Name ?? http.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions { PermitLimit = configuration.GetValue("Documents:UploadsPerMinute", 10), Window = TimeSpan.FromMinutes(1) })));
    }

    public void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
        RegistrationEndpoints.Map(endpoints);
        InvitationEndpoints.Map(endpoints);
        SetupEndpoints.Map(endpoints);
    }
}
