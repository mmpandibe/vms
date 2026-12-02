using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Vms.Catalog.Data;
using Vms.Contracts;
using Vms.Security.Data;
using Vms.Shared;

namespace Vms.Catalog.Application;

public sealed record NewItem(string? Code, string? Name);

public sealed record ItemChange(string? Code, string? Name, bool IsActive);

public sealed record ServiceUnits(IReadOnlyList<string>? Capacity, IReadOnlyList<string>? Billing);

public sealed record NewHoliday(DateOnly? Date, string? Name);

/// <summary>Lists that the Technology Admin edits (GEN-11). Items are retired, never deleted, because records keep their codes.</summary>
internal sealed partial class ListAdmin(CatalogDbContext db, DbSession session, IAuditLog audit, CatalogCache cache, TimeProvider clock)
{
    /// <summary>Lists that stay in code: reasons for an absence hold no health details on purpose, and others steer the program.</summary>
    private static readonly IReadOnlyList<(string Code, string Name)> Editable =
    [
        ("services", "Services"), ("platforms", "Platforms"), ("specializations", "Specializations"), ("styleManuals", "Style manuals"), ("activities", "Activities"), ("currencies", "Currencies"), ("paymentTerms", "Payment terms"),
    ];

    /// <summary>Lists whose name is the code, as in the registration form.</summary>
    private static readonly string[] NamedByText = ["platforms", "specializations", "styleManuals"];

    private DateOnly Today => DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);

    public async Task<object> ListsAsync(CancellationToken ct) => new
    {
        Lists = Editable.Select(l => new
        {
            l.Code,
            l.Name,
            NamedByText = NamedByText.Contains(l.Code),
            Items = cache.Entries(l.Code).Select(e => new
            {
                e.Code,
                e.Name,
                e.IsActive,
                Fixed = e.Code == "OTHER",
                Capacity = l.Code == "services" ? Units("capacityUnits:", e.Code) : null,
                Billing = l.Code == "services" ? Units("billingUnits:", e.Code) : null,
            }),
        }),
        Units = cache.Entries("workUnits").Select(u => new CodeItem(u.Code, u.Name)),
        Holidays = await db.Holidays.AsNoTracking().OrderBy(h => h.HolidayDate).Select(h => new { h.Id, Date = h.HolidayDate, h.Name }).ToListAsync(ct),
    };

    public async Task<string?> AddAsync(ICurrentUser me, string list, NewItem n, CancellationToken ct)
    {
        if (Editable.All(l => l.Code != list))
        {
            return "not-found";
        }

        var name = Tidy(n.Name);
        if (!IsName(name))
        {
            return "setup-name";
        }

        var code = NamedByText.Contains(list) ? name : (n.Code ?? string.Empty).Trim().ToUpperInvariant();
        if (!NamedByText.Contains(list) && !Code().IsMatch(code))
        {
            return "item-code";
        }

        if (cache.Entries(list).Any(e => string.Equals(e.Code, code, StringComparison.OrdinalIgnoreCase) || string.Equals(e.Name, name, StringComparison.OrdinalIgnoreCase)))
        {
            return "item-used";
        }

        var ok = await session.TryUniqueAsync(
            db,
            async token =>
            {
                var id = SequentialId.Create(clock.GetUtcNow());
                db.ListItems.Add(new ListItem { Id = id, ListCode = list, ItemCode = code, Name = name, SortOrder = 1000, IsActive = true });
                if (list == "services")
                {
                    // A new service starts with the units of "Other" and gets its own afterwards.
                    AddUnits("capacityUnits:" + code, Units("capacityUnits:", "OTHER"));
                    AddUnits("billingUnits:" + code, Units("billingUnits:", "OTHER"));
                }

                await db.SaveChangesAsync(token);
                await AuditAsync(me, "list.add", id, list, token);
            },
            ct);
        cache.Forget();
        return ok ? null : "item-used";
    }

    public async Task<string?> ChangeAsync(ICurrentUser me, string list, ItemChange c, CancellationToken ct)
    {
        if (Editable.All(l => l.Code != list) || cache.Entries(list).FirstOrDefault(e => e.Code == c.Code) is not { } entry)
        {
            return "not-found";
        }

        var name = Tidy(c.Name);
        if (!IsName(name))
        {
            return "setup-name";
        }

        if (entry.Code == "OTHER")
        {
            return "item-fixed";
        }

        if (cache.Entries(list).Any(e => e.Code != entry.Code && string.Equals(e.Name, name, StringComparison.OrdinalIgnoreCase)))
        {
            return "item-used";
        }

        if (!c.IsActive && cache.Entries(list).Count(e => e.IsActive) == 1)
        {
            return "item-last";
        }

        await session.RunAsync(
            async token =>
            {
                await session.JoinAsync(db, token);
                db.ChangeTracker.Clear();
                var row = await db.ListItems.SingleOrDefaultAsync(i => i.ListCode == list && i.ItemCode == entry.Code, token);
                if (row is null)
                {
                    row = new ListItem { Id = SequentialId.Create(clock.GetUtcNow()), ListCode = list, ItemCode = entry.Code, Name = name, SortOrder = entry.Order };
                    db.ListItems.Add(row);
                }

                row.Name = name;
                row.IsActive = c.IsActive;
                await db.SaveChangesAsync(token);
                await AuditAsync(me, "list.change", row.Id, list, token);
            },
            ct);
        cache.Forget();
        return null;
    }

    /// <summary>What a service is counted in, for the capacity and for the rate.</summary>
    public async Task<string?> SetUnitsAsync(ICurrentUser me, string service, ServiceUnits u, CancellationToken ct)
    {
        var known = cache.Entries("workUnits").Select(e => e.Code).ToHashSet();
        if (cache.Entries("services").All(e => e.Code != service))
        {
            return "not-found";
        }

        if (u.Capacity is not { Count: > 0 } capacity || u.Billing is not { Count: > 0 } billing || capacity.Concat(billing).Any(x => !known.Contains(x)))
        {
            return "units-choose";
        }

        await session.RunAsync(
            async token =>
            {
                await session.JoinAsync(db, token);
                db.ChangeTracker.Clear();
                foreach (var (list, wanted) in new[] { ("capacityUnits:" + service, capacity), ("billingUnits:" + service, billing) })
                {
                    await db.ListItems.Where(i => i.ListCode == list).ExecuteDeleteAsync(token);
                    foreach (var entry in cache.Entries("workUnits"))
                    {
                        db.ListItems.Add(new ListItem { Id = SequentialId.Create(clock.GetUtcNow()), ListCode = list, ItemCode = entry.Code, Name = entry.Name, SortOrder = entry.Order, IsActive = wanted.Contains(entry.Code) });
                    }
                }

                await db.SaveChangesAsync(token);
                await AuditAsync(me, "list.units", null, service, token);
            },
            ct);
        cache.Forget();
        return null;
    }

    public async Task<string?> AddHolidayAsync(ICurrentUser me, NewHoliday n, CancellationToken ct)
    {
        var name = Tidy(n.Name);
        if (n.Date is not { } date || date < Today.AddYears(-1) || date > Today.AddYears(3))
        {
            return "date";
        }

        if (!IsName(name))
        {
            return "setup-name";
        }

        var id = SequentialId.Create(clock.GetUtcNow());
        var ok = await session.TryUniqueAsync(
            db,
            async token =>
            {
                db.Holidays.Add(new Holiday { Id = id, HolidayDate = date, Name = name });
                await db.SaveChangesAsync(token);
                await AuditAsync(me, "holiday.add", id, null, token);
            },
            ct);
        cache.Forget();
        return ok ? null : "holiday-used";
    }

    public async Task<bool> RemoveHolidayAsync(ICurrentUser me, Guid id, CancellationToken ct)
    {
        var ok = false;
        await session.RunAsync(
            async token =>
            {
                await session.JoinAsync(db, token);
                ok = await db.Holidays.Where(h => h.Id == id).ExecuteDeleteAsync(token) == 1;
                if (ok)
                {
                    await AuditAsync(me, "holiday.remove", id, null, token);
                }
            },
            ct);
        cache.Forget();
        return ok;
    }

    private static string Tidy(string? value) => string.Join(' ', (value ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries));

    /// <summary>Commas separate chosen items in the form, so a name has none.</summary>
    private static bool IsName(string value) => value.Length is >= 1 and <= 80 && !value.Any(c => char.IsControl(c) || c is ',' or ';' or '<' or '>');

    private List<string> Units(string list, string service) => [.. cache.Entries(list + service).Where(e => e.IsActive).Select(e => e.Code)];

    private void AddUnits(string list, List<string> wanted)
    {
        foreach (var e in cache.Entries("workUnits"))
        {
            db.ListItems.Add(new ListItem { Id = SequentialId.Create(clock.GetUtcNow()), ListCode = list, ItemCode = e.Code, Name = e.Name, SortOrder = e.Order, IsActive = wanted.Contains(e.Code) });
        }
    }

    private Task AuditAsync(ICurrentUser me, string action, Guid? id, string? list, CancellationToken ct) => audit.WriteAsync(new AuditEvent(action, "catalog.CodeItem", id) { ActorUserId = me.UserId, Purpose = list }, ct);

    [GeneratedRegex("^[A-Z0-9][A-Z0-9_-]{0,19}$")]
    private static partial Regex Code();
}
