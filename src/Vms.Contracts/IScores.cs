namespace Vms.Contracts;

public interface IScores
{
    /// <summary>The scores of these vendors in a service and level, by the rule of the customer. A vendor with too few files has none.</summary>
    Task<IReadOnlyDictionary<Guid, decimal>> OfAsync(IReadOnlyCollection<Guid> vendors, string service, byte level, Guid customer, CancellationToken ct);
}
