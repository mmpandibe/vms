namespace Vms.Privacy.Data;

/// <summary>Stops deletion until a date.</summary>
public sealed class LegalHold
{
    public Guid Id { get; set; }

    public Guid SubjectId { get; set; }

    public required string GroupCode { get; set; }

    public required string ReasonCode { get; set; }

    public DateOnly HoldUntil { get; set; }

    public Guid SetByUserId { get; set; }

    public DateTime CreatedAt { get; set; }
}
