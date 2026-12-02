namespace Vms.Work.Data;

/// <summary>Who had the job and when. Mode: rule or person.</summary>
public sealed class JobAssignment
{
    public Guid Id { get; set; }

    public Guid JobId { get; set; }

    public Guid VendorId { get; set; }

    public Guid SubjectId { get; set; }

    public required string ModeCode { get; set; }

    public Guid? AllocationRuleId { get; set; }

    public Guid? ByUserId { get; set; }

    public DateTime AssignedAt { get; set; }

    public DateTime? EndedAt { get; set; }

    public string? EndReasonCode { get; set; }
}
