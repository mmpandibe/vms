namespace Vms.Work.Data;

/// <summary>Why a vendor was chosen, or none. Rules only, no AI.</summary>
public sealed class AllocationLog
{
    public Guid Id { get; set; }

    public Guid JobId { get; set; }

    public int RuleVersion { get; set; }

    /// <summary>Internal vendor ids and capacity only.</summary>
    public required string CandidatesJson { get; set; }

    public Guid? ChosenVendorId { get; set; }

    public DateTime DecidedAt { get; set; }
}
