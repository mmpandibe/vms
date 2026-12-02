using System.Text.Json;

namespace Vms.Assistant.Application;

public sealed record AgentRequest(string Purpose, string PromptVersion, JsonDocument Input, JsonDocument OutputSchema);

public sealed record AgentResult(string Json, decimal? Cost);

/// <summary>One AI agent. Modules never see a provider.</summary>
public interface IAgentClient
{
    string ProviderCode { get; }

    string ModelVersion { get; }

    Task<AgentResult> RunAsync(AgentRequest request, CancellationToken ct);
}
