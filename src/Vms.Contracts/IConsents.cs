namespace Vms.Contracts;

public interface IConsents
{
    /// <summary>Records, in the running transaction, that the person accepted the current policies.</summary>
    Task RecordAsync(Guid subjectId, string purpose, DateTimeOffset givenAt, string? ip, CancellationToken ct);

    /// <summary>True when the person allowed this use and has not taken it back.</summary>
    Task<bool> HasAsync(Guid subjectId, string purpose, CancellationToken ct);

    /// <summary>True when a current policy has not been accepted yet.</summary>
    Task<bool> MustAcceptAsync(Guid subjectId, CancellationToken ct);
}
