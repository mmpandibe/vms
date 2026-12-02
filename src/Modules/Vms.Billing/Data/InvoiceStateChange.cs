using Vms.Security;

namespace Vms.Billing.Data;

/// <summary>Every step and correction. Rows are only added.</summary>
public sealed class InvoiceStateChange
{
    public Guid Id { get; set; }

    public Guid InvoiceId { get; set; }

    public Guid SubjectId { get; set; }

    public required string FromState { get; set; }

    public required string ToState { get; set; }

    public required string ActionCode { get; set; }

    public Guid ByUserId { get; set; }

    public DateTime ChangedAt { get; set; }

    [Pii(DataGroup.Finance)]
    public EncryptedValue? ReasonEnc { get; set; }
}
