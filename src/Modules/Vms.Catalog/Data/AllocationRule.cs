namespace Vms.Catalog.Data;

/// <summary>How files of a title and service are allocated. The row without an end is the current one.</summary>
public sealed class AllocationRule
{
    public Guid Id { get; set; }

    public Guid TitleId { get; set; }

    public required string ServiceCode { get; set; }

    public required string ModeCode { get; set; }

    public required string PoolCode { get; set; }

    public required string MethodCode { get; set; }

    public required string QcModeCode { get; set; }

    public int? QcEvery { get; set; }

    public int VersionNo { get; set; }

    public DateTime EffectiveFrom { get; set; }

    public DateTime? EffectiveTo { get; set; }

    public Guid SetByUserId { get; set; }
}
