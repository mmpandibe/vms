namespace Vms.Security.Keys;

/// <summary>An unlocked key. Keep it only as long as needed.</summary>
public sealed record UnlockedKey(Guid Id, byte[] Bytes)
{
    public override string ToString() => "[key]";
}

/// <summary>One key per person and group.</summary>
public interface ISubjectKeys
{
    Task<UnlockedKey> GetOrCreateAsync(Guid subjectId, DataGroup group, CancellationToken ct);

    Task<UnlockedKey?> FindAsync(Guid subjectId, DataGroup group, CancellationToken ct);

    /// <summary>Unlocks the keys of many people with one query, for lists.</summary>
    Task PreloadAsync(IReadOnlyCollection<Guid> subjectIds, DataGroup group, CancellationToken ct);

    /// <summary>Destroys the person's keys of one group, and their file keys, for good. New keys are refused afterwards.</summary>
    Task DestroyAsync(Guid subjectId, DataGroup group, Guid approvedByUserId, Guid? dataRequestId, CancellationToken ct);
}
