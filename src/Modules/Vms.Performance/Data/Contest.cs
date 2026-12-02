using Vms.Security;

namespace Vms.Performance.Data;

/// <summary>A vendor contests a result (KPI-06). States: Open, Accepted, Kept.</summary>
public sealed class Contest
{
    public Guid Id { get; set; }

    public required string RecordKey { get; set; }

    public Guid VendorId { get; set; }

    public Guid SubjectId { get; set; }

    public required string ServiceCode { get; set; }

    public required string KindCode { get; set; }

    public byte ComplexityLevel { get; set; }

    public Guid? CustomerId { get; set; }

    public Guid? VendorScoreId { get; set; }

    public Guid? RatingSetId { get; set; }

    public required string State { get; set; }

    public DateTime CreatedAt { get; set; }

    [Pii(DataGroup.Communication)]
    public required EncryptedValue ReasonEnc { get; set; }

    public Guid? DecidedByUserId { get; set; }

    public DateTime? DecidedAt { get; set; }

    [Pii(DataGroup.Communication)]
    public EncryptedValue? AnswerEnc { get; set; }

    public byte[] RowVersion { get; set; } = [];
}
