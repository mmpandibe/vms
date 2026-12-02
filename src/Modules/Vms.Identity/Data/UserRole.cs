namespace Vms.Identity.Data;

/// <summary>Who has which role, with approval.</summary>
public sealed class UserRole
{
    public Guid Id { get; set; }

    public Guid UserId { get; set; }

    public required string RoleCode { get; set; }

    public Guid? BusinessUnitId { get; set; }

    public Guid GrantedByUserId { get; set; }

    public Guid ApprovedByUserId { get; set; }

    public DateTime GrantedAt { get; set; }

    public DateTime? EndedAt { get; set; }
}
