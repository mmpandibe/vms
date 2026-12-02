namespace Vms.Contracts;

/// <summary>A question to the AI layer. Input holds only fields on the purpose's list; others are refused.</summary>
public sealed record AssistRequest(string Purpose, string RecordType, Guid RecordId, Guid SubjectId, Guid UserId, IReadOnlyDictionary<string, string> Input);

public sealed record AssistStart(Guid? Id, string? Problem);

public sealed record SuggestedValue(string Field, string Value, string? Evidence, bool IsUnsure);

/// <summary>States: Requested, Ready, Failed, Accepted, Changed, Rejected, Expired.</summary>
public sealed record AssistAnswer(string State, IReadOnlyList<SuggestedValue> Values);

/// <summary>Suggestions of AI agents. Nothing outside this module changes until a person decides.</summary>
public interface IAssistant
{
    bool IsOn(string purpose);

    /// <summary>Problems: ai-off, ai-limit.</summary>
    Task<AssistStart> StartAsync(AssistRequest request, CancellationToken ct);

    Task<AssistAnswer?> FindAsync(Guid id, Guid subjectId, CancellationToken ct);

    /// <summary>The newest suggestion for this record and purpose.</summary>
    Task<(Guid Id, AssistAnswer Answer)?> LatestAsync(string recordType, Guid recordId, string purpose, CancellationToken ct);

    Task StopAsync(Guid id, Guid subjectId, Guid userId, CancellationToken ct);

    /// <summary>Removes the content of the answer after the form was sent. The log of the call stays.</summary>
    Task ForgetAsync(Guid id, Guid subjectId, CancellationToken ct);

    /// <summary>Records what the person did with the suggestions: Accepted, Changed or Rejected.</summary>
    Task DecideAsync(Guid id, Guid subjectId, Guid userId, string decision, IReadOnlyCollection<string> changedFields, CancellationToken ct);
}
