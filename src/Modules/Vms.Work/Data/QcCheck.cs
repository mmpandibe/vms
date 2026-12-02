using Vms.Security;

namespace Vms.Work.Data;

/// <summary>A quality check. Result: passed or failed.</summary>
public sealed class QcCheck
{
    public Guid Id { get; set; }

    public Guid SubmissionId { get; set; }

    public Guid SubjectId { get; set; }

    public required string ResultCode { get; set; }

    public Guid ByUserId { get; set; }

    public DateTime CheckedAt { get; set; }

    [Pii(DataGroup.Communication)]
    public EncryptedValue? RemarkEnc { get; set; }
}
