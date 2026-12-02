namespace Vms.Catalog.Data;

/// <summary>A customer organization. It belongs to one business unit.</summary>
public sealed class Customer
{
    public Guid Id { get; set; }

    public Guid BusinessUnitId { get; set; }

    public required string Code { get; set; }

    public required string Name { get; set; }

    public bool IsActive { get; set; }

    public byte[] RowVersion { get; set; } = [];
}
