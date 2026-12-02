namespace Vms.Support.Data;

/// <summary>A help request. States: Open, Answered, Closed.</summary>
public sealed class Ticket
{
    public Guid Id { get; set; }

    public required string RecordKey { get; set; }

    public Guid SubjectId { get; set; }

    public Guid UserId { get; set; }

    public required string CategoryCode { get; set; }

    public required string State { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime? ClosedAt { get; set; }

    public byte[] RowVersion { get; set; } = [];
}
