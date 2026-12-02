using System.Collections.Concurrent;
using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Vms.Shared;

namespace Vms.Security.Keys;

/// <summary>Unlocked keys of this process, for a short time.</summary>
internal sealed class KeyCache(TimeProvider clock)
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(2);
    private readonly ConcurrentDictionary<(Guid, DataGroup), (UnlockedKey Key, DateTimeOffset Until)> keys = new();

    public UnlockedKey? Find(Guid subject, DataGroup group)
    {
        if (!keys.TryGetValue((subject, group), out var item))
        {
            return null;
        }

        if (item.Until > clock.GetUtcNow())
        {
            return item.Key;
        }

        keys.TryRemove((subject, group), out _);
        return null;
    }

    public void Add(Guid subject, DataGroup group, UnlockedKey key)
    {
        // A simple limit; keys are cheap to unlock again.
        if (keys.Count > 20_000)
        {
            keys.Clear();
        }

        keys[(subject, group)] = (key, clock.GetUtcNow() + Lifetime);
    }

    public void Remove(Guid subject, DataGroup group) => keys.TryRemove((subject, group), out _);
}

internal sealed class SubjectKeys(KeysDbContext db, IMasterKey master, MasterKeyVersions versions, KeyCache cache, TimeProvider clock) : ISubjectKeys
{
    public async Task<UnlockedKey?> FindAsync(Guid subjectId, DataGroup group, CancellationToken ct)
    {
        if (cache.Find(subjectId, group) is { } cached)
        {
            return cached;
        }

        var code = group.ToString();
        var row = await (from k in db.SubjectKeys.AsNoTracking()
                         join v in db.MasterKeyVersions.AsNoTracking() on k.MasterKeyVersionId equals v.Id
                         where k.SubjectId == subjectId && k.GroupCode == code
                         select new { k.Id, k.WrappedKey, v.VersionNo }).SingleOrDefaultAsync(ct);
        if (row is null)
        {
            return null;
        }

        var key = new UnlockedKey(row.Id, master.Unwrap(row.WrappedKey, row.Id, row.VersionNo));
        cache.Add(subjectId, group, key);
        return key;
    }

    public async Task PreloadAsync(IReadOnlyCollection<Guid> subjectIds, DataGroup group, CancellationToken ct)
    {
        var code = group.ToString();
        foreach (var part in subjectIds.Where(id => cache.Find(id, group) is null).Distinct().Chunk(1000))
        {
            var rows = await (from k in db.SubjectKeys.AsNoTracking()
                              join v in db.MasterKeyVersions.AsNoTracking() on k.MasterKeyVersionId equals v.Id
                              where part.Contains(k.SubjectId) && k.GroupCode == code
                              select new { k.Id, k.SubjectId, k.WrappedKey, v.VersionNo }).ToListAsync(ct);
            foreach (var row in rows)
            {
                cache.Add(row.SubjectId, group, new UnlockedKey(row.Id, master.Unwrap(row.WrappedKey, row.Id, row.VersionNo)));
            }
        }
    }

    public async Task<UnlockedKey> GetOrCreateAsync(Guid subjectId, DataGroup group, CancellationToken ct)
    {
        if (await FindAsync(subjectId, group, ct) is { } existing)
        {
            return existing;
        }

        var code = group.ToString();
        if (await db.DestroyLogs.AnyAsync(d => d.SubjectId == subjectId && d.GroupCode == code, ct))
        {
            throw new PiiUnavailableException("The keys of this person and group were destroyed.") { KeyDestroyed = true };
        }

        var key = new UnlockedKey(SequentialId.Create(clock.GetUtcNow()), RandomNumberGenerator.GetBytes(32));
        var row = new SubjectKey
        {
            Id = key.Id,
            SubjectId = subjectId,
            GroupCode = code,
            WrappedKey = master.Wrap(key.Bytes, key.Id),
            MasterKeyVersionId = await versions.CurrentIdAsync(db, ct),
            CreatedAt = clock.GetUtcNow().UtcDateTime,
        };
        db.SubjectKeys.Add(row);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            // Another request created the same key first; use that one.
            db.Entry(row).State = EntityState.Detached;
            return await FindAsync(subjectId, group, ct) ?? throw new PiiUnavailableException("The key could not be created.");
        }

        cache.Add(subjectId, group, key);
        return key;
    }

    public async Task DestroyAsync(Guid subjectId, DataGroup group, Guid approvedByUserId, Guid? dataRequestId, CancellationToken ct)
    {
        var code = group.ToString();
        var now = clock.GetUtcNow().UtcDateTime;
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        db.DestroyLogs.Add(new DestroyLog
        {
            Id = SequentialId.Create(clock.GetUtcNow()),
            SubjectId = subjectId,
            GroupCode = code,
            DataRequestId = dataRequestId,
            DestroyedAt = now,
            ApprovedByUserId = approvedByUserId,
            KeyBackupExpiresAt = now.AddDays(30),
        });
        await db.SaveChangesAsync(ct);
        await db.SubjectKeys.Where(k => k.SubjectId == subjectId && k.GroupCode == code).ExecuteDeleteAsync(ct);
        await db.FileKeys.Where(k => k.SubjectId == subjectId && k.GroupCode == code).ExecuteDeleteAsync(ct);
        await transaction.CommitAsync(ct);
        cache.Remove(subjectId, group);
    }
}

/// <summary>Keeps the row for the current master key version.</summary>
internal sealed class MasterKeyVersions(IMasterKey master, TimeProvider clock) : IDisposable
{
    private readonly SemaphoreSlim gate = new(1, 1);
    private Guid? currentId;

    public async Task<Guid> CurrentIdAsync(KeysDbContext db, CancellationToken ct)
    {
        if (currentId is { } known)
        {
            return known;
        }

        await gate.WaitAsync(ct);
        try
        {
            var version = master.CurrentVersion;
            var row = await db.MasterKeyVersions.AsNoTracking().SingleOrDefaultAsync(v => v.VersionNo == version, ct);
            if (row is null)
            {
                row = new MasterKeyVersion
                {
                    Id = SequentialId.Create(clock.GetUtcNow()),
                    VersionNo = version,
                    StoreCode = master.StoreCode,
                    StoreReference = "version " + version,
                    CreatedAt = clock.GetUtcNow().UtcDateTime,
                };
                db.MasterKeyVersions.Add(row);
                try
                {
                    await db.SaveChangesAsync(ct);
                }
                catch (DbUpdateException)
                {
                    // Another process was first.
                    db.Entry(row).State = EntityState.Detached;
                    row = await db.MasterKeyVersions.AsNoTracking().SingleAsync(v => v.VersionNo == version, ct);
                }
            }

            currentId = row.Id;
            return row.Id;
        }
        finally
        {
            gate.Release();
        }
    }

    public void Dispose() => gate.Dispose();
}
