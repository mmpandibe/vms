using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using Vms.Shared;

// Stands in for SMART, nCollab or a workflow system until their specifications arrive (INT-07).
// The key and the secret come from the environment, so that they are in no command history.
var key = Environment.GetEnvironmentVariable("VMS_STUB_KEY");
var secret = Environment.GetEnvironmentVariable("VMS_STUB_SECRET");
if (string.IsNullOrEmpty(key) || string.IsNullOrEmpty(secret) || args.Length == 0)
{
    Console.WriteLine("Set VMS_STUB_KEY and VMS_STUB_SECRET, then use one of:");
    Console.WriteLine("  run <address> <customer code> <title code> <service> <unit> [vendor code]");
    Console.WriteLine("  listen <port> [slow|refuse]");
    return 1;
}

return args[0] switch
{
    "run" when args.Length >= 6 => await RunAsync(),
    "listen" when args.Length >= 2 => await ListenAsync(),
    _ => 1,
};

async Task<int> RunAsync()
{
    var address = new Uri(args[1]);
    if (!address.IsLoopback)
    {
        Console.WriteLine("The stub calls this computer only.");
        return 1;
    }

    // The certificate of a development server may be unknown. This is fine here, because the stub never leaves this computer.
    using var handler = new HttpClientHandler { ServerCertificateCustomValidationCallback = HttpClientHandler.DangerousAcceptAnyServerCertificateValidator };
    using var http = new HttpClient(handler) { BaseAddress = address };
    var id = "STUB-" + DateTime.UtcNow.ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture);
    var failures = 0;

    byte[] Job(string externalId, string service, string allocation) => JsonSerializer.SerializeToUtf8Bytes(new
    {
        externalId, customerCode = args[2], titleCode = args[3], articleId = externalId, service, amount = 5, unit = args[5], dueDate = DateTime.UtcNow.AddDays(10).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), priority = "Medium", allocation,
    });

    async Task<int> CallAsync(string what, int expected, HttpMethod method, string path, byte[] body, string? idempotency = null, int late = 0, bool wrong = false, string? fileName = null)
    {
        var target = new Uri(address, path);
        var time = DateTimeOffset.UtcNow.AddSeconds(-late).ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture);
        idempotency ??= method == HttpMethod.Get ? string.Empty : Guid.NewGuid().ToString("D");
        using var message = new HttpRequestMessage(method, target) { Content = method == HttpMethod.Get ? null : new ByteArrayContent(body) };
        message.Headers.Add(RequestSignature.KeyHeader, key);
        message.Headers.Add(RequestSignature.TimeHeader, time);
        message.Headers.Add(RequestSignature.SignatureHeader, RequestSignature.Compute(wrong ? "wrong" : secret, method.Method, target.PathAndQuery, time, body, idempotency));
        if (idempotency.Length > 0)
        {
            message.Headers.Add(RequestSignature.IdempotencyHeader, idempotency);
        }

        if (fileName is not null)
        {
            message.Headers.Add("X-File-Name", fileName);
        }

        using var answer = await http.SendAsync(message);
        var status = (int)answer.StatusCode;
        var good = status == expected;
        failures += good ? 0 : 1;
        Console.WriteLine($"{(good ? "ok  " : "FAIL")} {what}: {status} {await answer.Content.ReadAsStringAsync()}");
        return status;
    }

    var repeat = Guid.NewGuid().ToString("D");
    await CallAsync("new job", 201, HttpMethod.Post, "/ext/v1/jobs", Job(id, args[4], "vms"), repeat);
    // A repeat is signed anew. In the same second it would be a copy of the same signature, which is refused.
    await Task.Delay(TimeSpan.FromSeconds(1.2));
    await CallAsync("the same call again gives the first answer", 201, HttpMethod.Post, "/ext/v1/jobs", Job(id, args[4], "vms"), repeat);
    await CallAsync("the same key with other content", 422, HttpMethod.Post, "/ext/v1/jobs", Job(id + "-X", args[4], "vms"), repeat);
    await CallAsync("the same job with a new key", 409, HttpMethod.Post, "/ext/v1/jobs", Job(id, args[4], "vms"));
    await CallAsync("wrong signature", 401, HttpMethod.Post, "/ext/v1/jobs", Job(id + "-W", args[4], "vms"), wrong: true);
    await CallAsync("six minutes late", 401, HttpMethod.Post, "/ext/v1/jobs", Job(id + "-L", args[4], "vms"), late: 360);
    await CallAsync("not JSON", 400, HttpMethod.Post, "/ext/v1/jobs", Encoding.UTF8.GetBytes("{"));
    await CallAsync("unknown title", 400, HttpMethod.Post, "/ext/v1/jobs", Encoding.UTF8.GetBytes("{\"externalId\":\"A\",\"customerCode\":\"NONE\",\"titleCode\":\"NONE\"}"));
    await CallAsync("a program as file", 400, HttpMethod.Post, $"/ext/v1/jobs/{id}/files", Encoding.ASCII.GetBytes("MZ"), fileName: "program.exe");
    await CallAsync("the last file, then VMS allocates", 200, HttpMethod.Post, $"/ext/v1/jobs/{id}/files", Encoding.ASCII.GetBytes("%PDF-1.7 from the stub"), fileName: id + ".pdf");
    await CallAsync("status", 200, HttpMethod.Get, $"/ext/v1/jobs/{id}", []);
    if (args.Length > 6)
    {
        await CallAsync("job that the other system allocates", 201, HttpMethod.Post, "/ext/v1/jobs", Job(id + "-P", args[4], "partner"));
        await CallAsync("its allocation", 200, HttpMethod.Put, $"/ext/v1/jobs/{id}-P/allocation", JsonSerializer.SerializeToUtf8Bytes(new { vendorCode = args[6] }));
        await CallAsync("its completion", 200, HttpMethod.Post, $"/ext/v1/jobs/{id}-P/completion", Encoding.UTF8.GetBytes("{}"));
        await CallAsync("completion twice", 409, HttpMethod.Post, $"/ext/v1/jobs/{id}-P/completion", Encoding.UTF8.GetBytes("{}"));
    }

    await CallAsync("withdrawal", 200, HttpMethod.Post, $"/ext/v1/jobs/{id}/withdrawal", JsonSerializer.SerializeToUtf8Bytes(new { reason = "The stub has finished." }));
    Console.WriteLine(failures == 0 ? "All calls were answered as expected." : $"{failures} calls were answered differently.");
    return failures == 0 ? 0 : 2;
}

async Task<int> ListenAsync()
{
    var mode = args.Length > 2 ? args[2] : string.Empty;
    using var listener = new HttpListener();
    listener.Prefixes.Add($"http://localhost:{int.Parse(args[1], CultureInfo.InvariantCulture)}/");
    listener.Start();
    var seen = new HashSet<string>();
    Console.WriteLine($"Receiving events at http://localhost:{args[1]}/events {mode}. Ctrl+C ends it.");
    while (true)
    {
        var context = await listener.GetContextAsync();
        using var stream = new MemoryStream();
        await context.Request.InputStream.CopyToAsync(stream);
        var headers = context.Request.Headers;
        var expected = RequestSignature.Compute(secret, context.Request.HttpMethod, context.Request.Url!.PathAndQuery, headers[RequestSignature.TimeHeader] ?? string.Empty, stream.ToArray(), headers[RequestSignature.IdempotencyHeader]);
        var signed = RequestSignature.IsSame(expected, headers[RequestSignature.SignatureHeader]);
        var again = !seen.Add(headers[RequestSignature.IdempotencyHeader] ?? string.Empty);
        Console.WriteLine($"{(signed ? "signed" : "WRONG SIGNATURE")}{(again ? ", repeated" : string.Empty)}: {Encoding.UTF8.GetString(stream.ToArray())}");
        if (mode == "slow")
        {
            await Task.Delay(TimeSpan.FromSeconds(15));
        }

        context.Response.StatusCode = !signed ? (int)HttpStatusCode.Unauthorized : mode == "refuse" ? (int)HttpStatusCode.ServiceUnavailable : (int)HttpStatusCode.OK;
        try
        {
            context.Response.Close();
        }
        catch (HttpListenerException)
        {
            Console.WriteLine("The caller did not wait.");
        }
    }
}
