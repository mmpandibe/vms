namespace Vms.Work.Data;

/// <summary>A result that was sent.</summary>
public sealed class Submission
{
    public Guid Id { get; set; }

    public Guid JobId { get; set; }

    public Guid JobAssignmentId { get; set; }

    public int RoundNo { get; set; }

    public DateTime SubmittedAt { get; set; }

    public decimal UnitsActual { get; set; }

    public bool IsLate { get; set; }
}
