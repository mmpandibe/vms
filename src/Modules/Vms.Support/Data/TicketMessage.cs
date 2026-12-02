using Vms.Security;

namespace Vms.Support.Data;

/// <summary>One message of a help request.</summary>
public sealed class TicketMessage
{
    public Guid Id { get; set; }

    public Guid TicketId { get; set; }

    public Guid SubjectId { get; set; }

    public Guid ByUserId { get; set; }

    public bool IsStaff { get; set; }

    public DateTime SentAt { get; set; }

    [Pii(DataGroup.Communication)]
    public required EncryptedValue BodyEnc { get; set; }
}
