namespace Vms.Contracts;

public sealed record FeedbackFact(Guid JobId, Guid VendorId, string Type);

public sealed record FeedbackLoop(Guid JobId, DateTime OpenedAt, DateTime ClosedAt);

public interface IFeedbackFacts
{
    Task<IReadOnlyList<FeedbackFact>> OfVendorsAsync(IReadOnlyCollection<Guid> vendors, CancellationToken ct);

    /// <summary>Feedback that was closed in this time.</summary>
    Task<IReadOnlyList<FeedbackLoop>> ClosedAsync(DateTime from, DateTime to, CancellationToken ct);
}
