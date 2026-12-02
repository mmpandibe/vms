using System.Buffers.Binary;
using System.Data;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Vms.Audit.Data;
using Vms.Contracts;
using Vms.Security.Data;
using Vms.Security.Keys;
using Vms.Shared;

namespace Vms.Audit.Application;

/// <summary>
/// Each entry carries a keyed hash of its own content and of the entry before it. The key is
/// outside this database, so someone who can write here cannot rebuild the chain.
/// </summary>
internal sealed class AuditLog(AuditDbContext db, DbSession session, IFingerprints hashes, TimeProvider clock) : IAuditLog
{
    private static readonly byte[] Start = new byte[32];

    public async Task WriteAsync(AuditEvent entry, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(entry);
        await session.JoinAsync(db, ct);

        // One writer at a time until the transaction ends, so that the order is certain.
        await db.Database.ExecuteSqlRawAsync(
            "DECLARE @r int; EXEC @r = sp_getapplock @Resource='vms-audit', @LockMode='Exclusive', @LockOwner='Transaction', @LockTimeout=15000; IF @r < 0 THROW 50001, 'The audit log is busy.', 1;",
            ct);
        var previous = await db.Entries.AsNoTracking().OrderByDescending(e => e.EntryNo).Select(e => e.EntryHash).FirstOrDefaultAsync(ct) ?? Start;
        var at = clock.GetUtcNow().UtcDateTime;
        var row = new Entry
        {
            // datetime2(3) keeps milliseconds, so the hash uses the same precision.
            EntryAt = new DateTime(at.Ticks - (at.Ticks % TimeSpan.TicksPerMillisecond), DateTimeKind.Utc),
            ActorUserId = entry.ActorUserId,
            ActionCode = entry.Action,
            RecordType = entry.RecordType,
            RecordId = entry.RecordId,
            FieldGroups = entry.FieldGroups,
            PurposeCode = entry.Purpose,
            ResultCode = entry.Result,
            CorrelationId = entry.CorrelationId,
            PreviousHash = previous,
            EntryHash = Start,
        };
        row.EntryHash = await HashAsync(row, ct);
        db.Entries.Add(row);
        await db.SaveChangesAsync(ct);
        db.Entry(row).State = EntityState.Detached;
    }

    public async Task<AuditCheck> CheckAsync(CancellationToken ct)
    {
        AuditCheck result = new(true, 0, null);
        await session.RunAsync(
            async token =>
            {
                await session.JoinAsync(db, token);
                var before = Start;
                long count = 0;
                long? first = null, last = null, problem = null;
                await foreach (var row in db.Entries.AsNoTracking().OrderBy(e => e.EntryNo).AsAsyncEnumerable().WithCancellation(token))
                {
                    count++;
                    first ??= row.EntryNo;
                    last = row.EntryNo;
                    var expected = await HashAsync(row, token);
                    if (!CryptographicOperations.FixedTimeEquals(row.PreviousHash, before)
                        || !CryptographicOperations.FixedTimeEquals(row.EntryHash, expected))
                    {
                        problem ??= row.EntryNo;
                    }

                    before = row.EntryHash;
                }

                // Entries that an earlier check saw must still be there; this finds a cut-off end.
                var seen = await db.ChainChecks.AsNoTracking().MaxAsync(c => (long?)c.ToEntryNo, token);
                if (problem is null && seen > (last ?? 0))
                {
                    problem = (last ?? 0) + 1;
                }

                result = new AuditCheck(problem is null, count, problem);
                if (last is not null)
                {
                    db.ChainChecks.Add(new ChainCheck
                    {
                        Id = SequentialId.Create(clock.GetUtcNow()),
                        FromEntryNo = first ?? 0,
                        ToEntryNo = last.Value,
                        IsIntact = result.IsIntact,
                        CheckedAt = clock.GetUtcNow().UtcDateTime,
                    });
                    await db.SaveChangesAsync(token);
                }
            },
            ct);
        return result;
    }

    private Task<byte[]> HashAsync(Entry e, CancellationToken ct)
    {
        using var stream = new MemoryStream();
        stream.Write(e.PreviousHash);
        Span<byte> length = stackalloc byte[4];
        string?[] parts =
        [
            e.EntryAt.ToString("O", CultureInfo.InvariantCulture), e.ActorUserId?.ToString("N"), e.ActionCode, e.RecordType,
            e.RecordId?.ToString("N"), e.FieldGroups, e.PurposeCode, e.ResultCode, e.CorrelationId.ToString("N"),
        ];
        foreach (var part in parts)
        {
            // -1 marks "empty" so that it differs from "".
            var bytes = part is null ? [] : Encoding.UTF8.GetBytes(part);
            BinaryPrimitives.WriteInt32BigEndian(length, part is null ? -1 : bytes.Length);
            stream.Write(length);
            stream.Write(bytes);
        }

        return hashes.ComputeRawAsync(FingerprintField.AuditChain, stream.ToArray(), ct);
    }
}
