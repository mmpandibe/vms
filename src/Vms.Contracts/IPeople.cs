namespace Vms.Contracts;

/// <summary>Names of staff for lists of other modules, already cut to what the reader may see.</summary>
public interface IPeople
{
    Task<IReadOnlyDictionary<Guid, string>> NamesAsync(Guid readerUserId, IReadOnlyCollection<Guid> userIds, CancellationToken ct);
}
