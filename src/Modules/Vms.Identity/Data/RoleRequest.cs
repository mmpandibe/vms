namespace Vms.Identity.Data;

/// <summary>A role that one person asks for and another must approve.</summary>
public sealed class RoleRequest
{
    public Guid Id { get; set; }

    public Guid UserId { get; set; }

    public required string RoleCode { get; set; }

    public Guid? BusinessUnitId { get; set; }

    public Guid RequestedByUserId { get; set; }

    public DateTime RequestedAt { get; set; }

    /// <summary>Open, Approved or Refused.</summary>
    public required string State { get; set; }

    public Guid? DecidedByUserId { get; set; }

    public DateTime? DecidedAt { get; set; }
}
