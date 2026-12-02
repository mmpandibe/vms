namespace Vms.Audit.Data;

/// <summary>Who did what; no values (GEN-04).</summary>
public sealed class Entry
{
    public long EntryNo { get; set; }

    public DateTime EntryAt { get; set; }

    public Guid? ActorUserId { get; set; }

    public required string ActionCode { get; set; }

    public required string RecordType { get; set; }

    public Guid? RecordId { get; set; }

    public string? FieldGroups { get; set; }

    public string? PurposeCode { get; set; }

    public required string ResultCode { get; set; }

    public Guid CorrelationId { get; set; }

    public required byte[] PreviousHash { get; set; }

    public required byte[] EntryHash { get; set; }
}
