namespace Vms.Notifications.Data;

/// <summary>A planned reminder.</summary>
public sealed class Chaser
{
    public Guid Id { get; set; }

    public required string RuleCode { get; set; }

    public required string RecordType { get; set; }

    public Guid RecordId { get; set; }

    public DateTime DueAt { get; set; }

    public int LevelNo { get; set; }

    public int Attempts { get; set; }

    public DateTime? SentAt { get; set; }

    public DateTime? CancelledAt { get; set; }
}
