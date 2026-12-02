namespace Vms.Contracts;

/// <summary>What happened. IDs and codes only: never names, contact details or values.</summary>
public sealed record AuditEvent(string Action, string RecordType, Guid? RecordId)
{
    public Guid? ActorUserId { get; init; }

    public string? FieldGroups { get; init; }

    public string? Purpose { get; init; }

    public string Result { get; init; } = "ok";

    public Guid CorrelationId { get; init; }
}

public interface IAuditLog
{
    /// <summary>Adds an entry to the running transaction.</summary>
    Task WriteAsync(AuditEvent entry, CancellationToken ct);

    /// <summary>Checks the chain from the start. Finds changed, removed or inserted entries.</summary>
    Task<AuditCheck> CheckAsync(CancellationToken ct);
}

public sealed record AuditCheck(bool IsIntact, long Entries, long? FirstProblemAt);
