namespace Vms.Catalog.Data;

/// <summary>A day on which nobody works.</summary>
public sealed class Holiday
{
    public Guid Id { get; set; }

    public DateOnly HolidayDate { get; set; }

    public required string Name { get; set; }
}
