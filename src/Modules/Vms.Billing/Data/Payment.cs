using Vms.Security;

namespace Vms.Billing.Data;

/// <summary>Marked by Finance after paying outside VMS.</summary>
public sealed class Payment
{
    public Guid Id { get; set; }

    public Guid InvoiceId { get; set; }

    public Guid SubjectId { get; set; }

    public DateOnly PaidOn { get; set; }

    public Guid MarkedByUserId { get; set; }

    public DateTime MarkedAt { get; set; }

    [Pii(DataGroup.Finance)]
    public EncryptedValue? ReferenceEnc { get; set; }
}
