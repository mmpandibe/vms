using System.Collections.Concurrent;
using System.Threading.Channels;

namespace Vms.Assistant.Application;

/// <summary>Work for the agents. The cleaned text waits in memory only and is gone after a restart.</summary>
internal sealed class AgentQueue
{
    private readonly Channel<AgentWork> work = Channel.CreateBounded<AgentWork>(100);

    public ConcurrentDictionary<Guid, CancellationTokenSource> Running { get; } = new();

    public ChannelReader<AgentWork> Reader => work.Reader;

    public bool TryAdd(AgentWork item) => work.Writer.TryWrite(item);
}

internal sealed record AgentWork(Guid RunId, Guid SuggestionId, Guid SubjectId, Guid UserId, string Purpose, IReadOnlyDictionary<string, string> Input);
