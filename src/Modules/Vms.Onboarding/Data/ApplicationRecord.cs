namespace Vms.Onboarding.Data;

/// <summary>One vendor and one service on the way to the active roster.</summary>
public sealed class ApplicationRecord
{
    public Guid Id { get; set; }

    public required string RecordKey { get; set; }

    public Guid VendorId { get; set; }

    public Guid SubjectId { get; set; }

    public Guid UserId { get; set; }

    public required string ServiceCode { get; set; }

    /// <summary>Set when HR passes the application on.</summary>
    public Guid? BusinessUnitId { get; set; }

    public required string Route { get; set; }

    public required string State { get; set; }

    public DateTime StateSince { get; set; }

    public required string PriorityCode { get; set; }

    public Guid? AssigneeUserId { get; set; }

    public DateTime? DueAt { get; set; }

    /// <summary>Who must act now inside a step that several share: BuHead, HrTeam or Vendor.</summary>
    public string? WaitsFor { get; set; }

    /// <summary>Direct route without the questions, when the customer wants it so.</summary>
    public bool IsShortForm { get; set; }

    public bool NeedsContract { get; set; }

    public bool NeedsBank { get; set; }

    /// <summary>Who allowed a Technology Admin to reopen an ended application.</summary>
    public Guid? ReopenAllowedByUserId { get; set; }

    public DateTime? ReopenAllowedAt { get; set; }

    public byte[] RowVersion { get; set; } = [];
}
