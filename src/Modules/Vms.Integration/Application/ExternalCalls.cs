using System.Collections.Concurrent;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.EntityFrameworkCore;
using Vms.Contracts;
using Vms.Integration.Data;
using Vms.Integration.Domain;
using Vms.Security;
using Vms.Security.Data;
using Vms.Shared;

namespace Vms.Integration.Application;

/// <summary>The answer of a call: the status and a code or a value.</summary>
public sealed record ExternalAnswer(int Status, object Value)
{
    public static ExternalAnswer Ok(object value) => new(StatusCodes.Status200OK, value);

    public static ExternalAnswer Problem(int status, string code) => new(status, new { status, code });
}

public sealed record ExternalCall(Guid ClientId, string UnknownService, byte[] Body);

/// <summary>Counts the calls of each connected system in the running minute.</summary>
internal sealed class ClientRates(TimeProvider clock)
{
    private readonly ConcurrentDictionary<Guid, (long Minute, int Count)> counts = new();

    public bool Take(Guid client, int limit)
    {
        var minute = clock.GetUtcNow().ToUnixTimeSeconds() / 60;
        return counts.AddOrUpdate(client, (minute, 1), (_, now) => now.Minute == minute ? (minute, now.Count + 1) : (minute, 1)).Count <= limit;
    }
}

/// <summary>Checks who calls, that the call is new, and logs it. Only then the work begins.</summary>
internal sealed class ExternalCalls(IntegrationDbContext db, DbSession session, IPiiProtector pii, ClientRates rates, TimeProvider clock)
{
    private const int MaxJson = 64 * 1024;
    private const int MaxFile = 100 * 1024 * 1024;
    private static readonly TimeSpan Window = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan KeepAnswers = TimeSpan.FromDays(7);
    private static readonly TimeSpan Lost = TimeSpan.FromMinutes(2);
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public async Task<IResult> RunAsync(HttpContext http, string operation, string? externalId, bool isFile, Func<ExternalCall, Task<ExternalAnswer>> work, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(http);
        ArgumentNullException.ThrowIfNull(work);
        var started = clock.GetTimestamp();
        var correlation = Guid.NewGuid();
        http.Response.Headers["X-Correlation-Id"] = correlation.ToString("D");
        http.Response.Headers.CacheControl = "no-store";
        Guid? clientId = null;
        byte[] body = [];
        ExternalAnswer? answer = null;
        string? repeated = null;
        IdempotencyKey? claim = null;
        try
        {
            var (client, content, refused) = await CheckAsync(http, operation, isFile, ct);
            clientId = client?.Id;
            body = content;
            if (refused is not null)
            {
                answer = refused;
            }
            else
            {
                var key = http.Request.Headers[RequestSignature.IdempotencyHeader].ToString();
                if (!HttpMethods.IsGet(http.Request.Method))
                {
                    (claim, answer, repeated) = await ClaimAsync(client!, key, http, body, ct);
                }

                answer ??= await work(new ExternalCall(client!.Id, client.UnknownServiceCode, body));
            }
        }
        catch (Exception)
        {
            if (claim is not null)
            {
                await ReleaseAsync(claim);
            }

            await LogAsync(clientId, operation, externalId, "error", StatusCodes.Status500InternalServerError, started, correlation, isFile ? null : BodyMask.Of(body), CancellationToken.None);
            throw;
        }

        var text = repeated ?? JsonSerializer.Serialize(answer.Value, Json);
        if (claim is not null)
        {
            await KeepAsync(claim, answer.Status, text, ct);
        }

        var code = repeated is not null ? "repeated" : answer.Status < 400 ? "ok" : "refused";
        await LogAsync(clientId, operation, externalId, code, answer.Status, started, correlation, isFile ? null : BodyMask.Of(body), ct);
        return Results.Content(text, answer.Status < 400 ? "application/json" : "application/problem+json", Encoding.UTF8, answer.Status);
    }

    /// <summary>Key, time, signature, right and rate. Nothing is read before the key and the time are fine.</summary>
    private async Task<(Client? Client, byte[] Body, ExternalAnswer? Refused)> CheckAsync(HttpContext http, string operation, bool isFile, CancellationToken ct)
    {
        var headers = http.Request.Headers;
        var keyId = headers[RequestSignature.KeyHeader].ToString();
        var time = headers[RequestSignature.TimeHeader].ToString();
        var given = headers[RequestSignature.SignatureHeader].ToString();
        var idempotency = headers[RequestSignature.IdempotencyHeader].ToString();
        var denied = ExternalAnswer.Problem(StatusCodes.Status401Unauthorized, "signature");
        var client = keyId.Length is > 0 and <= 60 ? await db.Clients.AsNoTracking().SingleOrDefaultAsync(c => c.KeyId == keyId && c.State == "Active", ct) : null;
        if (client is null || !long.TryParse(time, NumberStyles.None, CultureInfo.InvariantCulture, out var seconds) || Math.Abs(clock.GetUtcNow().ToUnixTimeSeconds() - seconds) > (long)Window.TotalSeconds)
        {
            return (client, [], denied);
        }

        // Wrong signatures count as well, so nobody can try without end.
        if (!rates.Take(client.Id, client.RatePerMinute))
        {
            return (client, [], ExternalAnswer.Problem(StatusCodes.Status429TooManyRequests, "too-many"));
        }

        var max = isFile ? MaxFile : MaxJson;
        if (http.Features.Get<IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } size)
        {
            size.MaxRequestBodySize = max + 1;
        }

        var length = http.Request.ContentLength ?? (HttpMethods.IsGet(http.Request.Method) ? 0 : -1);
        if (length < 0 || length > max)
        {
            return (client, [], ExternalAnswer.Problem(length < 0 ? StatusCodes.Status411LengthRequired : StatusCodes.Status413PayloadTooLarge, "size"));
        }

        var body = new byte[(int)length];
        await http.Request.Body.ReadExactlyAsync(body, ct);
        var address = http.Request.PathBase.Add(http.Request.Path).ToUriComponent() + http.Request.QueryString.ToUriComponent();
        if (!await IsSignedAsync(client, http.Request.Method, address, time, body, idempotency, given, ct) || !await IsFirstAsync(client, given, ct))
        {
            return (client, [], denied);
        }

        if (!client.AllowedOperations.Split(',').Contains(operation))
        {
            return (client, body, ExternalAnswer.Problem(StatusCodes.Status403Forbidden, "not-allowed"));
        }

        return HttpMethods.IsGet(http.Request.Method) || (idempotency.Length is >= 16 and <= 80 && idempotency.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_'))
            ? (client, body, null)
            : (client, body, ExternalAnswer.Problem(StatusCodes.Status400BadRequest, "idempotency-key"));
    }

    private async Task<bool> IsSignedAsync(Client client, string method, string address, string time, byte[] body, string idempotency, string given, CancellationToken ct)
    {
        var secrets = new List<(EncryptedValue Value, string Column)> { (client.SecretEnc, "SecretEnc") };
        if (client.OldSecretEnc is { } old && client.OldSecretUntil > Now)
        {
            secrets.Add((old, "OldSecretEnc"));
        }

        foreach (var (value, column) in secrets)
        {
            var secret = await pii.UnprotectAsync(value, Clients.SecretPlace(client, column), ct);
            if (RequestSignature.IsSame(RequestSignature.Compute(secret, method, address, time, body, idempotency), given))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>A copied call is refused while its time is still valid. Later its time refuses it.</summary>
    private Task<bool> IsFirstAsync(Client client, string signature, CancellationToken ct) => session.TryUniqueAsync(
        db,
        async token =>
        {
            db.Signatures.Add(new UsedSignature { Id = SequentialId.Create(clock.GetUtcNow()), ClientId = client.Id, SignatureHash = SHA256.HashData(Encoding.ASCII.GetBytes(signature)), ExpiresAt = Now + Window + Window });
            await db.SaveChangesAsync(token);
        },
        ct);

    /// <summary>The first call with a key does the work. Others get its answer (INT-04).</summary>
    private async Task<(IdempotencyKey? Claim, ExternalAnswer? Answer, string? Repeated)> ClaimAsync(Client client, string key, HttpContext http, byte[] body, CancellationToken ct)
    {
        var hash = SHA256.HashData([.. Encoding.UTF8.GetBytes(http.Request.Method + http.Request.Path + http.Request.QueryString + http.Request.Headers["X-File-Name"] + "\n"), .. body]);
        var row = new IdempotencyKey { Id = SequentialId.Create(clock.GetUtcNow()), ClientId = client.Id, SubjectId = WellKnown.OrganizationSubject, KeyValue = key, RequestHash = hash, CreatedAt = Now, ExpiresAt = Now + KeepAnswers };
        if (await session.TryUniqueAsync(
            db,
            async token =>
            {
                db.Keys.Add(row);
                await db.SaveChangesAsync(token);
            },
            ct))
        {
            return (row, null, null);
        }

        var first = await db.Keys.AsNoTracking().SingleOrDefaultAsync(k => k.ClientId == client.Id && k.KeyValue == key, ct);
        if (first is null)
        {
            return (null, ExternalAnswer.Problem(StatusCodes.Status409Conflict, "in-progress"), null);
        }

        if (!first.RequestHash.AsSpan().SequenceEqual(hash))
        {
            return (null, ExternalAnswer.Problem(StatusCodes.Status422UnprocessableEntity, "idempotency-other"), null);
        }

        if (first is { HttpStatus: { } status, ResponseEnc: { } response })
        {
            return (null, new ExternalAnswer(status, string.Empty), await pii.UnprotectAsync(response, AnswerPlace(first), ct));
        }

        // Work that was lost in a restart is done again by the next call.
        var before = Now - Lost;
        var now = Now;
        return first.CreatedAt < before && await db.Keys.Where(k => k.Id == first.Id && k.HttpStatus == null && k.CreatedAt == first.CreatedAt).ExecuteUpdateAsync(u => u.SetProperty(k => k.CreatedAt, now), ct) == 1
            ? (first, null, null)
            : (null, ExternalAnswer.Problem(StatusCodes.Status409Conflict, "in-progress"), null);
    }

    private async Task KeepAsync(IdempotencyKey claim, int status, string text, CancellationToken ct)
    {
        var response = await pii.ProtectAsync(text, AnswerPlace(claim), ct);
        await session.RunAsync(
            async token =>
            {
                await session.JoinAsync(db, token);
                await db.Keys.Where(k => k.Id == claim.Id).ExecuteUpdateAsync(u => u.SetProperty(k => k.HttpStatus, status).SetProperty(k => k.ResponseEnc, response), token);
            },
            ct);
    }

    private Task ReleaseAsync(IdempotencyKey claim) => session.RunAsync(
        async token =>
        {
            await session.JoinAsync(db, token);
            await db.Keys.Where(k => k.Id == claim.Id && k.HttpStatus == null).ExecuteDeleteAsync(token);
        },
        CancellationToken.None);

    private async Task LogAsync(Guid? client, string operation, string? externalId, string result, int status, long started, Guid correlation, string? masked, CancellationToken ct)
    {
        var id = SequentialId.Create(clock.GetUtcNow());
        var body = masked is null ? null : await pii.ProtectAsync(masked, Clients.BodyPlace(id), ct);
        await session.RunAsync(
            async token =>
            {
                await session.JoinAsync(db, token);
                db.Calls.Add(new CallLog
                {
                    Id = id,
                    ClientId = client,
                    SubjectId = WellKnown.OrganizationSubject,
                    DirectionCode = "in",
                    OperationCode = operation,
                    ExternalId = Clients.IsExternalId(externalId) ? externalId : null,
                    ResultCode = result,
                    HttpStatus = status,
                    DurationMs = (int)clock.GetElapsedTime(started).TotalMilliseconds,
                    CorrelationId = correlation,
                    MaskedBodyEnc = body,
                    CalledAt = Now,
                });
                await db.SaveChangesAsync(token);
            },
            ct);
    }

    private static PiiLocation AnswerPlace(IdempotencyKey k) => new("integration.IdempotencyKey", "ResponseEnc", k.Id, k.SubjectId, DataGroup.Communication);
}
