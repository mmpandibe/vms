using System.Collections.Frozen;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Vms.Catalog.Data;
using Vms.Contracts;

namespace Vms.Catalog.Application;

/// <summary>Lists and holidays are read everywhere and change seldom. Each server reads them again after a minute, or at once after a change made on it.</summary>
internal sealed class CatalogCache(IConfiguration configuration, TimeProvider clock)
{
    private static readonly TimeSpan Keep = TimeSpan.FromMinutes(1);
    private readonly Lock gate = new();
    private Content? content;
    private DateTimeOffset readAt;
    private int changes;

    public IReadOnlySet<DateOnly> Holidays => Read().Holidays;

    public IReadOnlyList<ListEntry> Entries(string list) => Read().Lists.GetValueOrDefault(list, []);

    public IReadOnlyCollection<string> ListNames => Read().Lists.Keys;

    public void Forget()
    {
        lock (gate)
        {
            content = null;
            changes++;
        }
    }

    private Content Read()
    {
        int before;
        lock (gate)
        {
            if (content is { } known && clock.GetUtcNow() - readAt < Keep)
            {
                return known;
            }

            before = changes;
        }

        // Read outside the lock. A change in the meantime makes this reading good for this call only.
        var fresh = Load();
        lock (gate)
        {
            if (before == changes)
            {
                content = fresh;
                readAt = clock.GetUtcNow();
            }
        }

        return fresh;
    }

    private Content Load()
    {
        // A connection of its own: the lists are also asked for in the middle of other work.
        using var db = new CatalogDbContext(new DbContextOptionsBuilder<CatalogDbContext>().UseSqlServer(configuration.GetConnectionString("Vms")).Options);
        var rows = db.ListItems.AsNoTracking().ToList();
        var lists = PlaceholderLists.All.Concat(rows.Select(r => r.ListCode)).Distinct().ToDictionary(list => list, list => Merge(list, rows));
        return new Content(lists.ToFrozenDictionary(), db.Holidays.AsNoTracking().Select(h => h.HolidayDate).ToHashSet());
    }

    /// <summary>The list of the code, with what was changed or added. "Other" stays at the end.</summary>
    private static IReadOnlyList<ListEntry> Merge(string list, List<ListItem> rows)
    {
        var changed = rows.Where(r => r.ListCode == list).ToDictionary(r => r.ItemCode);
        var first = PlaceholderLists.Get(list).Select((i, n) => changed.Remove(i.Code, out var c) ? new ListEntry(i.Code, c.Name, c.IsActive, c.SortOrder) : new ListEntry(i.Code, i.Name, true, n));
        return [.. first.Concat(changed.Values.Select(c => new ListEntry(c.ItemCode, c.Name, c.IsActive, c.SortOrder))).OrderBy(e => e.Code == "OTHER").ThenBy(e => e.Order).ThenBy(e => e.Name, StringComparer.OrdinalIgnoreCase)];
    }

    private sealed record Content(FrozenDictionary<string, IReadOnlyList<ListEntry>> Lists, HashSet<DateOnly> Holidays);
}

internal sealed record ListEntry(string Code, string Name, bool IsActive, int Order);

internal sealed class CodeLists(CatalogCache cache) : ICodeLists
{
    public IReadOnlyList<CodeItem> Get(string list) => [.. cache.Entries(list).Where(e => e.IsActive).Select(e => new CodeItem(e.Code, e.Name))];

    public string Name(string list, string code) => cache.Entries(list).FirstOrDefault(e => e.Code == code)?.Name ?? code;
}
