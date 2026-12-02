using Vms.Security;

namespace Vms.Identity.Data;

/// <summary>A sign-up that waits for its email code. It becomes a user only when the code is entered.</summary>
public sealed class PendingSignUp
{
    public Guid Id { get; set; }

    public Guid SubjectId { get; set; }

    [Pii(DataGroup.Profile)]
    public required EncryptedValue EmailEnc { get; set; }

    public required byte[] EmailFp { get; set; }

    public required string PasswordHash { get; set; }

    [Pii(DataGroup.Profile)]
    public required EncryptedValue DetailsEnc { get; set; }

    [Pii(DataGroup.Communication)]
    public EncryptedValue? IpEnc { get; set; }

    public required byte[] CodeHash { get; set; }

    public int Attempts { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime ExpiresAt { get; set; }
}
