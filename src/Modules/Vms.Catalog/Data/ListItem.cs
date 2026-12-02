namespace Vms.Catalog.Data;

/// <summary>An item of a list that was added or changed. Items that nobody changed come from the code.</summary>
public sealed class ListItem
{
    public Guid Id { get; set; }

    public required string ListCode { get; set; }

    public required string ItemCode { get; set; }

    public required string Name { get; set; }

    public int SortOrder { get; set; }

    public bool IsActive { get; set; }
}
