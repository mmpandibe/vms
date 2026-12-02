using Vms.Security;

namespace Vms.Identity.Data;

/// <summary>Security log of sign-ins.</summary>
public sealed class SignInAttempt
{
    public Guid Id { get; set; }

    /// <summary>The organization subject when the account is unknown.</summary>
    public Guid SubjectId { get; set; }

    public Guid? UserId { get; set; }

    public byte[]? EmailFp { get; set; }

    public DateTime AttemptAt { get; set; }

    public required string ResultCode { get; set; }

    [Pii(DataGroup.Communication)]
    public EncryptedValue? IpEnc { get; set; }
}
