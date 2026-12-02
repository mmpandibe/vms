using Microsoft.EntityFrameworkCore;
using Vms.Contracts;
using Vms.Work.Data;
using Vms.Work.Domain;

namespace Vms.Work.Application;

internal sealed class WorkLoad(WorkDbContext db) : IWorkLoad
{
    public async Task<IReadOnlySet<(Guid VendorId, string Service)>> WorkingAsync(IReadOnlyCollection<Guid> vendorIds, CancellationToken ct)
    {
        var result = new HashSet<(Guid, string)>();
        foreach (var part in vendorIds.Chunk(1000))
        {
            var rows = await db.Jobs.AsNoTracking().Where(j => j.VendorId != null && part.Contains(j.VendorId.Value) && (j.State == JobState.Assigned || j.State == JobState.InProgress || j.State == JobState.Returned)).Select(j => new { j.VendorId, j.ServiceCode }).Distinct().ToListAsync(ct);
            result.UnionWith(rows.Select(r => (r.VendorId!.Value, r.ServiceCode)));
        }

        return result;
    }
}
