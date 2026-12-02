namespace Vms.Identity.Data;

/// <summary>Email verification and reset codes.</summary>
public sealed class EmailCode
{
    public Guid Id { get; set; }

    public required byte[] EmailFp { get; set; }

    public Guid? UserId { get; set; }

    public required byte[] CodeHash { get; set; }

    public required string Purpose { get; set; }

    public DateTime ExpiresAt { get; set; }

    public int Attempts { get; set; }

    public DateTime? UsedAt { get; set; }
}
