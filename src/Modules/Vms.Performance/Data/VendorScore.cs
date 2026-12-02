namespace Vms.Performance.Data;

/// <summary>A copy of a score at the time a vendor contested it.</summary>
public sealed class VendorScore
{
    public Guid Id { get; set; }

    public Guid VendorId { get; set; }

    public Guid SubjectId { get; set; }

    public required string ServiceCode { get; set; }

    public byte ComplexityLevel { get; set; }

    public DateOnly PeriodFrom { get; set; }

    public DateOnly PeriodTo { get; set; }

    public int Files { get; set; }

    public int FilesSampled { get; set; }

    public decimal AvailabilityPct { get; set; }

    public decimal TatPct { get; set; }

    public decimal PositivePct { get; set; }

    public decimal NegativePct { get; set; }

    public decimal CustomerNegativePct { get; set; }

    public decimal? TotalScore { get; set; }

    public Guid? ScoreRuleId { get; set; }

    public DateTime CalculatedAt { get; set; }
}
