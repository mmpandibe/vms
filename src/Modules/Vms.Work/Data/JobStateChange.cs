using Vms.Security;

namespace Vms.Work.Data;

/// <summary>History of a job.</summary>
public sealed class JobStateChange
{
    public Guid Id { get; set; }

    public Guid JobId { get; set; }

    public Guid SubjectId { get; set; }

    public required string FromState { get; set; }

    public required string ToState { get; set; }

    public Guid ByUserId { get; set; }

    public DateTime ChangedAt { get; set; }

    public string? ReasonCode { get; set; }

    [Pii(DataGroup.Communication)]
    public EncryptedValue? ReasonEnc { get; set; }
}
