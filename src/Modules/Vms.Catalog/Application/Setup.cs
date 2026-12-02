using Microsoft.EntityFrameworkCore;
using Vms.Catalog.Data;
using Vms.Catalog.Domain;
using Vms.Contracts;
using Vms.Security.Data;
using Vms.Shared;

namespace Vms.Catalog.Application;

public sealed record NewCustomer(string? Code, string? Name, Guid? UnitId);

public sealed record CustomerChange(string? Name, bool IsActive, string? Version);

public sealed record TitleBody(string? Activity, string? Code, string? Name, int? Complexity, Guid? Pm, Guid? AccountManager, string? ThresholdUnit, decimal? ThresholdValue, bool IsActive, string? Cycle, int? AlertDays, string? Version);

public sealed record RuleBody(string? Mode, string? Pool, string? Method, string? Qc, int? QcEvery, IReadOnlyList<Guid>? Vendors, int Version);

public sealed record ScopeBody(Guid? VendorId, string? Service);

public sealed record UploadBody(string? Pattern, IReadOnlyList<string>? Types, int? MaxMegabytes);

/// <summary>
/// Customers, titles and rules. A customer belongs to one business unit. Its BU Head sets it up, the Project Manager
/// of a title edits the title and its rules, and the Manager and the CEO read.
/// </summary>
public sealed class Setup(CatalogDbContext db, DbSession session, IAuditLog audit, IPermissions permissions, IUnits units, IPeople people, IRoster roster, IVendorDetails details, ICodeLists lists, TimeProvider clock)
{
    private const string CustomerType = "catalog.Customer";
    private const string TitleType = "catalog.Title";
    private static readonly string[] Readers = ["BuHead", "Manager", "ProjectManager"];

    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public async Task<object> CustomersAsync(ICurrentUser me, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        var names = (await units.ListAsync(ct)).ToDictionary(u => u.Id, u => u.Name);
        var mine = await units.OfAsync(me.UserId, "BuHead", ct);
        var rows = await (await VisibleAsync(me, ct)).OrderBy(c => c.Name).ToListAsync(ct);
        var ids = rows.Select(r => r.Id).ToList();
        var titles = (await db.Titles.AsNoTracking().Where(t => ids.Contains(t.CustomerId)).GroupBy(t => t.CustomerId).Select(g => new { g.Key, Count = g.Count() }).ToListAsync(ct)).ToDictionary(g => g.Key, g => g.Count);
        return new
        {
            Customers = rows.Select(r => new { r.Id, r.Code, r.Name, r.IsActive, Unit = names.GetValueOrDefault(r.BusinessUnitId), Titles = titles.GetValueOrDefault(r.Id) }),
            Units = await MayAsync(me, "setup.customers", ct) ? names.Where(n => mine.Contains(n.Key)).Select(n => new Unit(n.Key, n.Value)).OrderBy(u => u.Name, StringComparer.Ordinal) : null,
        };
    }

    public async Task<(Guid? Id, IReadOnlyDictionary<string, string>? Errors)> AddCustomerAsync(ICurrentUser me, NewCustomer n, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        ArgumentNullException.ThrowIfNull(n);
        var code = (n.Code ?? string.Empty).Trim().ToUpperInvariant();
        var name = Tidy(n.Name);
        var errors = new Dictionary<string, string>();
        if (!SetupRules.IsCode(code))
        {
            errors["code"] = "setup-code";
        }

        if (!IsName(name))
        {
            errors["name"] = "setup-name";
        }

        if (n.UnitId is not { } unit || !(await units.OfAsync(me.UserId, "BuHead", ct)).Contains(unit))
        {
            errors["unit"] = "unit-choose";
        }

        if (errors.Count > 0)
        {
            return (null, errors);
        }

        var id = SequentialId.Create(clock.GetUtcNow());
        var ok = await session.TryUniqueAsync(
            db,
            async token =>
            {
                db.Customers.Add(new Customer { Id = id, BusinessUnitId = n.UnitId!.Value, Code = code, Name = name, IsActive = true });
                await db.SaveChangesAsync(token);
                await AuditAsync(me, "customer.add", CustomerType, id, token);
            },
            ct);
        return ok ? (id, null) : (null, new Dictionary<string, string> { ["code"] = "setup-code-used" });
    }

    public async Task<string?> ChangeCustomerAsync(ICurrentUser me, Guid id, CustomerChange c, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        ArgumentNullException.ThrowIfNull(c);
        var name = Tidy(c.Name);
        if (!IsName(name))
        {
            return "setup-name";
        }

        if (await HeadedAsync(me, id, ct) is null)
        {
            return "not-found";
        }

        string? problem = null;
        await session.RunAsync(
            async token =>
            {
                await session.JoinAsync(db, token);
                db.ChangeTracker.Clear();
                var row = await db.Customers.FromSql($"SELECT * FROM [catalog].[Customer] WITH (UPDLOCK, ROWLOCK) WHERE [Id] = {id}").SingleAsync(token);
                if (c.Version != Convert.ToBase64String(row.RowVersion))
                {
                    problem = "changed-elsewhere";
                    return;
                }

                row.Name = name;
                row.IsActive = c.IsActive;
                await db.SaveChangesAsync(token);
                await AuditAsync(me, "customer.change", CustomerType, id, token);
            },
            ct);
        return problem;
    }

    public async Task<object?> CustomerAsync(ICurrentUser me, Guid id, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        if (await VisibleAsync(me, id, ct) is not { } customer)
        {
            return null;
        }

        var head = await HeadsAsync(me, customer, ct);
        var titles = await db.Titles.AsNoTracking().Where(t => t.CustomerId == id).OrderBy(t => t.Name).ToListAsync(ct);
        var scopes = await db.Scopes.AsNoTracking().Where(s => s.CustomerId == id).ToListAsync(ct);
        var lines = await details.LinesAsync(me.UserId, [.. scopes.Select(s => s.VendorId).Distinct()], ct);
        var pms = await units.PeopleAsync(customer.BusinessUnitId, "ProjectManager", ct);
        var managers = await units.PeopleAsync(customer.BusinessUnitId, "Manager", ct);
        var names = await people.NamesAsync(me.UserId, [.. titles.Select(t => t.PmUserId).Concat(pms).Concat(managers).Distinct()], ct);
        var candidates = new List<object>();
        if (head)
        {
            foreach (var service in lists.Get("services"))
            {
                var active = await roster.ActiveAsync(customer.BusinessUnitId, service.Code, ct);
                var left = active.Where(v => !scopes.Exists(s => s.VendorId == v.VendorId && s.ServiceCode == service.Code)).ToList();
                var found = await details.LinesAsync(me.UserId, [.. left.Select(v => v.VendorId)], ct);
                candidates.AddRange(left.Select(v => new { Service = service.Code, ServiceName = service.Name, v.VendorId, v.Key, found.GetValueOrDefault(v.VendorId)?.Name }));
            }
        }

        var own = await db.UploadRules.AsNoTracking().Where(u => u.CustomerId == id || u.CustomerId == null).ToListAsync(ct);
        return new
        {
            customer.Id,
            customer.Code,
            customer.Name,
            customer.IsActive,
            Version = Convert.ToBase64String(customer.RowVersion),
            Unit = (await units.ListAsync(ct)).FirstOrDefault(u => u.Id == customer.BusinessUnitId)?.Name,
            MayManage = head,
            Titles = titles.Select(t => new { t.Id, t.Code, t.Name, Activity = NameIn("activities", t.ActivityCode), t.ComplexityLevel, t.IsActive, Pm = names.GetValueOrDefault(t.PmUserId) }),
            Vendors = scopes.Select(s => new { s.Id, s.VendorId, lines.GetValueOrDefault(s.VendorId)?.Name, Service = NameIn("services", s.ServiceCode), s.AddedAt }).OrderBy(s => s.Service, StringComparer.Ordinal).ThenBy(s => s.Name, StringComparer.OrdinalIgnoreCase),
            Candidates = candidates,
            UploadRules = lists.Get("services").Select(s => UploadView(s, own.Find(u => u.ServiceCode == s.Code && u.CustomerId == id), own.Find(u => u.ServiceCode == s.Code && u.CustomerId == null))),
            SetupRules.FileTypes,
            Options = head ? Options(pms, managers, names) : null,
        };
    }

    /// <summary>The vendor must be on the active roster of the unit for this service.</summary>
    public async Task<string?> AddVendorAsync(ICurrentUser me, Guid id, ScopeBody b, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        ArgumentNullException.ThrowIfNull(b);
        if (await HeadedAsync(me, id, ct) is not { } customer)
        {
            return "not-found";
        }

        if (b.VendorId is not { } vendor || b.Service is not { } service || (await roster.ActiveAsync(customer.BusinessUnitId, service, ct)).All(v => v.VendorId != vendor))
        {
            return "choose";
        }

        var ok = await session.TryUniqueAsync(
            db,
            async token =>
            {
                var scope = SequentialId.Create(clock.GetUtcNow());
                db.Scopes.Add(new VendorCustomerScope { Id = scope, CustomerId = id, VendorId = vendor, ServiceCode = service, AddedByUserId = me.UserId, AddedAt = Now });
                await db.SaveChangesAsync(token);
                await AuditAsync(me, "scope.add", "catalog.VendorCustomerScope", scope, token);
            },
            ct);
        return ok ? null : "already";
    }

    public async Task<string?> RemoveVendorAsync(ICurrentUser me, Guid id, Guid scopeId, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        if (await HeadedAsync(me, id, ct) is null)
        {
            return "not-found";
        }

        string? problem = "not-found";
        await session.RunAsync(
            async token =>
            {
                await session.JoinAsync(db, token);
                db.ChangeTracker.Clear();

                // Rules of this customer wait until this is done, so that none keeps a vendor that just left.
                await LockAsync(id, token);
                var scope = await db.Scopes.SingleOrDefaultAsync(s => s.Id == scopeId && s.CustomerId == id, token);
                if (scope is null)
                {
                    return;
                }

                var used = await (from v in db.RuleVendors
                                  join r in db.Rules on v.AllocationRuleId equals r.Id
                                  join t in db.Titles on r.TitleId equals t.Id
                                  where t.CustomerId == id && r.EffectiveTo == null && r.ServiceCode == scope.ServiceCode && v.VendorId == scope.VendorId
                                  select v.Id).AnyAsync(token);
                if (used)
                {
                    problem = "vendor-used";
                    return;
                }

                db.Scopes.Remove(scope);
                await db.SaveChangesAsync(token);
                await AuditAsync(me, "scope.remove", "catalog.VendorCustomerScope", scopeId, token);
                problem = null;
            },
            ct);
        return problem;
    }

    public async Task<(Guid? Id, IReadOnlyDictionary<string, string>? Errors, string? Problem)> AddTitleAsync(ICurrentUser me, Guid customerId, TitleBody b, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        ArgumentNullException.ThrowIfNull(b);
        if (await HeadedAsync(me, customerId, ct) is not { } customer)
        {
            return (null, null, "not-found");
        }

        var errors = await TitleErrorsAsync(customer, b, ct);
        var code = (b.Code ?? string.Empty).Trim().ToUpperInvariant();
        if (!SetupRules.IsCode(code))
        {
            errors["code"] = "setup-code";
        }

        if (errors.Count > 0)
        {
            return (null, errors, null);
        }

        var id = SequentialId.Create(clock.GetUtcNow());
        var ok = await session.TryUniqueAsync(
            db,
            async token =>
            {
                var row = new Title { Id = id, CustomerId = customerId, ActivityCode = b.Activity!, Code = code, Name = string.Empty };
                Fill(row, b, true);
                db.Titles.Add(row);
                db.InvoiceSetups.Add(new InvoiceSetup { Id = SequentialId.Create(clock.GetUtcNow()), TitleId = id, CycleCode = b.Cycle!, AlertDaysBefore = b.AlertDays!.Value });
                await db.SaveChangesAsync(token);
                await AuditAsync(me, "title.add", TitleType, id, token);
            },
            ct);
        return ok ? (id, null, null) : (null, new Dictionary<string, string> { ["code"] = "setup-code-used" }, null);
    }

    public async Task<object?> TitleAsync(ICurrentUser me, Guid id, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        var title = await db.Titles.AsNoTracking().SingleOrDefaultAsync(t => t.Id == id, ct);
        if (title is null || await VisibleAsync(me, title.CustomerId, ct) is not { } customer)
        {
            return null;
        }

        var head = await HeadsAsync(me, customer, ct);
        var manages = await ManagesAsync(me, customer, title, ct);
        var invoice = await db.InvoiceSetups.AsNoTracking().SingleAsync(i => i.TitleId == id, ct);
        var rules = await db.Rules.AsNoTracking().Where(r => r.TitleId == id).OrderByDescending(r => r.VersionNo).ToListAsync(ct);
        var ruleIds = rules.Select(r => r.Id).ToList();
        var ruleVendors = await db.RuleVendors.AsNoTracking().Where(v => ruleIds.Contains(v.AllocationRuleId)).OrderBy(v => v.Position).ToListAsync(ct);
        var scopes = await db.Scopes.AsNoTracking().Where(s => s.CustomerId == customer.Id).ToListAsync(ct);
        var lines = await details.LinesAsync(me.UserId, [.. scopes.Select(s => s.VendorId).Concat(ruleVendors.Select(v => v.VendorId)).Distinct()], ct);
        string? Name(Guid vendor) => lines.GetValueOrDefault(vendor)?.Name;
        var pms = await units.PeopleAsync(customer.BusinessUnitId, "ProjectManager", ct);
        var managers = await units.PeopleAsync(customer.BusinessUnitId, "Manager", ct);
        var names = await people.NamesAsync(me.UserId, [.. pms.Concat(managers).Append(title.PmUserId).Concat(title.AccountManagerUserId is { } am ? [am] : Array.Empty<Guid>()).Concat(rules.Select(r => r.SetByUserId)).Distinct()], ct);
        object View(AllocationRule r) => new
        {
            Mode = r.ModeCode,
            Pool = r.PoolCode,
            Method = r.MethodCode,
            Qc = r.QcModeCode,
            r.QcEvery,
            Version = r.VersionNo,
            r.EffectiveFrom,
            r.EffectiveTo,
            By = names.GetValueOrDefault(r.SetByUserId),
            Vendors = ruleVendors.Where(v => v.AllocationRuleId == r.Id).Select(v => new { v.VendorId, Name = Name(v.VendorId), InScope = scopes.Exists(s => s.VendorId == v.VendorId && s.ServiceCode == r.ServiceCode) }),
        };
        return new
        {
            title.Id,
            Customer = new { customer.Id, customer.Name, customer.IsActive },
            title.Code,
            title.Name,
            Activity = title.ActivityCode,
            ActivityName = NameIn("activities", title.ActivityCode),
            Complexity = title.ComplexityLevel,
            Pm = title.PmUserId,
            PmName = names.GetValueOrDefault(title.PmUserId),
            AccountManager = title.AccountManagerUserId,
            AccountManagerName = title.AccountManagerUserId is { } a ? names.GetValueOrDefault(a) : null,
            ThresholdUnit = title.ThresholdUnitCode,
            ThresholdUnitName = title.ThresholdUnitCode is { } tu ? NameIn("workUnits", tu) : null,
            title.ThresholdValue,
            title.IsActive,
            Cycle = invoice.CycleCode,
            CycleName = NameIn("invoiceCycles", invoice.CycleCode),
            AlertDays = invoice.AlertDaysBefore,
            Version = Convert.ToBase64String(title.RowVersion),
            MayManage = manages,
            MayChangePeople = head,
            Options = manages ? Options(pms, managers, names) : null,
            Services = lists.Get("services").Select(s => new
            {
                s.Code,
                s.Name,
                Rule = rules.Find(r => r.ServiceCode == s.Code && r.EffectiveTo is null) is { } current ? View(current) : null,
                History = rules.Where(r => r.ServiceCode == s.Code && r.EffectiveTo is not null).Select(View),
                Vendors = scopes.Where(x => x.ServiceCode == s.Code).Select(x => new { x.VendorId, Name = Name(x.VendorId) }).OrderBy(x => x.Name, StringComparer.OrdinalIgnoreCase),
            }),
        };
    }

    /// <summary>The Project Manager of the title may change it, but not who the people are.</summary>
    public async Task<(string? Problem, IReadOnlyDictionary<string, string>? Errors)> ChangeTitleAsync(ICurrentUser me, Guid id, TitleBody b, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        ArgumentNullException.ThrowIfNull(b);
        if (await ManagedAsync(me, id, ct) is not { } found)
        {
            return ("not-found", null);
        }

        var head = await HeadsAsync(me, found.Customer, ct);
        if (!head && (b.Pm != found.Title.PmUserId || b.AccountManager != found.Title.AccountManagerUserId))
        {
            return ("not-allowed", null);
        }

        var errors = await TitleErrorsAsync(found.Customer, b, ct, found.Title);
        if (errors.Count > 0)
        {
            return (null, errors);
        }

        string? problem = null;
        await session.RunAsync(
            async token =>
            {
                await session.JoinAsync(db, token);
                db.ChangeTracker.Clear();
                var row = await db.Titles.FromSql($"SELECT * FROM [catalog].[Title] WITH (UPDLOCK, ROWLOCK) WHERE [Id] = {id}").SingleAsync(token);
                if (b.Version != Convert.ToBase64String(row.RowVersion))
                {
                    problem = "changed-elsewhere";
                    return;
                }

                // A Project Manager who lost the title meanwhile cannot change it any more.
                if (!head && row.PmUserId != me.UserId)
                {
                    problem = "not-allowed";
                    return;
                }

                Fill(row, b, head);
                var invoice = await db.InvoiceSetups.SingleAsync(i => i.TitleId == id, token);
                invoice.CycleCode = b.Cycle!;
                invoice.AlertDaysBefore = b.AlertDays!.Value;
                await db.SaveChangesAsync(token);
                await AuditAsync(me, "title.change", TitleType, id, token);
            },
            ct);
        return (problem, null);
    }

    /// <summary>Each save is a new version. Problems: not-found, rule, rule-vendors, qc, vendor-scope, changed-elsewhere.</summary>
    public async Task<string?> SaveRuleAsync(ICurrentUser me, Guid titleId, string service, RuleBody b, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        ArgumentNullException.ThrowIfNull(b);
        if (await ManagedAsync(me, titleId, ct) is not { } found || lists.Get("services").All(s => s.Code != service))
        {
            return "not-found";
        }

        var chosen = b.Vendors ?? [];
        if (SetupRules.RuleProblem(b.Mode, b.Pool, b.Method, b.Qc, b.QcEvery, chosen.Count, chosen.Distinct().Count()) is { } wrong)
        {
            return wrong;
        }

        string? problem = null;
        await session.RunAsync(
            async token =>
            {
                await session.JoinAsync(db, token);
                db.ChangeTracker.Clear();
                await LockAsync(found.Customer.Id, token);
                var current = await db.Rules.SingleOrDefaultAsync(r => r.TitleId == titleId && r.ServiceCode == service && r.EffectiveTo == null, token);
                if ((current?.VersionNo ?? 0) != b.Version)
                {
                    problem = "changed-elsewhere";
                    return;
                }

                var scoped = await db.Scopes.Where(s => s.CustomerId == found.Customer.Id && s.ServiceCode == service).Select(s => s.VendorId).ToListAsync(token);
                if (chosen.Any(v => !scoped.Contains(v)))
                {
                    problem = "vendor-scope";
                    return;
                }

                if (current is not null)
                {
                    current.EffectiveTo = Now;

                    // Ended first, because only one may be current.
                    await db.SaveChangesAsync(token);
                }

                var id = SequentialId.Create(clock.GetUtcNow());
                db.Rules.Add(new AllocationRule { Id = id, TitleId = titleId, ServiceCode = service, ModeCode = b.Mode!, PoolCode = b.Pool!, MethodCode = b.Method!, QcModeCode = b.Qc!, QcEvery = b.QcEvery, VersionNo = b.Version + 1, EffectiveFrom = Now, SetByUserId = me.UserId });
                db.RuleVendors.AddRange(chosen.Select((v, i) => new RuleVendor { Id = SequentialId.Create(clock.GetUtcNow()), AllocationRuleId = id, VendorId = v, Position = i + 1 }));
                await db.SaveChangesAsync(token);
                await AuditAsync(me, "rule.save", "catalog.AllocationRule", id, token, service);
            },
            ct);
        return problem;
    }

    /// <summary>The rules for all customers.</summary>
    public async Task<object> UploadRulesAsync(CancellationToken ct)
    {
        var rows = await db.UploadRules.AsNoTracking().Where(u => u.CustomerId == null).ToListAsync(ct);
        return new { Rules = lists.Get("services").Select(s => UploadView(s, null, rows.Find(u => u.ServiceCode == s.Code))), SetupRules.FileTypes };
    }

    /// <summary>For one customer, or for all without one. A missing body removes the customer's own rule.</summary>
    public async Task<string?> SaveUploadRuleAsync(ICurrentUser me, string service, Guid? customerId, UploadBody? b, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        if (lists.Get("services").All(s => s.Code != service) || (customerId is { } c && await HeadedAsync(me, c, ct) is null))
        {
            return "not-found";
        }

        var pattern = (b?.Pattern ?? string.Empty).Trim();
        var types = (b?.Types ?? []).Distinct().ToList();
        if (b is not null && !SetupRules.IsPattern(pattern))
        {
            return "pattern";
        }

        if (b is not null && (types.Count == 0 || types.Any(t => !SetupRules.FileTypes.Contains(t))))
        {
            return "types";
        }

        if (b is not null && b.MaxMegabytes is not (>= 1 and <= SetupRules.MaxMegabytes))
        {
            return "max-size";
        }

        var ok = await session.TryUniqueAsync(
            db,
            async token =>
            {
                var row = await db.UploadRules.SingleOrDefaultAsync(u => u.ServiceCode == service && u.CustomerId == customerId, token);
                if (b is null)
                {
                    if (row is not null)
                    {
                        db.UploadRules.Remove(row);
                    }
                }
                else
                {
                    if (row is null)
                    {
                        row = new UploadRule { Id = SequentialId.Create(clock.GetUtcNow()), ServiceCode = service, CustomerId = customerId, NamePattern = pattern, AllowedTypes = string.Empty };
                        db.UploadRules.Add(row);
                    }

                    row.NamePattern = pattern;
                    row.AllowedTypes = string.Join(',', types);
                    row.MaxBytes = b.MaxMegabytes!.Value * SetupRules.Megabyte;
                }

                await db.SaveChangesAsync(token);
                await AuditAsync(me, "upload-rule.save", "catalog.UploadRule", customerId, token, service);
            },
            ct);
        return ok ? null : "changed-elsewhere";
    }

    private static string Tidy(string? value) => string.Join(' ', (value ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries));

    private static bool IsName(string value) => value.Length is >= 2 and <= 200 && !value.Any(char.IsControl);

    private static object UploadView(CodeItem service, UploadRule? own, UploadRule? general)
    {
        var rule = own ?? general;
        var first = UploadDefaults.Of(service.Code);
        return new
        {
            service.Code,
            service.Name,
            Pattern = rule?.NamePattern ?? first.Pattern,
            Types = (rule?.AllowedTypes ?? first.Types).Split(','),
            MaxMegabytes = (rule?.MaxBytes ?? UploadDefaults.MaxBytes) / SetupRules.Megabyte,
            Source = own is not null ? "customer" : general is not null ? "general" : "document",
        };
    }

    private static void Fill(Title row, TitleBody b, bool people)
    {
        row.ActivityCode = b.Activity!;
        row.Name = Tidy(b.Name);
        row.ComplexityLevel = (byte)b.Complexity!.Value;
        row.ThresholdUnitCode = b.ThresholdUnit;
        row.ThresholdValue = b.ThresholdValue;
        row.IsActive = b.IsActive;
        if (people)
        {
            row.PmUserId = b.Pm!.Value;
            row.AccountManagerUserId = b.AccountManager;
        }
    }

    private object Options(IReadOnlyList<Guid> pms, IReadOnlyList<Guid> managers, IReadOnlyDictionary<Guid, string> names) => new
    {
        Activities = lists.Get("activities"),
        Units = lists.Get("workUnits"),
        Cycles = lists.Get("invoiceCycles"),
        Pms = pms.Select(p => new { Id = p, Name = names.GetValueOrDefault(p) }),
        Managers = managers.Select(p => new { Id = p, Name = names.GetValueOrDefault(p) }),
    };

    private string NameIn(string list, string code) => lists.Name(list, code);

    /// <summary>People who hold the title now stay allowed, even if their role ended, so that other things can be changed.</summary>
    private async Task<Dictionary<string, string>> TitleErrorsAsync(Customer customer, TitleBody b, CancellationToken ct, Title? before = null)
    {
        var errors = new Dictionary<string, string>();
        void Check(string field, bool good, string code)
        {
            if (!good)
            {
                errors[field] = code;
            }
        }

        bool In(string list, string? code) => lists.Get(list).Any(i => i.Code == code);
        Check("activity", In("activities", b.Activity), "choose");
        Check("name", IsName(Tidy(b.Name)), "setup-name");
        Check("complexity", b.Complexity is >= 1 and <= 3, "choose");
        Check("pm", b.Pm is { } pm && (pm == before?.PmUserId || (await units.PeopleAsync(customer.BusinessUnitId, "ProjectManager", ct)).Contains(pm)), "choose");
        Check("accountManager", b.AccountManager is not { } am || am == before?.AccountManagerUserId || (await units.PeopleAsync(customer.BusinessUnitId, "Manager", ct)).Contains(am), "choose");
        Check("threshold", (b.ThresholdUnit is null && b.ThresholdValue is null) || (In("workUnits", b.ThresholdUnit) && b.ThresholdValue is > 0 and <= 100_000_000 && decimal.Round(b.ThresholdValue.Value, 2) == b.ThresholdValue), "threshold");
        Check("cycle", In("invoiceCycles", b.Cycle), "choose");
        Check("alertDays", b.AlertDays is >= 0 and <= 30, "alert-days");
        return errors;
    }

    private Task<bool> MayAsync(ICurrentUser me, string action, CancellationToken ct) => permissions.CanAsync(me.UserId, action, ct);

    private Task AuditAsync(ICurrentUser me, string action, string type, Guid? id, CancellationToken ct, string? purpose = null) =>
        audit.WriteAsync(new AuditEvent(action, type, id) { ActorUserId = me.UserId, Purpose = purpose }, ct);

    private Task<Customer> LockAsync(Guid id, CancellationToken ct) => db.Customers.FromSql($"SELECT * FROM [catalog].[Customer] WITH (UPDLOCK, ROWLOCK) WHERE [Id] = {id}").AsNoTracking().SingleAsync(ct);

    /// <summary>The CEO sees all. The others see the customers of units they work for.</summary>
    private async Task<IQueryable<Customer>> VisibleAsync(ICurrentUser me, CancellationToken ct)
    {
        var roles = await permissions.RolesAsync(me.UserId, ct);
        if (roles.Contains("CEO"))
        {
            return db.Customers.AsNoTracking();
        }

        var mine = new HashSet<Guid>();
        foreach (var role in Readers.Where(roles.Contains))
        {
            mine.UnionWith(await units.OfAsync(me.UserId, role, ct));
        }

        return db.Customers.AsNoTracking().Where(c => mine.Contains(c.BusinessUnitId));
    }

    private async Task<Customer?> VisibleAsync(ICurrentUser me, Guid id, CancellationToken ct) => await (await VisibleAsync(me, ct)).SingleOrDefaultAsync(c => c.Id == id, ct);

    private async Task<bool> HeadsAsync(ICurrentUser me, Customer customer, CancellationToken ct) =>
        await MayAsync(me, "setup.customers", ct) && (await units.OfAsync(me.UserId, "BuHead", ct)).Contains(customer.BusinessUnitId);

    private async Task<Customer?> HeadedAsync(ICurrentUser me, Guid id, CancellationToken ct) =>
        await VisibleAsync(me, id, ct) is { } customer && await HeadsAsync(me, customer, ct) ? customer : null;

    private async Task<bool> ManagesAsync(ICurrentUser me, Customer customer, Title title, CancellationToken ct) =>
        await HeadsAsync(me, customer, ct) || (title.PmUserId == me.UserId && await MayAsync(me, "setup.titles", ct) && (await units.OfAsync(me.UserId, "ProjectManager", ct)).Contains(customer.BusinessUnitId));

    private async Task<(Title Title, Customer Customer)?> ManagedAsync(ICurrentUser me, Guid titleId, CancellationToken ct)
    {
        var title = await db.Titles.AsNoTracking().SingleOrDefaultAsync(t => t.Id == titleId, ct);
        return title is not null && await VisibleAsync(me, title.CustomerId, ct) is { } customer && await ManagesAsync(me, customer, title, ct) ? (title, customer) : null;
    }
}
