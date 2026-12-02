using Vms.Security;

namespace Vms.Privacy.Data;

/// <summary>Breach register, 72-hour clock.</summary>
public sealed class BreachRecord
{
    public Guid Id { get; set; }

    public required string RecordKey { get; set; }

    /// <summary>The organization subject.</summary>
    public Guid SubjectId { get; set; }

    public DateTime DetectedAt { get; set; }

    public required string Severity { get; set; }

    public required string State { get; set; }

    [Pii(DataGroup.Communication)]
    public required EncryptedValue SummaryEnc { get; set; }

    public DateTime? AuthorityNotifiedAt { get; set; }

    public DateTime? ClosedAt { get; set; }
}
