namespace Vms.Performance.Data;

/// <summary>A file that no longer counts for the score of a vendor, after a contest.</summary>
public sealed class LeftOutFile
{
    public Guid Id { get; set; }

    public Guid JobId { get; set; }

    public Guid VendorId { get; set; }

    public Guid ContestId { get; set; }

    public Guid ByUserId { get; set; }

    public DateTime LeftOutAt { get; set; }
}
