namespace Vms.Identity.Data;

/// <summary>Business units.</summary>
public sealed class BusinessUnit
{
    public Guid Id { get; set; }

    public required string Code { get; set; }

    public required string Name { get; set; }

    public Guid? HeadUserId { get; set; }

    public bool IsActive { get; set; }
}
