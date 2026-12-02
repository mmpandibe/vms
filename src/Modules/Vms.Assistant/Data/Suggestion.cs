using Vms.Security;

namespace Vms.Assistant.Data;

public sealed class Suggestion
{
    public Guid Id { get; set; }

    public Guid AgentRunId { get; set; }

    public Guid SubjectId { get; set; }

    [Pii(DataGroup.Communication)]
    public EncryptedValue? ContentEnc { get; set; }

    public required string State { get; set; }

    public Guid? ReviewerUserId { get; set; }

    public DateTime? DecidedAt { get; set; }

    public string? ChangedFields { get; set; }

    public DateTime ExpiresAt { get; set; }
}
