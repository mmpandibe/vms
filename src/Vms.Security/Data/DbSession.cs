using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Vms.Security.Data;

/// <summary>
/// One connection and one transaction per request, shared by the modules, so that a change and
/// its audit entry are saved together or not at all.
/// </summary>
public sealed class DbSession(string connectionString) : IAsyncDisposable
{
    private SqlTransaction? transaction;

    public SqlConnection Connection { get; } = new(connectionString);

    internal SqlTransaction? Current => transaction;

    /// <summary>Runs the work in one transaction. Work inside a running transaction joins it.</summary>
    public async Task RunAsync(Func<CancellationToken, Task> work, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(work);
        if (transaction is not null)
        {
            await work(ct);
            return;
        }

        if (Connection.State != System.Data.ConnectionState.Open)
        {
            await Connection.OpenAsync(ct);
        }

        transaction = (SqlTransaction)await Connection.BeginTransactionAsync(ct);
        try
        {
            await work(ct);
            await transaction.CommitAsync(ct);
        }
        finally
        {
            await transaction.DisposeAsync();
            transaction = null;
        }
    }

    /// <summary>Puts a module's context into the running transaction.</summary>
    public async Task<T> JoinAsync<T>(T context, CancellationToken ct)
        where T : DbContext
    {
        ArgumentNullException.ThrowIfNull(context);
        if (transaction is null)
        {
            throw new InvalidOperationException("No transaction is running.");
        }

        await context.Database.UseTransactionAsync(transaction, ct);
        return context;
    }

    public async ValueTask DisposeAsync()
    {
        if (transaction is not null)
        {
            await transaction.DisposeAsync();
        }

        await Connection.DisposeAsync();
    }
}
