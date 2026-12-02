using System.Globalization;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Vms.Contracts;
using Vms.Integration.Data;
using Vms.Integration.Domain;
using Vms.Security;
using Vms.Security.Data;
using Vms.Shared;

namespace Vms.Integration.Application;

/// <summary>Events for other systems, at least once. A failing one is tried again with growing waits, at most ten times.</summary>
internal sealed class JobEvents(IntegrationDbContext db, SharedDbContext shared, DbSession session, IPiiProtector pii, IHttpClientFactory http, TimeProvider clock) : IJobEvents
{
    public const string HttpName = "vms-events";
    private const int MaxAttempts = 10;
    private static readonly TimeSpan KeepCalls = TimeSpan.FromDays(90);
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public async Task PublishAsync(string type, JobEvent e, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(e);
        if (!await db.Clients.AnyAsync(c => c.Id == e.ClientId && c.EventUrl != null && c.State == "Active", ct))
        {
            return;
        }

        await session.JoinAsync(shared, ct);
        shared.Outbox.Add(new Outbox { Id = SequentialId.Create(clock.GetUtcNow()), EventType = type, PayloadJson = JsonSerializer.Serialize(e, Json), CreatedAt = Now, NextAttemptAt = Now });
        await shared.SaveChangesAsync(ct);
    }

    public static JobEvent? Read(Outbox row)
    {
        try
        {
            return JsonSerializer.Deserialize<JobEvent>(row.PayloadJson, Json);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public async Task<int> SendDueAsync(CancellationToken ct)
    {
        var now = Now;
        var sent = 0;

        // The order of a job's events is kept as far as none fails.
        foreach (var row in await shared.Outbox.AsNoTracking().Where(o => o.SentAt == null && o.NextAttemptAt <= now).OrderBy(o => o.CreatedAt).ThenBy(o => o.Id).Take(50).ToListAsync(ct))
        {
            // Claimed first, so that two servers never send the same event at the same time.
            var attempts = row.Attempts + 1;
            DateTime? next = attempts >= MaxAttempts ? null : now + TimeSpan.FromMinutes(Math.Pow(2, attempts - 1));
            var claimed = await shared.Outbox.Where(o => o.Id == row.Id && o.SentAt == null && o.Attempts == row.Attempts && o.NextAttemptAt == row.NextAttemptAt)
                .ExecuteUpdateAsync(u => u.SetProperty(o => o.Attempts, attempts).SetProperty(o => o.NextAttemptAt, next), ct);
            if (claimed == 1 && Read(row) is { } e && await SendAsync(row, e, ct))
            {
                var at = Now;
                await shared.Outbox.Where(o => o.Id == row.Id).ExecuteUpdateAsync(u => u.SetProperty(o => o.SentAt, at), ct);
                sent++;
            }
        }

        return sent;
    }

    /// <summary>What is older than its time to keep goes.</summary>
    public async Task CleanAsync(CancellationToken ct)
    {
        var now = Now;
        var before = now - KeepCalls;
        await db.Signatures.Where(s => s.ExpiresAt < now).ExecuteDeleteAsync(ct);
        await db.Keys.Where(k => k.ExpiresAt < now).ExecuteDeleteAsync(ct);
        await db.Calls.Where(c => c.CalledAt < before).ExecuteDeleteAsync(ct);
        await shared.Outbox.Where(o => o.CreatedAt < before && (o.SentAt != null || o.NextAttemptAt == null)).ExecuteDeleteAsync(ct);
    }

    private async Task<bool> SendAsync(Outbox row, JobEvent e, CancellationToken ct)
    {
        var client = await db.Clients.AsNoTracking().SingleOrDefaultAsync(c => c.Id == e.ClientId, ct);
        if (client is not { EventUrl: { } address, State: "Active" })
        {
            return false;
        }

        var vendor = e.VendorId is { } v ? await db.Vendors.AsNoTracking().Where(p => p.ClientId == client.Id && p.VendorId == v).Select(p => p.PartnerCode).SingleOrDefaultAsync(ct) : null;
        var body = JsonSerializer.SerializeToUtf8Bytes(new { eventId = row.Id, type = row.EventType, occurredAt = DateTime.SpecifyKind(row.CreatedAt, DateTimeKind.Utc), externalId = e.ExternalId, jobKey = e.Key, state = e.State, vendorCode = vendor }, Json);
        var secret = await pii.UnprotectAsync(client.SecretEnc, Clients.SecretPlace(client, "SecretEnc"), ct);
        var url = new Uri(address);
        var time = clock.GetUtcNow().ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture);
        var key = row.Id.ToString("D");
        var started = clock.GetTimestamp();
        var status = 0;
        try
        {
            using var message = new HttpRequestMessage(HttpMethod.Post, url) { Content = new ByteArrayContent(body) };
            message.Content.Headers.ContentType = new("application/json");
            message.Headers.Add(RequestSignature.KeyHeader, client.KeyId);
            message.Headers.Add(RequestSignature.TimeHeader, time);
            message.Headers.Add(RequestSignature.IdempotencyHeader, key);
            message.Headers.Add(RequestSignature.SignatureHeader, RequestSignature.Compute(secret, "POST", url.PathAndQuery, time, body, key));
            using var caller = http.CreateClient(HttpName);
            using var answer = await caller.SendAsync(message, HttpCompletionOption.ResponseHeadersRead, ct);
            status = (int)answer.StatusCode;
        }
        catch (Exception x) when (x is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            // Not reached, or too slow. It is tried again.
        }

        var good = status is >= 200 and < 300;
        var id = SequentialId.Create(clock.GetUtcNow());
        var masked = await pii.ProtectAsync(BodyMask.Of(body)!, Clients.BodyPlace(id), ct);
        await session.RunAsync(
            async token =>
            {
                await session.JoinAsync(db, token);
                db.Calls.Add(new CallLog
                {
                    Id = id,
                    ClientId = client.Id,
                    SubjectId = WellKnown.OrganizationSubject,
                    DirectionCode = "out",
                    OperationCode = row.EventType,
                    ExternalId = e.ExternalId,
                    ResultCode = good ? "ok" : "failed",
                    HttpStatus = status,
                    DurationMs = (int)clock.GetElapsedTime(started).TotalMilliseconds,
                    CorrelationId = row.Id,
                    MaskedBodyEnc = masked,
                    CalledAt = Now,
                });
                await db.SaveChangesAsync(token);
            },
            ct);
        return good;
    }
}

internal sealed partial class EventWorker(IServiceScopeFactory scopes, IConfiguration configuration, TimeProvider clock, ILogger<EventWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(configuration.GetValue("Integration:SendEverySeconds", 15)), clock);
        var cleaned = DateTimeOffset.MinValue;
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var events = scope.ServiceProvider.GetRequiredService<JobEvents>();
                await events.SendDueAsync(stoppingToken);
                if (clock.GetUtcNow() - cleaned > TimeSpan.FromHours(6))
                {
                    await events.CleanAsync(stoppingToken);
                    cleaned = clock.GetUtcNow();
                }
            }
#pragma warning disable CA1031 // The next run tries again
            catch (Exception e) when (e is not OperationCanceledException)
#pragma warning restore CA1031
            {
                Failed(logger, e.GetType().Name);
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Sending events failed: {Type}")]
    private static partial void Failed(ILogger logger, string type);
}
