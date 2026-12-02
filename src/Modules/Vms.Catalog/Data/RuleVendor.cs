namespace Vms.Catalog.Data;

/// <summary>A vendor of a rule, in its order.</summary>
public sealed class RuleVendor
{
    public Guid Id { get; set; }

    public Guid AllocationRuleId { get; set; }

    public Guid VendorId { get; set; }

    public int Position { get; set; }
}
