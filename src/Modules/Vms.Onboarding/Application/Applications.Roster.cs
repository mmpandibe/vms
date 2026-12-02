using Microsoft.EntityFrameworkCore;
using Vms.Contracts;
using Vms.Onboarding.Data;
using Vms.Onboarding.Domain;

namespace Vms.Onboarding.Application;

/// <summary>Status: standby, working, unavailable or empty for all.</summary>
public sealed record RosterSearch(string? Text, string? Status, string? Service, int? Page);

public sealed record AbsenceBody(DateOnly? From, DateOnly? To);

/// <summary>Vendors that are ready for work (ONB-05).</summary>
public sealed partial class Applications
{
    public async Task<object> RosterAsync(ICurrentUser me, RosterSearch q, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        ArgumentNullException.ThrowIfNull(q);
        var all = await (await VisibleAsync(me, ct)).Where(a => a.State == AppState.Active).ToListAsync(ct);
        var vendorIds = all.Select(r => r.VendorId).Distinct().ToList();
        var lines = await details.LinesAsync(me.UserId, vendorIds, ct);
        var facts = await setup.RosterAsync(vendorIds, ct);
        var working = await load.WorkingAsync(vendorIds, ct);
        var unitNames = (await units.ListAsync(ct)).ToDictionary(u => u.Id, u => u.Name);
        var seesDates = await permissions.FieldAsync(me.UserId, "VM-019", ct) is 'F' or 'E' or 'V';
        var seesReason = await permissions.FieldAsync(me.UserId, "VM-020", ct) is 'F' or 'E' or 'V';
        var mayEdit = await MayAsync(me, "roster.absence", ct);
        var today = DateOnly.FromDateTime(Now);
        var text = q.Text?.Trim();
        bool Has(string? value) => value?.Contains(text!, StringComparison.OrdinalIgnoreCase) == true;
        var rows = all.Select(r =>
            {
                var f = facts.GetValueOrDefault(r.VendorId);
                var away = f?.Absences.FirstOrDefault(a => a.From <= today && a.To >= today);

                return (Row: r, lines.GetValueOrDefault(r.VendorId)?.Name, Service: ServiceName(r.ServiceCode), Facts: f, Status: away is not null ? "unavailable" : working.Contains((r.VendorId, r.ServiceCode)) ? "working" : "standby");
            })
            .Where(r => (string.IsNullOrEmpty(text) || Has(r.Name) || Has(r.Row.RecordKey)) && (string.IsNullOrEmpty(q.Service) || r.Row.ServiceCode == q.Service))
            .OrderBy(r => r.Name, StringComparer.OrdinalIgnoreCase).ThenBy(r => r.Service, StringComparer.Ordinal).ThenBy(r => r.Row.Id).ToList();
        var found = rows.Where(r => string.IsNullOrEmpty(q.Status) || r.Status == q.Status).ToList();
        var page = Math.Max(0, q.Page ?? 0);
        await AuditReadAsync(me, "roster.list", null, ct);
        return new
        {
            Total = found.Count,
            Page = page,
            Pages = Math.Max(1, (found.Count + PageSize - 1) / PageSize),
            Counts = new { All = rows.Count, Standby = rows.Count(r => r.Status == "standby"), Working = rows.Count(r => r.Status == "working"), Unavailable = rows.Count(r => r.Status == "unavailable") },
            Services = all.Select(r => r.ServiceCode).Distinct().Select(c => new CodeItem(c, ServiceName(c))).OrderBy(s => s.Name, StringComparer.Ordinal),
            SeesDates = seesDates,
            SeesReason = seesReason,
            MayEdit = mayEdit,
            Vendors = found.Skip(page * PageSize).Take(PageSize).Select(r => new
            {
                Key = r.Row.RecordKey,
                r.Name,
                r.Service,
                Unit = r.Row.BusinessUnitId is { } u ? unitNames.GetValueOrDefault(u) : null,
                Since = r.Row.StateSince,
                r.Status,
                Capacity = r.Facts?.Capacity.Where(c => c.Service == r.Row.ServiceCode).Select(c => new { UnitName = NameIn("workUnits", c.Unit), c.PerDay }).FirstOrDefault(),
                Absences = !seesDates ? null : r.Facts?.Absences.Select(a => new { a.Id, a.From, a.To, Reason = seesReason && a.Reason is { } code ? NameIn("absenceReasons", code) : null }),
            }),
        };
    }

    public async Task<IReadOnlyList<RosterMember>> MembersAsync(IReadOnlyCollection<Guid>? units, CancellationToken ct) =>
        await db.Applications.AsNoTracking().Where(a => a.State == AppState.Active && a.BusinessUnitId != null && (units == null || units.Contains(a.BusinessUnitId.Value))).OrderBy(a => a.RecordKey).Select(a => new RosterMember(a.Id, a.VendorId, a.RecordKey, a.ServiceCode, a.BusinessUnitId!.Value)).ToListAsync(ct);

    public async Task<IReadOnlyList<RosterVendor>> ActiveAsync(Guid unitId, string service, CancellationToken ct) =>
        await db.Applications.AsNoTracking().Where(a => a.State == AppState.Active && a.BusinessUnitId == unitId && a.ServiceCode == service).OrderBy(a => a.RecordKey).Select(a => new RosterVendor(a.VendorId, a.RecordKey)).ToListAsync(ct);

    /// <summary>A Project Manager enters days without a reason.</summary>
    public async Task<string?> AddAbsenceAsync(ICurrentUser me, string key, AbsenceBody b, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        ArgumentNullException.ThrowIfNull(b);
        if (await VisibleAsync(me, key, ct) is not { State: AppState.Active } row)
        {
            return "not-found";
        }

        string? problem = null;
        await session.RunAsync(async token => problem = await setup.AddAbsenceAsync(me.UserId, row.VendorId, b.From, b.To, null, token), ct);
        return problem;
    }

    public async Task<string?> RemoveAbsenceAsync(ICurrentUser me, string key, Guid id, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        if (await VisibleAsync(me, key, ct) is not { State: AppState.Active } row)
        {
            return "not-found";
        }

        var ok = false;
        await session.RunAsync(async token => ok = await setup.RemoveAbsenceAsync(me.UserId, row.VendorId, id, token), ct);
        return ok ? null : "not-found";
    }
}
