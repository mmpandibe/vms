using Microsoft.EntityFrameworkCore;
using Vms.Contracts;
using Vms.Security.Data;
using Vms.Shared;
using Vms.Vendors.Data;

namespace Vms.Vendors.Application;

internal sealed class VendorSetup(VendorsDbContext db, DbSession session, IAuditLog audit, ICodeLists lists, TimeProvider clock) : IVendorSetup
{
    private DateOnly Today => DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);

    public async Task<VendorSetupState> StateAsync(Guid vendorId, CancellationToken ct) => new(
        await db.BankAccounts.AnyAsync(b => b.VendorId == vendorId && (b.State == "Waiting" || b.State == "Active"), ct),
        await (from c in db.Capacities join s in db.Services on c.VendorServiceId equals s.Id where s.VendorId == vendorId && c.EffectiveTo == null select s.ServiceCode).ToListAsync(ct));

    public async Task<IReadOnlyDictionary<Guid, RosterFacts>> RosterAsync(IReadOnlyCollection<Guid> vendorIds, CancellationToken ct)
    {
        var result = new Dictionary<Guid, RosterFacts>();
        var today = Today;
        foreach (var part in vendorIds.Chunk(1000))
        {
            var capacities = await (from c in db.Capacities.AsNoTracking() join s in db.Services.AsNoTracking() on c.VendorServiceId equals s.Id where part.Contains(s.VendorId) && c.EffectiveTo == null select new { s.VendorId, s.ServiceCode, c.UnitCode, c.UnitsPerDay }).ToListAsync(ct);
            var absences = await db.Absences.AsNoTracking().Where(a => part.Contains(a.VendorId) && a.ToDate >= today).OrderBy(a => a.FromDate).ToListAsync(ct);
            foreach (var id in part)
            {
                result[id] = new RosterFacts(
                    [.. capacities.Where(c => c.VendorId == id).Select(c => new CapacityView(c.ServiceCode, c.UnitCode, decimal.Round(c.UnitsPerDay, 2)))],
                    [.. absences.Where(a => a.VendorId == id).Select(a => new AbsenceView(a.Id, a.FromDate, a.ToDate, a.ReasonCode))]);
            }
        }

        return result;
    }

    public async Task<IReadOnlyList<(Guid VendorId, DateOnly From, DateOnly To)>> AbsencesAsync(IReadOnlyCollection<Guid> vendorIds, DateOnly from, DateOnly to, CancellationToken ct) =>
        [.. (await db.Absences.AsNoTracking().Where(a => vendorIds.Contains(a.VendorId) && a.ToDate >= from && a.FromDate <= to).Select(a => new { a.VendorId, a.FromDate, a.ToDate }).ToListAsync(ct)).Select(a => (a.VendorId, a.FromDate, a.ToDate))];

    public async Task<string?> SetCapacityAsync(Guid by, Guid vendorId, string service, string? unit, decimal? perDay, CancellationToken ct)
    {
        if (perDay is not { } amount || amount <= 0 || amount > 1_000_000 || decimal.Round(amount, 2) != amount || lists.Get("capacityUnits:" + service).All(u => u.Code != unit))
        {
            return "capacity";
        }

        await session.JoinAsync(db, ct);
        db.ChangeTracker.Clear();
        var row = await db.Services.FromSql($"SELECT * FROM [vendors].[VendorService] WITH (UPDLOCK, ROWLOCK) WHERE [VendorId] = {vendorId} AND [ServiceCode] = {service}").SingleOrDefaultAsync(ct);
        if (row is null)
        {
            return "not-found";
        }

        var now = await db.Capacities.SingleOrDefaultAsync(c => c.VendorServiceId == row.Id && c.EffectiveTo == null, ct);
        if (now is not null && now.EffectiveFrom >= Today)
        {
            now.UnitCode = unit!;
            now.UnitsPerDay = amount;
        }
        else
        {
            if (now is not null)
            {
                // Ended first, because only one may be current.
                now.EffectiveTo = Today.AddDays(-1);
                await db.SaveChangesAsync(ct);
            }

            db.Capacities.Add(new Capacity { Id = SequentialId.Create(clock.GetUtcNow()), VendorServiceId = row.Id, UnitCode = unit!, UnitsPerDay = amount, EffectiveFrom = Today });
        }

        await db.SaveChangesAsync(ct);
        await audit.WriteAsync(new AuditEvent("capacity.set", "vendors.VendorService", row.Id) { ActorUserId = by, Purpose = service }, ct);
        return null;
    }

    public async Task<string?> AddAbsenceAsync(Guid by, Guid vendorId, DateOnly? from, DateOnly? to, string? reason, CancellationToken ct)
    {
        if (from is not { } f || to is not { } t || f < Today || t < f || t > Today.AddDays(730))
        {
            return "absence";
        }

        if (reason is not null && lists.Get("absenceReasons").All(r => r.Code != reason))
        {
            return "choose";
        }

        await session.JoinAsync(db, ct);

        // One change at a time for each vendor, so that two absences never overlap.
        await db.Vendors.FromSql($"SELECT * FROM [vendors].[Vendor] WITH (UPDLOCK, ROWLOCK) WHERE [Id] = {vendorId}").AsNoTracking().SingleAsync(ct);
        if (await db.Absences.AnyAsync(a => a.VendorId == vendorId && a.FromDate <= t && a.ToDate >= f, ct))
        {
            return "absence-overlap";
        }

        var id = SequentialId.Create(clock.GetUtcNow());
        db.Absences.Add(new Availability { Id = id, VendorId = vendorId, FromDate = f, ToDate = t, ReasonCode = reason });
        await db.SaveChangesAsync(ct);
        await audit.WriteAsync(new AuditEvent("absence.add", "vendors.Availability", id) { ActorUserId = by }, ct);
        return null;
    }

    public async Task<bool> RemoveAbsenceAsync(Guid by, Guid vendorId, Guid id, CancellationToken ct)
    {
        await session.JoinAsync(db, ct);
        if (await db.Absences.Where(a => a.Id == id && a.VendorId == vendorId).ExecuteDeleteAsync(ct) == 0)
        {
            return false;
        }

        await audit.WriteAsync(new AuditEvent("absence.remove", "vendors.Availability", id) { ActorUserId = by }, ct);
        return true;
    }
}
