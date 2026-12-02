using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Vms.Security.Data;

public static class DbSessionExtensions
{
    /// <summary>Runs the work in a transaction. False when a unique value is already used.</summary>
    public static async Task<bool> TryUniqueAsync(this DbSession session, DbContext db, Func<CancellationToken, Task> work, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(db);
        ArgumentNullException.ThrowIfNull(work);
        try
        {
            await session.RunAsync(
                async token =>
                {
                    await session.JoinAsync(db, token);
                    db.ChangeTracker.Clear();
                    await work(token);
                },
                ct);
            return true;
        }
        catch (DbUpdateException e) when (e.InnerException is SqlException { Number: 2601 or 2627 })
        {
            db.ChangeTracker.Clear();
            return false;
        }
    }
}
