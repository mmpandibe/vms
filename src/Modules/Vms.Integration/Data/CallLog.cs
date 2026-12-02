using Vms.Security;

namespace Vms.Integration.Data;

/// <summary>Every call in both directions (INT-03). The body is masked.</summary>
public sealed class CallLog
{
    public Guid Id { get; set; }

    public Guid? ClientId { get; set; }

    public Guid SubjectId { get; set; }

    public required string DirectionCode { get; set; }

    public required string OperationCode { get; set; }

    public string? ExternalId { get; set; }

    public required string ResultCode { get; set; }

    public int HttpStatus { get; set; }

    public int DurationMs { get; set; }

    public Guid CorrelationId { get; set; }

    [Pii(DataGroup.Communication)]
    public EncryptedValue? MaskedBodyEnc { get; set; }

    public DateTime CalledAt { get; set; }
}
