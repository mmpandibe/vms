using Vms.Security;

namespace Vms.Work.Data;

/// <summary>An amount above the threshold (RET-04). Decision: approved, declined or replaced by a newer one.</summary>
public sealed class ThresholdRequest
{
    public Guid Id { get; set; }

    public Guid JobId { get; set; }

    public Guid SubmissionId { get; set; }

    public Guid SubjectId { get; set; }

    public required string UnitCode { get; set; }

    public decimal LimitValue { get; set; }

    public decimal RequestedValue { get; set; }

    [Pii(DataGroup.Communication)]
    public required EncryptedValue ReasonEnc { get; set; }

    public string? DecisionCode { get; set; }

    public Guid? DecidedByUserId { get; set; }

    public DateTime? DecidedAt { get; set; }

    [Pii(DataGroup.Communication)]
    public EncryptedValue? RemarkEnc { get; set; }
}
