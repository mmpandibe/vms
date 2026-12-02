namespace Vms.Integration.Data;

/// <summary>A signature works once.</summary>
public sealed class UsedSignature
{
    public Guid Id { get; set; }

    public Guid ClientId { get; set; }

    public required byte[] SignatureHash { get; set; }

    public DateTime ExpiresAt { get; set; }
}
