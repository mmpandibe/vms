namespace Vms.Identity.Data;

/// <summary>The ten roles.</summary>
public sealed class Role
{
    public required string RoleCode { get; set; }

    public required string Name { get; set; }

    public bool IsMfaRequired { get; set; }

    public bool IsActive { get; set; }
}
