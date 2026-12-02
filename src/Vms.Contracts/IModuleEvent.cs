namespace Vms.Contracts;

/// <summary>An event one module publishes and others may react to. It carries internal IDs only, never PII.</summary>
public interface IModuleEvent
{
    Guid EventId { get; }

    DateTimeOffset OccurredAt { get; }
}
