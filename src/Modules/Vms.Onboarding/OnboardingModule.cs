using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Vms.Contracts;
using Vms.Onboarding.Application;
using Vms.Onboarding.Data;
using Vms.Onboarding.Endpoints;
using Vms.Security;
using Vms.Shared;

namespace Vms.Onboarding;

/// <summary>Applications, reviews, assessments and contracts.</summary>
public sealed class OnboardingModule : IVmsModule
{
    public string Name => "Onboarding";

    public string Schema => "onboarding";

    public void AddServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddVmsDbContext<OnboardingDbContext>(OnboardingDbContext.SchemaName);
        services.AddScoped<Applications>();
        services.AddScoped<IOnboarding>(p => p.GetRequiredService<Applications>());
        services.AddScoped<IRoster>(p => p.GetRequiredService<Applications>());
        services.AddScoped<IOnboardingFacts, OnboardingFacts>();
        services.AddScoped<IStartPart>(p => p.GetRequiredService<Applications>());
        services.AddScoped<IReport>(p => p.GetRequiredService<Applications>());
        services.AddScoped<IRates, Rates>();
        services.AddScoped<IErasureStep, ApplicationErasure>();
        services.AddScoped<IReminderSender, ReminderSender>();
    }

    public void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
        OnboardingEndpoints.Map(endpoints);
    }
}
