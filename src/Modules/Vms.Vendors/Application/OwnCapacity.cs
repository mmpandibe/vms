using Microsoft.EntityFrameworkCore;
using Vms.Contracts;
using Vms.Security.Data;
using Vms.Vendors.Data;

namespace Vms.Vendors.Application;

public sealed record OwnCapacityBody(string? Unit, decimal? PerDay);

public sealed record OwnAbsenceBody(DateOnly? From, DateOnly? To, string? Reason);

/// <summary>The vendor's own capacity and absences.</summary>
public sealed class OwnCapacity(VendorsDbContext db, DbSession session, IVendorSetup setup, IOnboarding onboarding, ICodeLists lists)
{
    public async Task<object> ReadAsync(ICurrentUser me, CancellationToken ct)
    {
        var vendor = await VendorAsync(me, ct);
        var services = vendor is { } v ? await onboarding.AcceptedServicesAsync(v, ct) : [];
        var facts = vendor is { } id ? (await setup.RosterAsync([id], ct))[id] : new RosterFacts([], []);
        string Name(string list, string code) => lists.Name(list, code);
        return new
        {
            Services = services.Order(StringComparer.Ordinal).Select(s => new
            {
                Code = s,
                Name = Name("services", s),
                Units = lists.Get("capacityUnits:" + s),
                Now = facts.Capacity.FirstOrDefault(c => c.Service == s) is { } c ? new { c.Unit, c.PerDay } : null,
            }),
            Absences = facts.Absences.Select(a => new { a.Id, a.From, a.To, Reason = a.Reason is null ? null : Name("absenceReasons", a.Reason) }),
            Reasons = lists.Get("absenceReasons"),
        };
    }

    public async Task<string?> SetAsync(ICurrentUser me, string service, OwnCapacityBody b, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        ArgumentNullException.ThrowIfNull(b);
        if (await VendorAsync(me, ct) is not { } vendor || !(await onboarding.AcceptedServicesAsync(vendor, ct)).Contains(service))
        {
            return "not-found";
        }

        string? problem = null;
        IReadOnlyCollection<Guid> joined = [];
        await session.RunAsync(
            async token =>
            {
                problem = await setup.SetCapacityAsync(me.UserId, vendor, service, b.Unit, b.PerDay, token);
                if (problem is null)
                {
                    joined = await onboarding.AdvanceAsync(vendor, me.UserId, token);
                }
            },
            ct);
        await onboarding.AnnounceAsync(joined, ct);
        return problem;
    }

    public async Task<string?> AddAsync(ICurrentUser me, OwnAbsenceBody b, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        ArgumentNullException.ThrowIfNull(b);
        if (string.IsNullOrEmpty(b.Reason))
        {
            return "choose";
        }

        if (await VendorAsync(me, ct) is not { } vendor || (await onboarding.AcceptedServicesAsync(vendor, ct)).Count == 0)
        {
            return "not-found";
        }

        string? problem = null;
        await session.RunAsync(async token => problem = await setup.AddAbsenceAsync(me.UserId, vendor, b.From, b.To, b.Reason, token), ct);
        return problem;
    }

    public async Task<bool> RemoveAsync(ICurrentUser me, Guid id, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        if (await VendorAsync(me, ct) is not { } vendor)
        {
            return false;
        }

        var ok = false;
        await session.RunAsync(async token => ok = await setup.RemoveAbsenceAsync(me.UserId, vendor, id, token), ct);
        return ok;
    }

    private Task<Guid?> VendorAsync(ICurrentUser me, CancellationToken ct) => db.Vendors.AsNoTracking().Where(v => v.UserId == me.UserId).Select(v => (Guid?)v.Id).SingleOrDefaultAsync(ct);
}
