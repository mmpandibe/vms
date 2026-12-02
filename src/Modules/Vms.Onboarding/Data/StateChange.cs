using Vms.Security;

namespace Vms.Onboarding.Data;

/// <summary>Every step of an application. Rows are only added.</summary>
public sealed class StateChange
{
    public Guid Id { get; set; }

    public Guid ApplicationId { get; set; }

    public Guid SubjectId { get; set; }

    public required string FromState { get; set; }

    public required string ToState { get; set; }

    public Guid ByUserId { get; set; }

    public DateTime ChangedAt { get; set; }

    public string? ReasonCode { get; set; }

    [Pii(DataGroup.Communication)]
    public EncryptedValue? ReasonEnc { get; set; }

    public Guid? AuthorizationDocumentId { get; set; }
}
