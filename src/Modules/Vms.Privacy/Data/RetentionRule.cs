namespace Vms.Privacy.Data;

/// <summary>How long each kind of record is kept (PRV-04).</summary>
public sealed class RetentionRule
{
    public Guid Id { get; set; }

    public required string GroupCode { get; set; }

    public required string RecordType { get; set; }

    public required string TriggerCode { get; set; }

    public int Months { get; set; }

    public required string LegalBasis { get; set; }

    public DateTime? ApprovedAt { get; set; }

    public Guid? ApprovedByUserId { get; set; }

    public Guid? ChangedByUserId { get; set; }

    public DateTime EffectiveFrom { get; set; }
}
