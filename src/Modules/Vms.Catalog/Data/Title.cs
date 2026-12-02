namespace Vms.Catalog.Data;

/// <summary>A journal, book or other title of a customer.</summary>
public sealed class Title
{
    public Guid Id { get; set; }

    public Guid CustomerId { get; set; }

    public required string ActivityCode { get; set; }

    public required string Code { get; set; }

    public required string Name { get; set; }

    public byte ComplexityLevel { get; set; }

    public Guid PmUserId { get; set; }

    public Guid? AccountManagerUserId { get; set; }

    public string? ThresholdUnitCode { get; set; }

    public decimal? ThresholdValue { get; set; }

    public bool IsActive { get; set; }

    public byte[] RowVersion { get; set; } = [];
}
