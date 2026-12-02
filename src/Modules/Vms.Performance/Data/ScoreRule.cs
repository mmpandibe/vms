namespace Vms.Performance.Data;

/// <summary>The rule of a customer (KPI-03). Without one the standard formula counts.</summary>
public sealed class ScoreRule
{
    public Guid Id { get; set; }

    public Guid CustomerId { get; set; }

    public int VersionNo { get; set; }

    public int PeriodDays { get; set; }

    public int MinFiles { get; set; }

    public bool OwnFilesOnly { get; set; }

    public decimal WeightTat { get; set; }

    public decimal WeightPositive { get; set; }

    public decimal WeightNegative { get; set; }

    public decimal WeightCustomerNegative { get; set; }

    public DateTime EffectiveFrom { get; set; }

    public Guid ByUserId { get; set; }
}
