using Microsoft.EntityFrameworkCore;
using Vms.Contracts;
using Vms.Feedback.Data;

namespace Vms.Feedback.Application;

internal sealed class FeedbackFacts(FeedbackDbContext db) : IFeedbackFacts
{
    public async Task<IReadOnlyList<FeedbackFact>> OfVendorsAsync(IReadOnlyCollection<Guid> vendors, CancellationToken ct)
    {
        var result = new List<FeedbackFact>();
        foreach (var part in vendors.Distinct().Chunk(1000))
        {
            result.AddRange(await db.Threads.AsNoTracking().Where(t => part.Contains(t.VendorId)).Select(t => new FeedbackFact(t.JobId, t.VendorId, t.TypeCode)).ToListAsync(ct));
        }

        return result;
    }

    public async Task<IReadOnlyList<FeedbackLoop>> ClosedAsync(DateTime from, DateTime to, CancellationToken ct) =>
        await db.Threads.AsNoTracking().Where(t => t.ClosedAt != null && t.ClosedAt >= from && t.ClosedAt <= to).Select(t => new FeedbackLoop(t.JobId, t.OpenedAt, t.ClosedAt!.Value)).ToListAsync(ct);
}
