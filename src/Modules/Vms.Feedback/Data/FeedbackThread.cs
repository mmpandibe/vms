namespace Vms.Feedback.Data;

/// <summary>Feedback on a job. States: WaitingForVendor, WaitingForPm, Closed.</summary>
public sealed class FeedbackThread
{
    public Guid Id { get; set; }

    public required string RecordKey { get; set; }

    public Guid JobId { get; set; }

    public Guid VendorId { get; set; }

    public Guid SubjectId { get; set; }

    public required string TypeCode { get; set; }

    public required string State { get; set; }

    public Guid OpenedByUserId { get; set; }

    public DateTime OpenedAt { get; set; }

    public Guid? ClosedByUserId { get; set; }

    public DateTime? ClosedAt { get; set; }

    public DateTime? DueAt { get; set; }

    public byte[] RowVersion { get; set; } = [];
}
