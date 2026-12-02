using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Vms.Shared;

namespace Vms.Security.Keys;

/// <summary>Unlocked fingerprint keys. They live as long as the process.</summary>
internal sealed class FingerprintKeyCache
{
    public ConcurrentDictionary<FingerprintField, byte[]> Keys { get; } = new();
}

internal sealed class Fingerprints(KeysDbContext db, IMasterKey master, MasterKeyVersions versions, FingerprintKeyCache cache, TimeProvider clock) : IFingerprints
{
    public Task<byte[]> ComputeAsync(FingerprintField field, string value, CancellationToken ct) =>
        ComputeRawAsync(field, Encoding.UTF8.GetBytes(Normalize(field, value)), ct);

    public async Task<byte[]> ComputeRawAsync(FingerprintField field, byte[] value, CancellationToken ct) =>
        HMACSHA256.HashData(await KeyAsync(field, ct), value);

    internal static string Normalize(FingerprintField field, string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        var text = value.Trim().Normalize(NormalizationForm.FormKC);
        return field switch
        {
            FingerprintField.Email or FingerprintField.Pan => text.ToUpperInvariant(),
            FingerprintField.Phone => string.Concat(text.Where(c => char.IsAsciiDigit(c) || c == '+')),
            _ => text,
        };
    }

    private async Task<byte[]> KeyAsync(FingerprintField field, CancellationToken ct)
    {
        if (cache.Keys.TryGetValue(field, out var known))
        {
            return known;
        }

        if (await LoadAsync(field, ct) is { } existing)
        {
            return cache.Keys.GetOrAdd(field, existing);
        }

        var id = SequentialId.Create(clock.GetUtcNow());
        var key = RandomNumberGenerator.GetBytes(32);
        var row = new FingerprintKey
        {
            Id = id,
            FieldType = field.ToString(),
            VersionNo = 1,
            WrappedKey = master.Wrap(key, id),
            MasterKeyVersionId = await versions.CurrentIdAsync(db, ct),
            CreatedAt = clock.GetUtcNow().UtcDateTime,
        };
        db.FingerprintKeys.Add(row);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            db.Entry(row).State = EntityState.Detached;
            key = await LoadAsync(field, ct) ?? throw new PiiUnavailableException("The fingerprint key could not be created.");
        }

        return cache.Keys.GetOrAdd(field, key);
    }

    private async Task<byte[]?> LoadAsync(FingerprintField field, CancellationToken ct)
    {
        var type = field.ToString();
        var row = await (from k in db.FingerprintKeys.AsNoTracking()
                         join v in db.MasterKeyVersions.AsNoTracking() on k.MasterKeyVersionId equals v.Id
                         where k.FieldType == type && k.VersionNo == 1
                         select new { k.Id, k.WrappedKey, v.VersionNo }).SingleOrDefaultAsync(ct);
        return row is null ? null : master.Unwrap(row.WrappedKey, row.Id, row.VersionNo);
    }
}
