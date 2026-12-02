using Vms.Security;

namespace Vms.Privacy.Data;

/// <summary>Acceptance and withdrawal (GEN-12).</summary>
public sealed class Consent
{
    public Guid Id { get; set; }

    public Guid SubjectId { get; set; }

    public Guid PolicyVersionId { get; set; }

    public required string Purpose { get; set; }

    public bool IsGiven { get; set; }

    public DateTime GivenAt { get; set; }

    public DateTime? WithdrawnAt { get; set; }

    [Pii(DataGroup.Communication)]
    public EncryptedValue? IpEnc { get; set; }
}
