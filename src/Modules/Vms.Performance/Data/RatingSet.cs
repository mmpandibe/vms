using Vms.Security;

namespace Vms.Performance.Data;

/// <summary>Ratings that a person confirmed together.</summary>
public sealed class RatingSet
{
    public Guid Id { get; set; }

    public Guid VendorId { get; set; }

    public Guid SubjectId { get; set; }

    public required string ServiceCode { get; set; }

    public required string ProcessCode { get; set; }

    public Guid? SuggestionId { get; set; }

    public Guid ConfirmedByUserId { get; set; }

    public DateTime ConfirmedAt { get; set; }

    [Pii(DataGroup.Communication)]
    public EncryptedValue? RemarkEnc { get; set; }

    public DateTime? RemovedAt { get; set; }

    public Guid? RemovedByUserId { get; set; }
}
