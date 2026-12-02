using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Vms.Contracts;
using Vms.Feedback.Application;
using Vms.Feedback.Data;
using Vms.Feedback.Endpoints;
using Vms.Security;
using Vms.Shared;

namespace Vms.Feedback;

/// <summary>Feedback conversations.</summary>
public sealed class FeedbackModule : IVmsModule
{
    public string Name => "Feedback";

    public string Schema => "feedback";

    public void AddServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddVmsDbContext<FeedbackDbContext>(FeedbackDbContext.SchemaName);
        services.AddScoped<FeedbackThreads>();
        services.AddScoped<IStartPart>(p => p.GetRequiredService<FeedbackThreads>());
        services.AddScoped<IReport>(p => p.GetRequiredService<FeedbackThreads>());
        services.AddScoped<IFeedbackFacts, FeedbackFacts>();
    }

    public void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
        FeedbackEndpoints.Map(endpoints);
    }
}
