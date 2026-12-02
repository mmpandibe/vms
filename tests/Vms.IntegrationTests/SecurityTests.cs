using System.Net;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Vms.IntegrationTests;

/// <summary>Checks in the order of the OWASP Top 10 that other test classes do not already cover.</summary>
public sealed class SecurityTests(ApiFixture app) : IClassFixture<ApiFixture>
{
    private static readonly string[] Probes =
    [
        "' OR 1=1 --", "\"; DROP TABLE [identity].[User]; --", "<script>alert(1)</script>", "../../../../windows/win.ini", "%00%27", "{{7*7}}", "${jndi:ldap://x}", new string('A', 5000),
    ];

    /// <summary>A01 Broken access control: nothing but the listed addresses works without signing in.</summary>
    [Fact]
    public async Task Nothing_works_without_signing_in()
    {
        var b = app.NewBrowser();
        var endpoints = app.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            .Where(e => e.Metadata.GetMetadata<IAllowAnonymous>() is null && e.RoutePattern.RawText!.Contains("api/", StringComparison.Ordinal) && !e.RoutePattern.RawText.Contains("ext/", StringComparison.Ordinal)).ToList();
        Assert.True(endpoints.Count > 150);
        foreach (var e in endpoints)
        {
            var path = Path(e);
            var answer = e.Metadata.GetMetadata<HttpMethodMetadata>()!.HttpMethods[0] switch
            {
                "GET" => await b.Client.GetAsync(path, TestContext.Current.CancellationToken),
                "DELETE" => await b.Client.DeleteAsync(path, TestContext.Current.CancellationToken),
                "PUT" => await b.Client.PutAsync(path, Json("{}"), TestContext.Current.CancellationToken),
                _ => await b.Client.PostAsync(path, Json("{}"), TestContext.Current.CancellationToken),
            };
            Assert.True(answer.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.BadRequest or HttpStatusCode.Forbidden, $"{path}: {answer.StatusCode}");
            Assert.False(answer.IsSuccessStatusCode, path);
        }
    }

    /// <summary>A03 Injection: search fields take any text as text.</summary>
    [Fact]
    public async Task Searches_treat_odd_input_as_plain_text()
    {
        var unit = await app.UnitAsync();
        var (hr, _, _) = await app.StaffAsync("HrTeam");
        var (bu, _, _) = await app.StaffAsync("BuHead", unit);
        var (admin, _, _) = await app.StaffAsync("TechnologyAdmin");
        foreach (var probe in Probes)
        {
            foreach (var (b, path) in new List<(Browser, string)> { (hr, "/api/applications/search"), (bu, "/api/roster/search"), (bu, "/api/jobs/search"), (bu, "/api/performance/search"), (bu, "/api/invoices/search"), (admin, "/api/admin/users/search"), (admin, "/api/audit/search") })
            {
                var answer = await b.PostAsync(path, new { text = probe, action = probe });
                Assert.True(answer.StatusCode is HttpStatusCode.OK or HttpStatusCode.BadRequest, $"{path} {probe[..Math.Min(20, probe.Length)]}: {answer.StatusCode}");
                var body = await answer.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
                Assert.DoesNotContain("SqlException", body, StringComparison.Ordinal);
                Assert.DoesNotContain("<script>", body, StringComparison.Ordinal);
            }
        }

        Assert.NotEmpty(await SqlFixture.QueryAsync(app.Sql.Data, "SELECT TOP 1 1 FROM [identity].[User]"));
    }

    /// <summary>A03 and A05: text that looks like code comes back as JSON data and is never served as a page.</summary>
    [Fact]
    public async Task Stored_text_comes_back_as_data()
    {
        var (email, password) = await app.NewAccountAsync(country: "GB");
        var b = await app.SignedInAsync(email, password);
        const string text = "<img src=x onerror=alert(1)> \"quoted\" & more";
        var key = (await Browser.JsonAsync(await b.PostAsync("/api/my-help", new { category = "TECH", text }))).GetProperty("key").GetString();
        var answer = await b.GetAsync("/api/my-help/" + key);
        Assert.Equal("application/json", answer.Content.Headers.ContentType?.MediaType);
        Assert.Equal(text, (await Browser.JsonAsync(answer)).GetProperty("messages")[0].GetProperty("text").GetString());
        Assert.Contains("default-src 'none'", answer.Headers.GetValues("Content-Security-Policy").Single(), StringComparison.Ordinal);
        Assert.Equal("nosniff", answer.Headers.GetValues("X-Content-Type-Options").Single());
    }

    /// <summary>A05 Security misconfiguration: broken requests get a short problem, without inner details.</summary>
    [Fact]
    public async Task Broken_requests_reveal_nothing_inside()
    {
        var (email, password) = await app.NewAccountAsync(country: "GB");
        var b = await app.SignedInAsync(email, password);
        foreach (var body in new[] { "{", "{\"type\": 5}", "[1,2,3]", "{\"type\": {\"a\": [}" })
        {
            var answer = await b.Client.SendAsync(Signed(b, HttpMethod.Post, "/api/my-help", body), TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.BadRequest, answer.StatusCode);
            var text = await answer.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            Assert.DoesNotContain("Exception", text, StringComparison.Ordinal);
            Assert.DoesNotContain(" at ", text, StringComparison.Ordinal);
            Assert.DoesNotContain("Vms.", text, StringComparison.Ordinal);
        }

        foreach (var method in new[] { "TRACE", "TRACK", "PATCH" })
        {
            var answer = await b.Client.SendAsync(new HttpRequestMessage(new HttpMethod(method), "/api/my-help"), TestContext.Current.CancellationToken);
            Assert.False(answer.IsSuccessStatusCode, method);
        }
    }

    /// <summary>A05: another host name is refused, so links in emails cannot be pointed elsewhere.</summary>
    [Fact]
    public async Task Other_host_names_are_refused()
    {
        var b = app.NewBrowser();
        var request = new HttpRequestMessage(HttpMethod.Get, "/api/privacy/policies");
        request.Headers.Host = "evil.example";
        Assert.Equal(HttpStatusCode.BadRequest, (await b.Client.SendAsync(request, TestContext.Current.CancellationToken)).StatusCode);
    }

    /// <summary>A04 Insecure design: a person changes only their own records, even with another person's key.</summary>
    [Fact]
    public async Task Keys_of_other_people_lead_nowhere()
    {
        var (firstEmail, firstPassword) = await app.NewAccountAsync(country: "GB");
        var first = await app.SignedInAsync(firstEmail, firstPassword);
        var (secondEmail, secondPassword) = await app.NewAccountAsync(country: "GB");
        var second = await app.SignedInAsync(secondEmail, secondPassword);
        var help = (await Browser.JsonAsync(await first.PostAsync("/api/my-help", new { category = "HR", text = "My own question" }))).GetProperty("key").GetString();
        var privacy = (await Browser.JsonAsync(await first.PostAsync("/api/privacy/my-requests", new { type = "correction", details = "My city" }))).GetProperty("key").GetString();
        Assert.Equal(HttpStatusCode.NotFound, (await second.GetAsync("/api/my-help/" + help)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await second.PostAsync("/api/my-help/" + help, new { text = "Not mine", close = true, version = "AAAA" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await second.PostAsync($"/api/privacy/my-requests/{privacy}/withdraw")).StatusCode);
        var mine = await (await second.GetAsync("/api/privacy/my-requests")).Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.DoesNotContain(privacy!, mine, StringComparison.Ordinal);
    }

    private static StringContent Json(string body) => new(body, Encoding.UTF8, "application/json");

    private static HttpRequestMessage Signed(Browser b, HttpMethod method, string path, string body)
    {
        var request = new HttpRequestMessage(method, path) { Content = Json(body) };
        if (b.Token is { } token)
        {
            request.Headers.Add("X-XSRF-TOKEN", token);
        }

        return request;
    }

    private static string Path(RouteEndpoint e) => "/" + e.RoutePattern.RawText!.Trim('/')
        .Replace("{id:guid}", Guid.NewGuid().ToString(), StringComparison.Ordinal).Replace("{scopeId:guid}", Guid.NewGuid().ToString(), StringComparison.Ordinal)
        .Replace("{key}", "APP-0", StringComparison.Ordinal).Replace("{kind}", "photo", StringComparison.Ordinal).Replace("{code}", "GR", StringComparison.Ordinal).Replace("{purpose}", "AI-02", StringComparison.Ordinal);
}
