using Microsoft.EntityFrameworkCore;
using Vms.Catalog.Data;
using Vms.Contracts;

namespace Vms.Catalog.Application;

internal sealed class JobSetup(CatalogDbContext db) : IJobSetup
{
    public async Task<IReadOnlyList<JobTitle>> TitlesAsync(IReadOnlyCollection<Guid>? units, CancellationToken ct) =>
        await Titles().Where(x => units == null || units.Contains(x.C.BusinessUnitId)).OrderBy(x => x.C.Name).ThenBy(x => x.T.Name)
            .Select(x => new JobTitle(x.T.Id, x.T.Code, x.T.Name, x.C.Id, x.C.Name, x.C.BusinessUnitId, x.T.ComplexityLevel, x.T.PmUserId, x.T.AccountManagerUserId, x.T.IsActive && x.C.IsActive, x.T.ThresholdUnitCode, x.T.ThresholdValue)).ToListAsync(ct);

    public Task<JobTitle?> TitleAsync(Guid titleId, CancellationToken ct) =>
        Titles().Where(x => x.T.Id == titleId)
            .Select(x => new JobTitle(x.T.Id, x.T.Code, x.T.Name, x.C.Id, x.C.Name, x.C.BusinessUnitId, x.T.ComplexityLevel, x.T.PmUserId, x.T.AccountManagerUserId, x.T.IsActive && x.C.IsActive, x.T.ThresholdUnitCode, x.T.ThresholdValue)).SingleOrDefaultAsync(ct);

    public Task<JobTitle?> TitleByCodeAsync(string customerCode, string titleCode, CancellationToken ct) =>
        Titles().Where(x => x.C.Code == customerCode && x.T.Code == titleCode)
            .Select(x => new JobTitle(x.T.Id, x.T.Code, x.T.Name, x.C.Id, x.C.Name, x.C.BusinessUnitId, x.T.ComplexityLevel, x.T.PmUserId, x.T.AccountManagerUserId, x.T.IsActive && x.C.IsActive, x.T.ThresholdUnitCode, x.T.ThresholdValue)).SingleOrDefaultAsync(ct);

    public async Task<IReadOnlyList<(Guid Id, string Name)>> CustomersAsync(CancellationToken ct) =>
        [.. (await db.Customers.AsNoTracking().OrderBy(c => c.Name).Select(c => new { c.Id, c.Name }).ToListAsync(ct)).Select(c => (c.Id, c.Name))];

    public async Task<IReadOnlyDictionary<Guid, (string Cycle, int AlertDays)>> CyclesAsync(CancellationToken ct) =>
        (await db.InvoiceSetups.AsNoTracking().Select(i => new { i.TitleId, i.CycleCode, i.AlertDaysBefore }).ToListAsync(ct)).ToDictionary(i => i.TitleId, i => (i.CycleCode, i.AlertDaysBefore));

    public async Task<IReadOnlyList<(Guid Id, string Name, Guid UnitId)>> CustomerUnitsAsync(CancellationToken ct) =>
        [.. (await db.Customers.AsNoTracking().OrderBy(c => c.Name).Select(c => new { c.Id, c.Name, c.BusinessUnitId }).ToListAsync(ct)).Select(c => (c.Id, c.Name, c.BusinessUnitId))];

    public async Task<IReadOnlyCollection<Guid>> VendorsOfAsync(IReadOnlyCollection<Guid> customers, CancellationToken ct) =>
        await db.Scopes.AsNoTracking().Where(s => customers.Contains(s.CustomerId)).Select(s => s.VendorId).Distinct().ToListAsync(ct);

    public async Task<JobRule?> RuleAsync(Guid titleId, string service, CancellationToken ct)
    {
        var rule = await db.Rules.AsNoTracking().SingleOrDefaultAsync(r => r.TitleId == titleId && r.ServiceCode == service && r.EffectiveTo == null, ct);
        return rule is null ? null : new JobRule(rule.Id, rule.VersionNo, rule.ModeCode, rule.PoolCode, rule.MethodCode, await db.RuleVendors.AsNoTracking().Where(v => v.AllocationRuleId == rule.Id).OrderBy(v => v.Position).Select(v => v.VendorId).ToListAsync(ct), rule.QcModeCode, rule.QcEvery);
    }

    public async Task<IReadOnlyCollection<Guid>> ScopeAsync(Guid customerId, string service, CancellationToken ct) =>
        await db.Scopes.AsNoTracking().Where(s => s.CustomerId == customerId && s.ServiceCode == service).Select(s => s.VendorId).ToListAsync(ct);

    public async Task<long> MaxBytesAsync(Guid customerId, string service, CancellationToken ct) => (await UploadRuleAsync(customerId, service, ct)).MaxBytes;

    public async Task<ResultRule> UploadRuleAsync(Guid customerId, string service, CancellationToken ct)
    {
        var rules = await db.UploadRules.AsNoTracking().Where(u => u.ServiceCode == service && (u.CustomerId == customerId || u.CustomerId == null)).ToListAsync(ct);
        var first = UploadDefaults.Of(service);
        return (rules.Find(u => u.CustomerId is not null) ?? rules.Find(u => u.CustomerId is null)) is { } rule
            ? new ResultRule(rule.NamePattern, rule.AllowedTypes.Split(','), rule.MaxBytes)
            : new ResultRule(first.Pattern, first.Types.Split(','), UploadDefaults.MaxBytes);
    }

    private IQueryable<TitleAndCustomer> Titles() => from t in db.Titles.AsNoTracking() join c in db.Customers.AsNoTracking() on t.CustomerId equals c.Id select new TitleAndCustomer { T = t, C = c };

    private sealed class TitleAndCustomer
    {
        public required Title T { get; init; }

        public required Customer C { get; init; }
    }
}
