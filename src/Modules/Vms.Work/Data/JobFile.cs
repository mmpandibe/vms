namespace Vms.Work.Data;

/// <summary>A file of a job. Direction: in or out.</summary>
public sealed class JobFile
{
    public Guid Id { get; set; }

    public Guid JobId { get; set; }

    public Guid DocumentId { get; set; }

    public required string DirectionCode { get; set; }

    public int RoundNo { get; set; }
}
