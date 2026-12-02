using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Vms.Security.Data;

/// <summary>Reads of any module take part in the running transaction of the request. Changes join it explicitly.</summary>
internal sealed class JoinInterceptor(DbSession session) : DbCommandInterceptor
{
    public override InterceptionResult<DbDataReader> ReaderExecuting(DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result)
    {
        Join(command);
        return result;
    }

    public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
    {
        Join(command);
        return ValueTask.FromResult(result);
    }

    public override InterceptionResult<object> ScalarExecuting(DbCommand command, CommandEventData eventData, InterceptionResult<object> result)
    {
        Join(command);
        return result;
    }

    public override ValueTask<InterceptionResult<object>> ScalarExecutingAsync(DbCommand command, CommandEventData eventData, InterceptionResult<object> result, CancellationToken cancellationToken = default)
    {
        Join(command);
        return ValueTask.FromResult(result);
    }

    private void Join(DbCommand command) => command.Transaction ??= session.Current;
}
