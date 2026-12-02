namespace Vms.Security.Data;

/// <summary>Events waiting to be sent.</summary>
public sealed class Outbox
{
    public Guid Id { get; set; }

    public required string EventType { get; set; }

    /// <summary>Internal IDs only.</summary>
    public required string PayloadJson { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime? SentAt { get; set; }

    public int Attempts { get; set; }

    public DateTime? NextAttemptAt { get; set; }
}
