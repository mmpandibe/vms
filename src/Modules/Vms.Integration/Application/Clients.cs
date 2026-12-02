using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Vms.Contracts;
using Vms.Integration.Data;
using Vms.Security;
using Vms.Security.Data;
using Vms.Shared;

namespace Vms.Integration.Application;

public sealed record ClientBody(string? Name, IReadOnlyList<string>? Operations, IReadOnlyList<Guid>? Customers, string? UnknownService, int? RatePerMinute, string? EventUrl, bool IsActive, string? Version);

public sealed record PartnerBody(Guid? VendorId, string? Code);

public sealed record CallSearch(Guid? Client, string? Result, string? Direction, int? Page);

/// <summary>The connected systems, for the Technology Admin.</summary>
public sealed partial class Clients(IntegrationDbContext db, SharedDbContext shared, DbSession session, IPiiProtector pii, IAuditLog audit, IJobSetup setup, IVendorDetails details, IConfiguration configuration, TimeProvider clock)
{
    public static readonly IReadOnlyList<string> Operations = ["job.create", "job.files", "job.allocation", "job.completion", "job.withdrawal", "job.read"];

    private const string RecordType = "integration.Client";
    private const int PageSize = 50;
    private static readonly TimeSpan Overlap = TimeSpan.FromDays(7);

    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public static bool IsExternalId(string? value) => value is not null && ExternalId().IsMatch(value);

    public async Task<object> ListAsync(ICurrentUser me, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        var rows = await db.Clients.AsNoTracking().OrderBy(c => c.Name).ToListAsync(ct);
        var customers = await db.Customers.AsNoTracking().ToListAsync(ct);
        var partners = await db.Vendors.AsNoTracking().OrderBy(v => v.PartnerCode).ToListAsync(ct);
        var all = await setup.CustomersAsync(ct);
        var possible = new Dictionary<Guid, IReadOnlyCollection<Guid>>();
        foreach (var c in rows)
        {
            possible[c.Id] = await setup.VendorsOfAsync([.. customers.Where(x => x.ClientId == c.Id).Select(x => x.CustomerId)], ct);
        }

        var lines = await details.LinesAsync(me.UserId, [.. possible.Values.SelectMany(v => v).Concat(partners.Select(p => p.VendorId)).Distinct()], ct);
        string Name(Guid vendor) => lines.GetValueOrDefault(vendor)?.Name ?? "Vendor";
        return new
        {
            Operations,
            Customers = all.Select(c => new { c.Id, c.Name }),
            Clients = rows.Select(c => new
            {
                c.Id,
                c.Name,
                c.KeyId,
                Operations = c.AllowedOperations.Split(','),
                Customers = customers.Where(x => x.ClientId == c.Id).Select(x => x.CustomerId),
                UnknownService = c.UnknownServiceCode,
                c.RatePerMinute,
                c.EventUrl,
                IsActive = c.State == "Active",
                OldSecretUntil = c.OldSecretUntil > Now ? c.OldSecretUntil : null,
                Version = Convert.ToBase64String(c.RowVersion),
                Vendors = partners.Where(p => p.ClientId == c.Id).Select(p => new { p.Id, p.VendorId, Name = Name(p.VendorId), Code = p.PartnerCode }),
                Candidates = possible[c.Id].Where(v => !partners.Exists(p => p.ClientId == c.Id && p.VendorId == v)).Select(v => new { VendorId = v, Name = Name(v) }).OrderBy(v => v.Name, StringComparer.OrdinalIgnoreCase),
            }),
            Failed = await FailedAsync(ct),
        };
    }

    /// <summary>The secret is in this answer only.</summary>
    public async Task<(object? Made, IReadOnlyDictionary<string, string>? Errors)> AddAsync(ICurrentUser me, ClientBody b, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        ArgumentNullException.ThrowIfNull(b);
        var errors = await ErrorsAsync(b, ct);
        if (errors.Count > 0)
        {
            return (null, errors);
        }

        var id = SequentialId.Create(clock.GetUtcNow());
        var secret = NewSecret();
        var keyId = "vms-" + Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(8));
        var client = new Client { Id = id, Name = string.Empty, KeyId = keyId, SubjectId = WellKnown.OrganizationSubject, SecretEnc = null!, AllowedOperations = string.Empty, UnknownServiceCode = string.Empty, State = "Active", CreatedAt = Now };
        client.SecretEnc = await pii.ProtectAsync(secret, SecretPlace(client, "SecretEnc"), ct);
        await session.RunAsync(
            async token =>
            {
                await session.JoinAsync(db, token);
                db.ChangeTracker.Clear();
                Fill(client, b);
                db.Clients.Add(client);
                db.Customers.AddRange(Customers(id, b));
                await db.SaveChangesAsync(token);
                await AuditAsync(me, "client.add", id, token);
            },
            ct);
        return (new { Id = id, KeyId = keyId, Secret = secret }, null);
    }

    public async Task<(string? Problem, IReadOnlyDictionary<string, string>? Errors)> ChangeAsync(ICurrentUser me, Guid id, ClientBody b, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        ArgumentNullException.ThrowIfNull(b);
        var errors = await ErrorsAsync(b, ct);
        if (errors.Count > 0)
        {
            return (null, errors);
        }

        string? problem = null;
        await session.RunAsync(
            async token =>
            {
                await session.JoinAsync(db, token);
                if (await LockAsync(id, token) is not { } client)
                {
                    problem = "not-found";
                    return;
                }

                if (b.Version != Convert.ToBase64String(client.RowVersion))
                {
                    problem = "changed-elsewhere";
                    return;
                }

                Fill(client, b);
                await db.Customers.Where(c => c.ClientId == id).ExecuteDeleteAsync(token);
                db.Customers.AddRange(Customers(id, b));
                await db.SaveChangesAsync(token);
                await AuditAsync(me, "client.change", id, token);
            },
            ct);
        return (problem, null);
    }

    /// <summary>A new secret. The one before stays valid for some days, so that the other side can change it without a gap.</summary>
    public async Task<string?> RenewAsync(ICurrentUser me, Guid id, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        var secret = NewSecret();
        var ok = false;
        await session.RunAsync(
            async token =>
            {
                await session.JoinAsync(db, token);
                if (await LockAsync(id, token) is not { } client)
                {
                    return;
                }

                var old = await pii.UnprotectAsync(client.SecretEnc, SecretPlace(client, "SecretEnc"), token);
                client.OldSecretEnc = await pii.ProtectAsync(old, SecretPlace(client, "OldSecretEnc"), token);
                client.OldSecretUntil = Now + Overlap;
                client.SecretEnc = await pii.ProtectAsync(secret, SecretPlace(client, "SecretEnc"), token);
                await db.SaveChangesAsync(token);
                await AuditAsync(me, "client.renew", id, token);
                ok = true;
            },
            ct);
        return ok ? secret : null;
    }

    /// <summary>Problems: not-found, partner-code, choose, partner-used.</summary>
    public async Task<string?> AddVendorAsync(ICurrentUser me, Guid id, PartnerBody b, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        ArgumentNullException.ThrowIfNull(b);
        if (!await db.Clients.AnyAsync(c => c.Id == id, ct))
        {
            return "not-found";
        }

        if (!IsExternalId(b.Code))
        {
            return "partner-code";
        }

        var customers = await db.Customers.AsNoTracking().Where(c => c.ClientId == id).Select(c => c.CustomerId).ToListAsync(ct);
        if (b.VendorId is not { } vendor || !(await setup.VendorsOfAsync(customers, ct)).Contains(vendor))
        {
            return "choose";
        }

        var row = SequentialId.Create(clock.GetUtcNow());
        return await session.TryUniqueAsync(
            db,
            async token =>
            {
                db.Vendors.Add(new PartnerVendor { Id = row, ClientId = id, VendorId = vendor, PartnerCode = b.Code! });
                await db.SaveChangesAsync(token);
                await AuditAsync(me, "client.vendor-add", row, token);
            },
            ct) ? null : "partner-used";
    }

    public async Task<bool> RemoveVendorAsync(ICurrentUser me, Guid id, Guid partner, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        var ok = false;
        await session.RunAsync(
            async token =>
            {
                await session.JoinAsync(db, token);
                ok = await db.Vendors.Where(v => v.Id == partner && v.ClientId == id).ExecuteDeleteAsync(token) == 1;
                if (ok)
                {
                    await AuditAsync(me, "client.vendor-remove", partner, token);
                }
            },
            ct);
        return ok;
    }

    /// <summary>The call log. The masked body is opened one by one.</summary>
    public async Task<object> CallsAsync(CallSearch q, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(q);
        var rows = db.Calls.AsNoTracking().Where(c => (q.Client == null || c.ClientId == q.Client) && (q.Result == null || c.ResultCode == q.Result) && (q.Direction == null || c.DirectionCode == q.Direction));
        var total = await rows.CountAsync(ct);
        var page = Math.Max(0, q.Page ?? 0);
        var found = await rows.OrderByDescending(c => c.CalledAt).ThenByDescending(c => c.Id).Skip(page * PageSize).Take(PageSize).ToListAsync(ct);
        var names = await db.Clients.AsNoTracking().ToDictionaryAsync(c => c.Id, c => c.Name, ct);
        return new
        {
            Total = total,
            Page = page,
            Pages = Math.Max(1, (total + PageSize - 1) / PageSize),
            Calls = found.Select(c => new { c.Id, Client = c.ClientId is { } k ? names.GetValueOrDefault(k) : null, Direction = c.DirectionCode, Operation = c.OperationCode, c.ExternalId, Result = c.ResultCode, c.HttpStatus, c.DurationMs, c.CorrelationId, c.CalledAt, HasBody = c.MaskedBodyEnc is not null }),
        };
    }

    public async Task<string?> BodyAsync(ICurrentUser me, Guid call, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        if (await db.Calls.AsNoTracking().Where(c => c.Id == call).Select(c => c.MaskedBodyEnc).SingleOrDefaultAsync(ct) is not { } body)
        {
            return null;
        }

        await session.RunAsync(t => AuditAsync(me, "client.call-body", call, t), ct);
        return await pii.UnprotectAsync(body, BodyPlace(call), ct);
    }

    /// <summary>An event that failed for good is sent again.</summary>
    public async Task<bool> ResendAsync(ICurrentUser me, Guid id, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        var now = Now;
        var ok = false;
        await session.RunAsync(
            async token =>
            {
                await session.JoinAsync(shared, token);
                ok = await shared.Outbox.Where(o => o.Id == id && o.SentAt == null && o.NextAttemptAt == null).ExecuteUpdateAsync(u => u.SetProperty(o => o.Attempts, 0).SetProperty(o => o.NextAttemptAt, now), token) == 1;
                if (ok)
                {
                    await AuditAsync(me, "client.event-resend", id, token);
                }
            },
            ct);
        return ok;
    }

    internal static PiiLocation SecretPlace(Client c, string column) => new(RecordType, column, c.Id, c.SubjectId, DataGroup.Communication);

    internal static PiiLocation BodyPlace(Guid call) => new("integration.CallLog", "MaskedBodyEnc", call, WellKnown.OrganizationSubject, DataGroup.Communication);

    private static string NewSecret() => Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32));

    private static void Fill(Client c, ClientBody b)
    {
        c.Name = b.Name!.Trim();
        c.AllowedOperations = string.Join(',', Operations.Where(b.Operations!.Contains));
        c.UnknownServiceCode = b.UnknownService!;
        c.RatePerMinute = b.RatePerMinute!.Value;
        c.EventUrl = string.IsNullOrWhiteSpace(b.EventUrl) ? null : b.EventUrl.Trim();
        c.State = b.IsActive ? "Active" : "Stopped";
    }

    private IEnumerable<ClientCustomer> Customers(Guid id, ClientBody b) => b.Customers!.Distinct().Select(c => new ClientCustomer { Id = SequentialId.Create(clock.GetUtcNow()), ClientId = id, CustomerId = c });

    private async Task<Dictionary<string, string>> ErrorsAsync(ClientBody b, CancellationToken ct)
    {
        var errors = new Dictionary<string, string>();
        var name = b.Name?.Trim() ?? string.Empty;
        if (name.Length is < 2 or > 100 || name.Any(char.IsControl))
        {
            errors["name"] = "setup-name";
        }

        if (b.Operations is not { Count: > 0 } operations || operations.Any(o => !Operations.Contains(o)))
        {
            errors["operations"] = "choose";
        }

        var known = (await setup.CustomersAsync(ct)).Select(c => c.Id).ToHashSet();
        if (b.Customers is not { Count: > 0 } customers || customers.Any(c => !known.Contains(c)))
        {
            errors["customers"] = "choose";
        }

        if (b.UnknownService is not ("refuse" or "manual"))
        {
            errors["unknownService"] = "choose";
        }

        if (b.RatePerMinute is not (>= 1 and <= 1000))
        {
            errors["rate"] = "client-rate";
        }

        // Events go out encrypted. Only a development or test server may send to its own computer.
        if (!string.IsNullOrWhiteSpace(b.EventUrl)
            && (!Uri.TryCreate(b.EventUrl.Trim(), UriKind.Absolute, out var url) || url.AbsoluteUri.Length > 400 || url.UserInfo.Length > 0 || url.Fragment.Length > 0
                || !(url.IsLoopback ? configuration.GetValue("Integration:AllowLocalEvents", false) && url.Scheme is "http" or "https" : url.Scheme == Uri.UriSchemeHttps)))
        {
            errors["eventUrl"] = "event-url";
        }

        return errors;
    }

    private async Task<object> FailedAsync(CancellationToken ct) =>
        (await shared.Outbox.AsNoTracking().Where(o => o.SentAt == null && o.NextAttemptAt == null).OrderByDescending(o => o.CreatedAt).Take(100).ToListAsync(ct))
            .Select(o => new { o.Id, o.EventType, o.CreatedAt, o.Attempts, JobEvents.Read(o)?.ExternalId, ClientId = JobEvents.Read(o)?.ClientId });

    private Task<Client?> LockAsync(Guid id, CancellationToken ct)
    {
        db.ChangeTracker.Clear();
        return db.Clients.FromSql($"SELECT * FROM [integration].[Client] WITH (UPDLOCK, ROWLOCK) WHERE [Id] = {id}").SingleOrDefaultAsync(ct);
    }

    private Task AuditAsync(ICurrentUser me, string action, Guid id, CancellationToken ct) => audit.WriteAsync(new AuditEvent(action, RecordType, id) { ActorUserId = me.UserId }, ct);

    [GeneratedRegex("^[A-Za-z0-9][A-Za-z0-9._-]{0,59}$")]
    private static partial Regex ExternalId();
}
