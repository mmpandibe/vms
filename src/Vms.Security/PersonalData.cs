using System.Data;
using System.Data.Common;
using System.Reflection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.DependencyInjection;
using Vms.Security.Data;

namespace Vms.Security;

/// <summary>Removes a person's data of some groups in one module, beyond the encrypted columns: accounts, files, states.</summary>
public interface IErasureStep
{
    Task EraseAsync(Guid subjectId, Guid? userId, IReadOnlySet<DataGroup> groups, CancellationToken ct);
}

/// <summary>A place where readable data of a person is left.</summary>
public sealed record Finding(string Table, string Group, int Rows);

/// <summary>
/// Every row that carries a SubjectId, in every module. Export reads them all (access requests),
/// Erase empties the encrypted columns of some groups and their fingerprints (PRV-03), and Scan checks that nothing is left.
/// </summary>
public sealed class PersonalData(IServiceProvider services, IPiiProtector pii, DbSession session)
{
    public const string Deleted = "[deleted]";

    private static readonly string[] Hidden = ["PasswordHash", "SecurityStamp", "RowVersion"];

    /// <summary>Table, then rows with column names and readable values. Hashes, fingerprints and keys are left out.</summary>
    public async Task<Dictionary<string, List<Dictionary<string, string?>>>> ExportAsync(Guid subjectId, CancellationToken ct)
    {
        var result = new Dictionary<string, List<Dictionary<string, string?>>>(StringComparer.Ordinal);
        foreach (var (db, table) in Tables())
        {
            var rows = new List<Dictionary<string, string?>>();
            var connection = db.Database.GetDbConnection();
            await db.Database.OpenConnectionAsync(ct);
            await using var command = connection.CreateCommand();
            command.CommandText = $"SELECT * FROM {table.Sql} WHERE [SubjectId] = @subject";
            Parameter(command, subjectId);
            var raw = new List<Dictionary<string, object?>>();
            await using (var reader = await command.ExecuteReaderAsync(ct))
            {
                while (await reader.ReadAsync(ct))
                {
                    raw.Add(Enumerable.Range(0, reader.FieldCount).ToDictionary(reader.GetName, i => reader.IsDBNull(i) ? null : reader.GetValue(i), StringComparer.Ordinal));
                }
            }

            foreach (var values in raw)
            {
                var row = new Dictionary<string, string?>(StringComparer.Ordinal);
                var rowId = table.Key is { } key && values.GetValueOrDefault(key) is Guid id ? id : Guid.Empty;
                foreach (var column in table.Columns.Where(c => !c.IsSecret))
                {
                    var value = values.GetValueOrDefault(column.Name);
                    row[column.Name] = column.Group is { } group
                        ? value is byte[] bytes ? await ReadAsync(bytes, new PiiLocation(table.Name, column.Name, rowId, subjectId, group), ct) : null
                        : value switch { null => null, DateTime d => d.ToString("O", System.Globalization.CultureInfo.InvariantCulture), IFormattable f => f.ToString(null, System.Globalization.CultureInfo.InvariantCulture), _ => value.ToString() };
                }

                rows.Add(row);
            }

            if (rows.Count > 0)
            {
                result[table.Name] = rows;
            }
        }

        return result;
    }

    /// <summary>Empties the encrypted columns of these groups, and their fingerprints, in one transaction. Destroy the keys first.</summary>
    public Task EraseAsync(Guid subjectId, IReadOnlySet<DataGroup> groups, CancellationToken ct) => session.RunAsync(
        async token =>
        {
            foreach (var (db, table) in Tables())
            {
                var sets = new List<string>();
                foreach (var column in table.Columns.Where(c => c.Group is { } g && groups.Contains(g)))
                {
                    sets.Add($"[{column.Name}] = {(column.IsNullable ? "NULL" : "0x")}");
                    if (table.Columns.FirstOrDefault(c => c.Name == column.Name[..^3] + "Fp") is { } print)
                    {
                        // A random value cannot be found by a search, and a unique index stays valid.
                        sets.Add($"[{print.Name}] = {(print.IsNullable ? "NULL" : "CRYPT_GEN_RANDOM(32)")}");
                    }
                }

                if (sets.Count > 0)
                {
                    await session.JoinAsync(db, token);
                    // Table and column names come from the model, never from input. The person is a parameter.
                    var sql = "UPDATE " + table.Sql + " SET " + string.Join(", ", sets) + " WHERE [SubjectId] = {0}";
#pragma warning disable EF1002
                    await db.Database.ExecuteSqlRawAsync(sql, [subjectId], token);
#pragma warning restore EF1002
                }
            }
        },
        ct);

    /// <summary>Rows that still hold a value of these groups.</summary>
    public async Task<IReadOnlyList<Finding>> ScanAsync(Guid subjectId, IReadOnlySet<DataGroup> groups, CancellationToken ct)
    {
        var found = new List<Finding>();
        foreach (var (db, table) in Tables())
        {
            foreach (var group in table.Columns.Where(c => c.Group is { } g && groups.Contains(g)).GroupBy(c => c.Group!.Value))
            {
                var any = string.Join(" OR ", group.Select(c => $"DATALENGTH([{c.Name}]) > 0"));
                var connection = db.Database.GetDbConnection();
                await db.Database.OpenConnectionAsync(ct);
                await using var command = connection.CreateCommand();
                command.CommandText = $"SELECT COUNT(*) FROM {table.Sql} WHERE [SubjectId] = @subject AND ({any})";
                Parameter(command, subjectId);
                var rows = Convert.ToInt32(await command.ExecuteScalarAsync(ct), System.Globalization.CultureInfo.InvariantCulture);
                if (rows > 0)
                {
                    found.Add(new Finding(table.Name, group.Key.ToString(), rows));
                }
            }
        }

        return found;
    }

    private static void Parameter(DbCommand command, Guid subjectId)
    {
        var p = command.CreateParameter();
        p.ParameterName = "@subject";
        p.DbType = DbType.Guid;
        p.Value = subjectId;
        command.Parameters.Add(p);
    }

    private async Task<string> ReadAsync(byte[] bytes, PiiLocation place, CancellationToken ct)
    {
        try
        {
            return bytes.Length == 0 ? Deleted : await pii.UnprotectAsync(new EncryptedValue(bytes), place, ct);
        }
        catch (PiiUnavailableException)
        {
            return Deleted;
        }
    }

    private IEnumerable<(VmsDbContext Db, TableInfo Table)> Tables()
    {
        foreach (var db in services.GetServices<VmsDbContext>())
        {
            foreach (var entity in db.Model.GetEntityTypes())
            {
                if (entity.GetTableName() is not { } name || entity.FindProperty("SubjectId") is null)
                {
                    continue;
                }

                var store = StoreObjectIdentifier.Table(name, entity.GetSchema());
                var columns = entity.GetProperties().Select(p => new ColumnInfo(
                    p.GetColumnName(store) ?? p.Name,
                    p.IsNullable,
                    p.PropertyInfo?.GetCustomAttribute<PiiAttribute>()?.Group,
                    p.ClrType == typeof(byte[]) || Hidden.Contains(p.Name) || p.Name.EndsWith("Hash", StringComparison.Ordinal))).ToList();
                var key = entity.FindPrimaryKey()?.Properties is [{ ClrType: var t } single] && t == typeof(Guid) ? single.GetColumnName(store) : null;
                yield return (db, new TableInfo($"{entity.GetSchema()}.{name}", $"[{entity.GetSchema()}].[{name}]", key, columns));
            }
        }
    }

    private sealed record ColumnInfo(string Name, bool IsNullable, DataGroup? Group, bool IsSecret);

    private sealed record TableInfo(string Name, string Sql, string? Key, IReadOnlyList<ColumnInfo> Columns);
}
