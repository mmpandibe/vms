namespace Vms.Security.Keys;

/// <summary>Proof that keys were destroyed.</summary>
public sealed class DestroyLog
{
    public Guid Id { get; set; }

    public Guid SubjectId { get; set; }

    public required string GroupCode { get; set; }

    public Guid? DataRequestId { get; set; }

    public DateTime DestroyedAt { get; set; }

    public Guid ApprovedByUserId { get; set; }

    public DateTime KeyBackupExpiresAt { get; set; }
}
