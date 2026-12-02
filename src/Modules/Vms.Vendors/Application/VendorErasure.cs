using Microsoft.EntityFrameworkCore;
using Vms.Security;
using Vms.Vendors.Data;

namespace Vms.Vendors.Application;

/// <summary>Drafts go, and the vendor is marked as erased.</summary>
internal sealed class VendorErasure(VendorsDbContext db) : IErasureStep
{
    public async Task EraseAsync(Guid subjectId, Guid? userId, IReadOnlySet<DataGroup> groups, CancellationToken ct)
    {
        if (!groups.Contains(DataGroup.Profile))
        {
            return;
        }

        await db.Drafts.Where(d => d.SubjectId == subjectId).ExecuteDeleteAsync(ct);
        await db.Vendors.Where(v => v.SubjectId == subjectId).ExecuteUpdateAsync(u => u.SetProperty(v => v.State, "Erased"), ct);
    }
}
