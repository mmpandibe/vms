namespace Vms.Identity.Data;

/// <summary>One-time codes.</summary>
public sealed class RecoveryCode
{
    public Guid Id { get; set; }

    public Guid UserId { get; set; }

    public required byte[] CodeHash { get; set; }

    public DateTime? UsedAt { get; set; }
}
