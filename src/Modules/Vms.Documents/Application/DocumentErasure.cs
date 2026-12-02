using Microsoft.EntityFrameworkCore;
using Vms.Documents.Data;
using Vms.Security;
using Vms.Security.Keys;

namespace Vms.Documents.Application;

/// <summary>Files of the groups are removed from the store, with their rows and keys.</summary>
internal sealed class DocumentErasure(DocumentsDbContext db, IFileVault vault, FileStore files) : IErasureStep
{
    public async Task EraseAsync(Guid subjectId, Guid? userId, IReadOnlySet<DataGroup> groups, CancellationToken ct)
    {
        var codes = groups.Select(g => g.ToString()).ToList();
        foreach (var d in await db.Documents.AsNoTracking().Where(x => x.SubjectId == subjectId && codes.Contains(x.GroupCode)).ToListAsync(ct))
        {
            await vault.DestroyAsync(d.FileKeyId, ct);
            files.Remove(d.StorageName);
            await db.Documents.Where(x => x.Id == d.Id).ExecuteDeleteAsync(ct);
        }
    }
}
