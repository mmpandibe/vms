using Vms.Security;

namespace Vms.Identity.Data;

/// <summary>Passkeys and authenticator apps.</summary>
public sealed class MfaMethod
{
    public Guid Id { get; set; }

    public Guid UserId { get; set; }

    public Guid SubjectId { get; set; }

    public required string Kind { get; set; }

    [Pii(DataGroup.Communication)]
    public EncryptedValue? SecretEnc { get; set; }

    public byte[]? CredentialIdHash { get; set; }

    /// <summary>Public by design.</summary>
    public byte[]? PublicKey { get; set; }

    /// <summary>The last time step used by an authenticator app, so that a code works once.</summary>
    public long? LastStep { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime? LastUsedAt { get; set; }
}
