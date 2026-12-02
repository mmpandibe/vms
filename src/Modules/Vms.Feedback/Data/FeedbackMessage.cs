using Vms.Security;

namespace Vms.Feedback.Data;

/// <summary>One message. It belongs to the vendor it is about, whoever wrote it.</summary>
public sealed class FeedbackMessage
{
    public Guid Id { get; set; }

    public Guid ThreadId { get; set; }

    public Guid SubjectId { get; set; }

    public Guid ByUserId { get; set; }

    public bool IsVendor { get; set; }

    public DateTime SentAt { get; set; }

    [Pii(DataGroup.Communication)]
    public required EncryptedValue BodyEnc { get; set; }
}
