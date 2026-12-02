using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Vms.Integration.Application;
using Vms.Shared;
using Xunit;

namespace Vms.IntegrationTests;

/// <summary>Receives what VMS sends to other systems.</summary>
public sealed class EventReceiver : HttpMessageHandler
{
    private readonly Lock gate = new();
    private readonly List<(Uri Address, Dictionary<string, string> Headers, byte[] Body)> seen = [];

    public HttpStatusCode Answer { get; set; } = HttpStatusCode.OK;

    public List<(Uri Address, Dictionary<string, string> Headers, byte[] Body)> Of(string path)
    {
        lock (gate)
        {
            return [.. seen.Where(s => s.Address.AbsolutePath == path)];
        }
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var body = await request.Content!.ReadAsByteArrayAsync(cancellationToken);
        lock (gate)
        {
            seen.Add((request.RequestUri!, request.Headers.ToDictionary(h => h.Key, h => h.Value.Single()), body));
        }

        return new HttpResponseMessage(Answer);
    }
}

/// <summary>Calls of other systems, events to them, and their set-up.</summary>
public sealed class ExternalTests(ApiFixture app) : IClassFixture<ApiFixture>
{
    [Fact]
    public async Task A_job_comes_in_with_files_and_is_allocated_by_the_rules()
    {
        var c = await CaseAsync();
        var id = NewId();
        var made = await c.CallAsync("POST", "/ext/v1/jobs", Job(c, id));
        Assert.Equal(HttpStatusCode.Created, made.StatusCode);
        Assert.Equal("Received", (await Browser.JsonAsync(made)).GetProperty("state").GetString());
        Assert.Equal(HttpStatusCode.OK, (await c.FileAsync(id, "one.pdf", last: false)).StatusCode);
        Assert.Equal("Received", await StateAsync(c, id));
        Assert.Equal("job-file-type", await Browser.CodeAsync(await c.FileAsync(id, "two.exe")));
        Assert.Equal(HttpStatusCode.OK, (await c.FileAsync(id, "two.pdf")).StatusCode);
        var status = await Browser.JsonAsync(await c.CallAsync("GET", "/ext/v1/jobs/" + id));
        Assert.Equal("Assigned", status.GetProperty("state").GetString());
        Assert.Equal("V-1", status.GetProperty("vendorCode").GetString());
        Assert.DoesNotContain(c.Vendor.Name, status.GetRawText(), StringComparison.Ordinal);
        Assert.Contains("available for download", app.Mail(c.Vendor.Email), StringComparison.Ordinal);
        var detail = await Browser.JsonAsync(await c.Pm.GetAsync("/api/jobs/" + status.GetProperty("key").GetString()));
        Assert.Equal(2, detail.GetProperty("files").GetArrayLength());
        Assert.Equal(id, detail.GetProperty("external").GetString());
    }

    [Fact]
    public async Task A_repeat_gets_the_first_answer_and_works_once()
    {
        var c = await CaseAsync();
        var id = NewId();
        var key = Guid.NewGuid().ToString("D");
        var first = await (await c.CallAsync("POST", "/ext/v1/jobs", Job(c, id), key)).Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        app.Clock.Advance(TimeSpan.FromSeconds(5));
        var again = await c.CallAsync("POST", "/ext/v1/jobs", Job(c, id), key);
        Assert.Equal(HttpStatusCode.Created, again.StatusCode);
        Assert.Equal(first, await again.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Equal("idempotency-other", await Browser.CodeAsync(await c.CallAsync("POST", "/ext/v1/jobs", Job(c, NewId()), key)));
        Assert.Equal("external-id-used", await Browser.CodeAsync(await c.CallAsync("POST", "/ext/v1/jobs", Job(c, id))));
        Assert.Equal("idempotency-key", await Browser.CodeAsync(await c.CallAsync("POST", "/ext/v1/jobs", Job(c, NewId()), "short")));

        // At the same time: one does the work.
        var both = NewId();
        var shared = Guid.NewGuid().ToString("D");
        var answers = await Task.WhenAll(Enumerable.Range(1, 5).Select(i => c.CallAsync("POST", "/ext/v1/jobs", Job(c, both), shared, shift: i)));
        Assert.All(answers, a => Assert.True(a.StatusCode is HttpStatusCode.Created or HttpStatusCode.Conflict, a.StatusCode.ToString()));
        Assert.Single(await SqlFixture.QueryAsync(app.Sql.Data, $"SELECT 1 FROM [work].[Job] WHERE ExternalId='{both}'"));
    }

    [Fact]
    public async Task Wrong_late_and_copied_calls_are_refused()
    {
        var c = await CaseAsync();
        Assert.Equal(HttpStatusCode.Unauthorized, (await c.CallAsync("POST", "/ext/v1/jobs", Job(c, NewId()), secret: "wrong")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await c.CallAsync("POST", "/ext/v1/jobs", Job(c, NewId()), keyId: "vms-unknown")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await c.CallAsync("POST", "/ext/v1/jobs", Job(c, NewId()), shift: -301)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await c.CallAsync("POST", "/ext/v1/jobs", Job(c, NewId()), shift: 301)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await c.CallAsync("POST", "/ext/v1/jobs", Job(c, NewId()), signed: Job(c, "OTHER"))).StatusCode);
        using (var bare = new HttpRequestMessage(HttpMethod.Post, "/ext/v1/jobs"))
        {
            Assert.Equal(HttpStatusCode.Unauthorized, (await c.Http.SendAsync(bare, TestContext.Current.CancellationToken)).StatusCode);
        }

        // Reading has no idempotency key, so only the signature itself makes a copy worthless.
        var id = NewId();
        await c.CallAsync("POST", "/ext/v1/jobs", Job(c, id));
        Assert.Equal(HttpStatusCode.OK, (await c.CallAsync("GET", "/ext/v1/jobs/" + id, shift: 10)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await c.CallAsync("GET", "/ext/v1/jobs/" + id, shift: 10)).StatusCode);

        // A session of a person opens nothing here, and a signature opens nothing of the web app.
        Assert.Equal(HttpStatusCode.Unauthorized, (await c.Pm.GetAsync("/ext/v1/jobs/" + id)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await c.CallAsync("GET", "/api/jobs/options")).StatusCode);
    }

    [Fact]
    public async Task A_system_reaches_only_its_own_jobs_customers_and_calls()
    {
        var c = await CaseAsync();
        var other = await CaseAsync();
        Assert.Equal("title-unknown", await Browser.CodeAsync(await c.CallAsync("POST", "/ext/v1/jobs", Job(other, NewId()))));
        var id = NewId();
        await other.CallAsync("POST", "/ext/v1/jobs", Job(other, id));
        Assert.Equal(HttpStatusCode.NotFound, (await c.CallAsync("GET", "/ext/v1/jobs/" + id)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await c.CallAsync("POST", $"/ext/v1/jobs/{id}/withdrawal", new { reason = "Not mine" })).StatusCode);

        // Only what is allowed, as often as allowed, and nothing after it was stopped.
        await ChangeAsync(c, b => b["operations"] = System.Text.Json.Nodes.JsonNode.Parse("[\"job.read\"]"));
        Assert.Equal("not-allowed", await Browser.CodeAsync(await c.CallAsync("POST", "/ext/v1/jobs", Job(c, NewId()))));
        await ChangeAsync(c, b => b["ratePerMinute"] = 2);
        app.Clock.Advance(TimeSpan.FromMinutes(1));
        Assert.Equal(HttpStatusCode.NotFound, (await c.CallAsync("GET", "/ext/v1/jobs/A-1")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await c.CallAsync("GET", "/ext/v1/jobs/A-2")).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await c.CallAsync("GET", "/ext/v1/jobs/A-3")).StatusCode);
        await ChangeAsync(c, b => b["isActive"] = false);
        app.Clock.Advance(TimeSpan.FromMinutes(1));
        Assert.Equal(HttpStatusCode.Unauthorized, (await c.CallAsync("GET", "/ext/v1/jobs/A-1")).StatusCode);
    }

    [Fact]
    public async Task Every_field_of_a_job_is_checked()
    {
        var c = await CaseAsync();
        foreach (var (field, value, code) in new (string, object?, string)[]
        {
            ("externalId", "a b", "external-id"), ("externalId", null, "external-id"), ("titleCode", "NONE", "title-unknown"), ("service", "XX", "service-unknown"), ("amount", null, "missing"), ("amount", 0, "units"), ("unit", "WORD", "choose"),
            ("dueDate", "2020-01-01", "due-past"), ("priority", "Now", "choose"), ("allocation", "other", "missing"), ("articleId", "a/b", "article"), ("complexity", 4, "complexity"), ("amount", "5", "json"),
        })
        {
            var body = JsonSerializer.SerializeToNode(Job(c, NewId()))!.AsObject();
            body[field] = value is null ? null : JsonSerializer.SerializeToNode(value);
            Assert.Equal(code, await Browser.CodeAsync(await c.CallAsync("POST", "/ext/v1/jobs", body)));
        }

        // By its setting an unknown service goes to a person.
        await ChangeAsync(c, b => b["unknownService"] = "manual");
        var id = NewId();
        var unknown = JsonSerializer.SerializeToNode(Job(c, id))!.AsObject();
        unknown["service"] = "XX";
        Assert.Equal(HttpStatusCode.Created, (await c.CallAsync("POST", "/ext/v1/jobs", unknown)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await c.FileAsync(id, "a.pdf")).StatusCode);
        Assert.Equal("NeedsPerson", await StateAsync(c, id));
    }

    [Fact]
    public async Task An_allocation_of_the_other_system_is_recorded_as_it_is()
    {
        var c = await CaseAsync();
        var id = NewId();
        Assert.Equal(HttpStatusCode.Created, (await c.CallAsync("POST", "/ext/v1/jobs", Job(c, id, "partner"))).StatusCode);
        Assert.Equal("job-state", await Browser.CodeAsync(await c.CallAsync("POST", $"/ext/v1/jobs/{id}/completion", new { })));
        Assert.Equal("vendor-unknown", await Browser.CodeAsync(await c.CallAsync("PUT", $"/ext/v1/jobs/{id}/allocation", new { vendorCode = "V-9" })));
        Assert.Equal(HttpStatusCode.OK, (await c.CallAsync("PUT", $"/ext/v1/jobs/{id}/allocation", new { vendorCode = "V-1" })).StatusCode);
        Assert.Equal("Assigned", await StateAsync(c, id));
        Assert.Contains("done in the system of the customer", app.Mail(c.Vendor.Email), StringComparison.Ordinal);
        var mine = Assert.Single((await Browser.JsonAsync(await c.Vendor.Vendor.GetAsync("/api/assignments"))).EnumerateArray());
        Assert.True(mine.GetProperty("elsewhere").GetBoolean());

        // VMS does not allocate it again, also not by hand.
        var key = mine.GetProperty("key").GetString()!;
        var detail = await Browser.JsonAsync(await c.Pm.GetAsync("/api/jobs/" + key));
        Assert.False(detail.GetProperty("mayAssign").GetBoolean());
        Assert.Equal("job-state", await Browser.CodeAsync(await c.Pm.PostAsync($"/api/jobs/{key}/assign", new { vendorId = c.Vendor.VendorId, reason = "Some reason", version = detail.GetProperty("version").GetString() })));
        Assert.Equal(HttpStatusCode.OK, (await c.CallAsync("POST", $"/ext/v1/jobs/{id}/completion", new { })).StatusCode);
        Assert.Equal("Completed", await StateAsync(c, id));
        Assert.Equal("job-state", await Browser.CodeAsync(await c.CallAsync("POST", $"/ext/v1/jobs/{id}/withdrawal", new { reason = "Too late" })));
        mine = Assert.Single((await Browser.JsonAsync(await c.Vendor.Vendor.GetAsync("/api/assignments"))).EnumerateArray());
        Assert.False(mine.GetProperty("open").GetBoolean());

        // A job that VMS allocates cannot be completed or allocated from outside.
        var own = NewId();
        await c.CallAsync("POST", "/ext/v1/jobs", Job(c, own));
        await c.FileAsync(own, "a.pdf");
        Assert.Equal("job-state", await Browser.CodeAsync(await c.CallAsync("POST", $"/ext/v1/jobs/{own}/completion", new { })));
        Assert.Equal("job-state", await Browser.CodeAsync(await c.CallAsync("PUT", $"/ext/v1/jobs/{own}/allocation", new { vendorCode = "V-1" })));
    }

    [Fact]
    public async Task Events_are_signed_tried_again_and_can_be_sent_by_hand()
    {
        var c = await CaseAsync();
        var id = NewId();
        await c.CallAsync("POST", "/ext/v1/jobs", Job(c, id));
        await c.FileAsync(id, "a.pdf");
        await SendAsync();
        var first = Assert.Single(app.Events.Of(c.EventPath));
        var body = JsonDocument.Parse(first.Body).RootElement;
        Assert.Equal("job.assigned", body.GetProperty("type").GetString());
        Assert.Equal("V-1", body.GetProperty("vendorCode").GetString());
        Assert.Equal(RequestSignature.Compute(c.Secret, "POST", c.EventPath, first.Headers[RequestSignature.TimeHeader], first.Body, first.Headers[RequestSignature.IdempotencyHeader]), first.Headers[RequestSignature.SignatureHeader]);
        Assert.Equal(body.GetProperty("eventId").GetString(), first.Headers[RequestSignature.IdempotencyHeader]);

        // Refused for a long time: ten tries, then a person sends it.
        app.Events.Answer = HttpStatusCode.ServiceUnavailable;
        Assert.Equal(HttpStatusCode.OK, (await c.CallAsync("POST", $"/ext/v1/jobs/{id}/withdrawal", new { reason = "The customer stopped it." })).StatusCode);
        Assert.Contains("The customer stopped it.", app.Mail(c.Vendor.Email), StringComparison.Ordinal);
        for (var i = 0; i < 12; i++)
        {
            await SendAsync();
            app.Clock.Advance(TimeSpan.FromHours(9));
        }

        var tries = app.Events.Of(c.EventPath).Skip(1).ToList();
        Assert.Equal(10, tries.Count);
        Assert.Single(tries.Select(t => t.Headers[RequestSignature.IdempotencyHeader]).Distinct());
        app.Events.Answer = HttpStatusCode.OK;
        var (admin, _, _) = await app.StaffAsync("TechnologyAdmin");
        var failed = (await Browser.JsonAsync(await admin.GetAsync("/api/integration/clients"))).GetProperty("failed").EnumerateArray().Single(f => f.GetProperty("externalId").GetString() == id);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.PostAsync($"/api/integration/events/{failed.GetProperty("id").GetGuid()}/resend")).StatusCode);
        Assert.Equal("not-found", await Browser.CodeAsync(await admin.PostAsync($"/api/integration/events/{failed.GetProperty("id").GetGuid()}/resend")));
        await SendAsync();
        Assert.Equal(12, app.Events.Of(c.EventPath).Count);
    }

    [Fact]
    public async Task A_secret_is_shown_once_encrypted_and_renewed_with_an_overlap()
    {
        var c = await CaseAsync();
        var (admin, _, _) = await app.StaffAsync("TechnologyAdmin");
        Assert.DoesNotContain(c.Secret, await (await admin.GetAsync("/api/integration/clients")).Content.ReadAsStringAsync(TestContext.Current.CancellationToken), StringComparison.Ordinal);
        Assert.All(await SqlFixture.QueryAsync(app.Sql.Data, "SELECT SecretEnc FROM [integration].[Client]"), r => Assert.Equal(-1, ((byte[])r[0]!).AsSpan().IndexOf(Encoding.UTF8.GetBytes(c.Secret))));
        var renewed = (await Browser.JsonAsync(await admin.PostAsync($"/api/integration/clients/{c.Client}/secret"))).GetProperty("secret").GetString()!;
        Assert.Equal(HttpStatusCode.NotFound, (await c.CallAsync("GET", "/ext/v1/jobs/A-1", secret: renewed)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await c.CallAsync("GET", "/ext/v1/jobs/A-1")).StatusCode);
        app.Clock.Advance(TimeSpan.FromDays(8));
        Assert.Equal(HttpStatusCode.Unauthorized, (await c.CallAsync("GET", "/ext/v1/jobs/A-1")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await c.CallAsync("GET", "/ext/v1/jobs/A-1", secret: renewed)).StatusCode);
        var late = app.NewBrowser();
        await late.StartAsync();
    }

    [Fact]
    public async Task The_call_log_has_every_call_without_names_and_texts()
    {
        var c = await CaseAsync();
        var id = NewId();
        var body = JsonSerializer.SerializeToNode(Job(c, id))!.AsObject();
        body["authorName"] = "Asha Author";
        await c.CallAsync("POST", "/ext/v1/jobs", body);
        await c.CallAsync("POST", $"/ext/v1/jobs/{id}/withdrawal", new { reason = "Asha Author asked for it" });
        await c.CallAsync("GET", "/ext/v1/jobs/" + id, secret: "wrong");
        var (admin, _, _) = await app.StaffAsync("TechnologyAdmin");
        var calls = (await Browser.JsonAsync(await admin.PostAsync("/api/integration/calls/search", new { client = c.Client }))).GetProperty("calls").EnumerateArray().ToList();
        Assert.Equal(["job.create", "job.read", "job.withdrawal"], calls.Select(x => x.GetProperty("operation").GetString()).Order());
        Assert.Equal(["ok", "ok", "refused"], calls.Select(x => x.GetProperty("result").GetString()).Order());
        foreach (var call in calls.Where(x => x.GetProperty("hasBody").GetBoolean()))
        {
            var text = (await Browser.JsonAsync(await admin.GetAsync($"/api/integration/calls/{call.GetProperty("id").GetGuid()}/body"))).GetProperty("body").GetString()!;
            Assert.DoesNotContain("Asha", text, StringComparison.Ordinal);
            Assert.Contains("***", text, StringComparison.Ordinal);
        }

        Assert.All(await SqlFixture.QueryAsync(app.Sql.Data, "SELECT MaskedBodyEnc FROM [integration].[CallLog] WHERE MaskedBodyEnc IS NOT NULL"), r => Assert.Equal(-1, ((byte[])r[0]!).AsSpan().IndexOf("customerCode"u8)));
        app.Clock.Advance(TimeSpan.FromDays(91));
        await using (var scope = app.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<JobEvents>().CleanAsync(CancellationToken.None);
        }

        Assert.Empty(await SqlFixture.QueryAsync(app.Sql.Data, $"SELECT 1 FROM [integration].[CallLog] WHERE ClientId='{c.Client}' AND DirectionCode='in'"));
        Assert.Empty(await SqlFixture.QueryAsync(app.Sql.Data, "SELECT 1 FROM [integration].[UsedSignature]"));
    }

    [Fact]
    public async Task The_set_up_is_checked()
    {
        var c = await CaseAsync();
        var (admin, _, _) = await app.StaffAsync("TechnologyAdmin");
        var good = Body("System", c.Customer, "https://partner.example.test/events");
        foreach (var (field, value, code) in new (string, object?, string)[]
        {
            ("name", "", "setup-name"), ("operations", Array.Empty<string>(), "choose"), ("operations", new[] { "job.all" }, "choose"), ("customers", new[] { Guid.NewGuid() }, "choose"), ("unknownService", "x", "choose"), ("ratePerMinute", 0, "client-rate"),
            ("eventUrl", "http://partner.example.test/", "event-url"), ("eventUrl", "http://localhost:5000/", "event-url"), ("eventUrl", "https://127.0.0.1/", "event-url"), ("eventUrl", "https://a:b@partner.example.test/", "event-url"), ("eventUrl", "file:///c:/x", "event-url"),
        })
        {
            var body = JsonSerializer.SerializeToNode(good)!.AsObject();
            body[field] = JsonSerializer.SerializeToNode(value);
            var errors = (await Browser.JsonAsync(await admin.PostAsync("/api/integration/clients", body))).GetProperty("errors");
            Assert.Equal(code, errors.GetProperty(field == "ratePerMinute" ? "rate" : field)[0].GetString());
        }

        var stranger = await app.RosterVendorAsync(c.Bu, c.Unit);
        Assert.Equal("choose", await Browser.CodeAsync(await admin.PostAsync($"/api/integration/clients/{c.Client}/vendors", new { vendorId = stranger.VendorId, code = "V-2" })));
        Assert.Equal("partner-code", await Browser.CodeAsync(await admin.PostAsync($"/api/integration/clients/{c.Client}/vendors", new { vendorId = c.Vendor.VendorId, code = "Asha Sample" })));
        Assert.Equal("partner-used", await Browser.CodeAsync(await admin.PostAsync($"/api/integration/clients/{c.Client}/vendors", new { vendorId = c.Vendor.VendorId, code = "V-2" })));
        Assert.Equal(HttpStatusCode.Forbidden, (await c.Bu.GetAsync("/api/integration/clients")).StatusCode);
    }

    private static string NewId() => "X-" + Guid.NewGuid().ToString("N")[..16];

    private static object Body(string name, Guid customer, string? eventUrl) => new { name, operations = Clients.Operations, customers = new List<Guid> { customer }, unknownService = "refuse", ratePerMinute = 1000, eventUrl, isActive = true };

    private static async Task<string?> StateAsync(Case c, string id) => (await Browser.JsonAsync(await c.CallAsync("GET", "/ext/v1/jobs/" + id))).GetProperty("state").GetString();

    private object Job(Case c, string id, string allocation = "vms") => new
    {
        externalId = id, customerCode = c.CustomerCode, titleCode = "T-1", articleId = id, service = "GR", amount = 5, unit = "IMAGE", dueDate = DateOnly.FromDateTime(app.Clock.GetUtcNow().UtcDateTime).AddDays(14).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), allocation,
    };

    private async Task SendAsync()
    {
        await using var scope = app.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<JobEvents>().SendDueAsync(CancellationToken.None);
    }

    private async Task ChangeAsync(Case c, Action<System.Text.Json.Nodes.JsonObject> change)
    {
        var (admin, _, _) = await app.StaffAsync("TechnologyAdmin");
        var now = (await Browser.JsonAsync(await admin.GetAsync("/api/integration/clients"))).GetProperty("clients").EnumerateArray().Single(x => x.GetProperty("id").GetGuid() == c.Client);
        var body = System.Text.Json.Nodes.JsonNode.Parse(now.GetRawText())!.AsObject();
        change(body);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.PutAsync($"/api/integration/clients/{c.Client}", body)).StatusCode);
    }

    /// <summary>A connected system with one customer, one title with a rule, and one vendor known as V-1.</summary>
    private async Task<Case> CaseAsync()
    {
        var unit = await app.UnitAsync();
        var (bu, _, _) = await app.StaffAsync("BuHead", unit);
        var (pm, pmId, _) = await app.StaffAsync("ProjectManager", unit);
        var (admin, _, _) = await app.StaffAsync("TechnologyAdmin");
        var code = "C-" + Guid.NewGuid().ToString("N")[..12].ToUpperInvariant();
        var customer = (await Browser.JsonAsync(await bu.PostAsync("/api/customers", new { code, name = "Sample Press", unitId = unit }))).GetProperty("id").GetGuid();
        var title = (await Browser.JsonAsync(await bu.PostAsync($"/api/customers/{customer}/titles", new { activity = "JOURNAL", code = "T-1", name = "Sample Journal", complexity = 2, pm = pmId, isActive = true, cycle = "MONTH", alertDays = 1 }))).GetProperty("id").GetGuid();
        var vendor = await app.RosterVendorAsync(bu, unit);
        (await bu.PostAsync($"/api/customers/{customer}/vendors", new { vendorId = vendor.VendorId, service = "GR" })).EnsureSuccessStatusCode();
        (await bu.PutAsync($"/api/titles/{title}/rules/GR", new { mode = "auto", pool = "open", method = "performance", qc = "none", vendors = new List<Guid>(), version = 0 })).EnsureSuccessStatusCode();
        var path = "/events-" + Guid.NewGuid().ToString("N");
        var made = await Browser.JsonAsync(await admin.PostAsync("/api/integration/clients", Body("System " + code, customer, "https://partner.example.test" + path)));
        var id = made.GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.NoContent, (await admin.PostAsync($"/api/integration/clients/{id}/vendors", new { vendorId = vendor.VendorId, code = "V-1" })).StatusCode);
        return new Case(app, unit, bu, pm, customer, code, vendor, id, made.GetProperty("keyId").GetString()!, made.GetProperty("secret").GetString()!, path, app.NewBrowser().Client);
    }

    private sealed record Case(ApiFixture App, Guid Unit, Browser Bu, Browser Pm, Guid Customer, string CustomerCode, (Guid VendorId, string Key, string Name, Browser Vendor, string Email) Vendor, Guid Client, string KeyId, string Secret, string EventPath, HttpClient Http)
    {
        private int calls;

        public Task<HttpResponseMessage> FileAsync(string id, string name, bool last = true) =>
            SendAsync("POST", $"/ext/v1/jobs/{id}/files?last={(last ? "true" : "false")}", Encoding.ASCII.GetBytes("%PDF-1.7 " + name), Guid.NewGuid().ToString("D"), Secret, KeyId, 0, null, name);

        public Task<HttpResponseMessage> CallAsync(string method, string path, object? body = null, string? key = null, string? secret = null, string? keyId = null, int shift = 0, object? signed = null) =>
            SendAsync(method, path, body is null ? [] : JsonSerializer.SerializeToUtf8Bytes(body), key ?? (method == "GET" ? null : Guid.NewGuid().ToString("D")), secret ?? Secret, keyId ?? KeyId, shift, signed is null ? null : JsonSerializer.SerializeToUtf8Bytes(signed), null);

        /// <summary>Reading twice in the same second would be a copy, so a call without a given shift gets a time of its own.</summary>
        private async Task<HttpResponseMessage> SendAsync(string method, string path, byte[] body, string? key, string secret, string keyId, int shift, byte[]? signed, string? fileName)
        {
            var own = shift != 0 ? shift : -20 - (Interlocked.Increment(ref calls) % 200);
            var time = App.Clock.GetUtcNow().AddSeconds(own).ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture);
            using var message = new HttpRequestMessage(new HttpMethod(method), path);
            if (method != "GET")
            {
                message.Content = new ByteArrayContent(body);
            }

            message.Headers.Add(RequestSignature.KeyHeader, keyId);
            message.Headers.Add(RequestSignature.TimeHeader, time);
            message.Headers.Add(RequestSignature.SignatureHeader, RequestSignature.Compute(secret, method, path, time, signed ?? body, key));
            if (key is not null)
            {
                message.Headers.Add(RequestSignature.IdempotencyHeader, key);
            }

            if (fileName is not null)
            {
                message.Headers.Add("X-File-Name", fileName);
            }

            return await Http.SendAsync(message, TestContext.Current.CancellationToken);
        }
    }
}
