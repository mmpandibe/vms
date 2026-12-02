using Vms.Security;

namespace Vms.Privacy.Data;

/// <summary>Access, correction, deletion and other requests (PRV-01).</summary>
public sealed class DataRequest
{
    public Guid Id { get; set; }

    public required string RecordKey { get; set; }

    public Guid SubjectId { get; set; }

    /// <summary>The account that asked.</summary>
    public Guid UserId { get; set; }

    public required string RequestType { get; set; }

    public required string State { get; set; }

    public DateTime ReceivedAt { get; set; }

    public DateTime DueAt { get; set; }

    public DateTime? IdentityVerifiedAt { get; set; }

    [Pii(DataGroup.Communication)]
    public EncryptedValue? DetailsEnc { get; set; }

    /// <summary>The answer to a correction or restriction, or the reason of a refusal.</summary>
    [Pii(DataGroup.Communication)]
    public EncryptedValue? AnswerEnc { get; set; }

    public required byte[] TrackingTokenHash { get; set; }

    public Guid? ApprovedByUserId { get; set; }

    public Guid? VerifiedByUserId { get; set; }

    public DateTime? ClosedAt { get; set; }

    public byte[] RowVersion { get; set; } = [];
}
