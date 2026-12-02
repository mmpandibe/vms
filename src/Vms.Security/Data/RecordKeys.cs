using System.Globalization;
using Microsoft.EntityFrameworkCore;

namespace Vms.Security.Data;

/// <summary>Readable keys such as APP-131. For people only, never for permissions.</summary>
public sealed class RecordKeys(SharedDbContext db, DbSession session)
{
    public async Task<string> NextAsync(string prefix, CancellationToken ct)
    {
        await session.JoinAsync(db, ct);

        // One request at a time for each prefix until the transaction ends. Row and range locks alone
        // can deadlock while the first number of a prefix is created.
        await db.Database.ExecuteSqlAsync(
            $"DECLARE @r int, @n nvarchar(100) = N'vms-key-' + {prefix}; EXEC @r = sp_getapplock @Resource=@n, @LockMode='Exclusive', @LockOwner='Transaction', @LockTimeout=15000; IF @r < 0 THROW 50002, 'Numbering is busy.', 1;",
            ct);
        var known = await db.KeyCounters.AsNoTracking().Where(k => k.Prefix == prefix).Select(k => (int?)k.NextNumber).SingleOrDefaultAsync(ct);
        var number = known ?? 1;
        if (known is null)
        {
            var row = new KeyCounter { Prefix = prefix, NextNumber = 2 };
            db.KeyCounters.Add(row);
            await db.SaveChangesAsync(ct);
            db.Entry(row).State = EntityState.Detached;
        }
        else
        {
            await db.KeyCounters.Where(k => k.Prefix == prefix).ExecuteUpdateAsync(u => u.SetProperty(k => k.NextNumber, number + 1), ct);
        }

        return string.Create(CultureInfo.InvariantCulture, $"{prefix}-{number}");
    }
}
