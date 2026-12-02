using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Vms.Assistant.Application;
using Vms.Assistant.Data;
using Vms.Contracts;
using Vms.Security;
using Vms.Shared;

namespace Vms.Assistant;

/// <summary>AI connection, suggestions and human review.</summary>
public sealed class AssistantModule : IVmsModule
{
    public string Name => "Assistant";

    public string Schema => "assistant";

    public void AddServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddVmsDbContext<AssistantDbContext>(AssistantDbContext.SchemaName);
        services.Configure<AssistantSettings>(configuration.GetSection("Assistant"));
        services.AddSingleton<AgentQueue>();
        services.AddSingleton<IAgentClient, FakeAgentClient>();
        services.AddScoped<AssistantService>();
        services.AddScoped<IAssistant>(p => p.GetRequiredService<AssistantService>());
        services.AddHostedService<AgentWorker>();
    }

    public void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
        // Suggestions are reached only through the modules that asked for them.
    }
}
