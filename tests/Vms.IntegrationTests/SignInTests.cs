using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Vms.Identity.Application;
using Vms.Identity.Domain;
using Xunit;

namespace Vms.IntegrationTests;

public sealed partial class SignInTests(ApiFixture app) : IClassFixture<ApiFixture>
{
    [Fact]
    public async Task Sign_up_sign_in_and_sign_out_work()
    {
        var b = app.NewBrowser();
        var (email, password) = await app.NewAccountAsync(b);
        Assert.Equal("out", (await b.StartAsync()).GetProperty("stage").GetString());
        var answer = await b.PostAsync("sign-in", new { email = " " + email.ToUpperInvariant(), password });
        Assert.Equal("full", (await Browser.JsonAsync(answer)).GetProperty("stage").GetString());
        var session = await b.StartAsync();
        Assert.Equal(email, session.GetProperty("email").GetString());
        Assert.Equal("Vendor", session.GetProperty("type").GetString());
        Assert.Equal(HttpStatusCode.NoContent, (await b.PostAsync("sign-out")).StatusCode);
        Assert.Equal("out", (await b.StartAsync()).GetProperty("stage").GetString());
        var consents = await SqlFixture.QueryAsync(app.Sql.Data, "SELECT COUNT(*) FROM [privacy].[Consent] c JOIN [identity].[User] u ON u.SubjectId=c.SubjectId WHERE c.IsGiven=1 GROUP BY u.Id");
        Assert.All(consents, c => Assert.Equal(2, c[0]));
    }

    [Fact]
    public async Task Requests_that_are_broken_off_do_not_disturb_the_next_ones()
    {
        var (email, password) = await app.NewAccountAsync();
        var b = await app.SignedInAsync(email, password);
        for (var i = 0; i < 40; i++)
        {
            using var stop = new CancellationTokenSource(TimeSpan.FromMilliseconds(i % 12));
            try
            {
                await b.Client.GetAsync(new Uri("/api/identity/mfa", UriKind.Relative), stop.Token);
            }
            catch (OperationCanceledException)
            {
                // The browser went away.
            }

            Assert.Equal(HttpStatusCode.OK, (await b.GetAsync("sessions")).StatusCode);
        }
    }

    [Fact]
    public async Task The_session_cookie_is_protected()
    {
        var (email, password) = await app.NewAccountAsync();
        var b = app.NewBrowser();
        await b.StartAsync();
        var answer = await b.PostAsync("sign-in", new { email, password });
        var cookie = answer.Headers.GetValues("Set-Cookie").Single(c => c.StartsWith("__Host-vms=", StringComparison.Ordinal));
        foreach (var part in new[] { "httponly", "secure", "samesite=strict", "path=/" })
        {
            Assert.Contains(part, cookie, StringComparison.OrdinalIgnoreCase);
        }

        Assert.DoesNotContain("domain=", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(Convert.ToHexString(System.Text.Encoding.UTF8.GetBytes(cookie.Split('=')[1].Split(';')[0])), string.Concat((await SqlFixture.QueryAsync(app.Sql.Data, "SELECT TokenHash FROM [identity].[Session]")).Select(r => Convert.ToHexString((byte[])r[0]!))), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Signing_up_with_a_known_email_looks_the_same_and_tells_the_owner()
    {
        var (email, _) = await app.NewAccountAsync();
        var b = app.NewBrowser();
        await b.StartAsync();
        var body = new { kind = "individual", email, password = "another long phrase here", country = "IN", accepted = true };
        var known = await b.PostAsync("sign-up", body);
        var fresh = await b.PostAsync("sign-up", body with { email = $"new-{Guid.NewGuid():N}@example.test" });
        Assert.Equal(fresh.StatusCode, known.StatusCode);
        Assert.Equal(["id"], (await Browser.JsonAsync(known)).EnumerateObject().Select(p => p.Name));
        Assert.Equal(["id"], (await Browser.JsonAsync(fresh)).EnumerateObject().Select(p => p.Name));
        Assert.Contains("already have", app.Mail(email), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Wrong_email_and_wrong_password_get_the_same_answer()
    {
        var (email, _) = await app.NewAccountAsync();
        var b = app.NewBrowser();
        await b.StartAsync();
        var wrongPassword = await b.PostAsync("sign-in", new { email, password = "not the right one" });
        var wrongEmail = await b.PostAsync("sign-in", new { email = "nobody@example.test", password = "not the right one" });
        Assert.Equal(HttpStatusCode.Unauthorized, wrongPassword.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, wrongEmail.StatusCode);
        Assert.Equal(Plain(await wrongPassword.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)), Plain(await wrongEmail.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)));
        static string Plain(string s) => TraceId().Replace(s, string.Empty);
    }

    [Fact]
    public async Task Bad_sign_up_details_name_their_fields()
    {
        var b = app.NewBrowser();
        await b.StartAsync();
        var answer = await b.PostAsync("sign-up", new { kind = "company", email = "x", password = "short", country = "India", accepted = false });
        Assert.Equal(HttpStatusCode.BadRequest, answer.StatusCode);
        Assert.Equal(["accepted", "companyName", "country", "email", "password"], (await Browser.JsonAsync(answer)).GetProperty("errors").EnumerateObject().Select(p => p.Name).Order());
    }

    [Fact]
    public async Task A_code_allows_five_tries_then_even_the_right_one_fails()
    {
        var (id, email, b) = await PendingAsync();
        var right = app.Code(email);
        var wrong = right == "00000000" ? "11111111" : "00000000";
        for (var i = 0; i < 5; i++)
        {
            Assert.Equal(HttpStatusCode.BadRequest, (await b.PostAsync("sign-up/verify", new { id, code = wrong })).StatusCode);
        }

        Assert.Equal(HttpStatusCode.BadRequest, (await b.PostAsync("sign-up/verify", new { id, code = right })).StatusCode);
    }

    [Fact]
    public async Task Parallel_guesses_cannot_pass_the_limit()
    {
        var (id, _, b) = await PendingAsync();
        await Task.WhenAll(Enumerable.Range(0, 30).Select(i => b.PostAsync("sign-up/verify", new { id, code = $"{i:D8}" })));
        var attempts = await SqlFixture.QueryAsync(app.Sql.Data, $"SELECT Attempts FROM [identity].[PendingSignUp] WHERE Id='{id}'");
        Assert.Equal(5, Assert.Single(attempts)[0]);
    }

    [Fact]
    public async Task A_code_works_only_for_its_own_sign_up_and_only_in_time()
    {
        var first = await PendingAsync();
        var second = await PendingAsync();
        Assert.Equal(HttpStatusCode.BadRequest, (await second.Browser.PostAsync("sign-up/verify", new { id = second.Id, code = app.Code(first.Email) })).StatusCode);
        var code = app.Code(first.Email);
        app.Clock.Advance(TimeSpan.FromMinutes(16));
        Assert.Equal(HttpStatusCode.BadRequest, (await first.Browser.PostAsync("sign-up/verify", new { id = first.Id, code })).StatusCode);
    }

    [Fact]
    public async Task Five_wrong_passwords_lock_the_account_for_a_growing_time()
    {
        var (email, password) = await app.NewAccountAsync();
        var b = app.NewBrowser();
        await b.StartAsync();
        for (var i = 0; i < 5; i++)
        {
            await b.PostAsync("sign-in", new { email, password = "wrong wrong wrong" });
        }

        Assert.Equal(HttpStatusCode.Unauthorized, (await b.PostAsync("sign-in", new { email, password })).StatusCode);
        app.Clock.Advance(TimeSpan.FromSeconds(61));
        await b.PostAsync("sign-in", new { email, password = "wrong wrong wrong" });
        app.Clock.Advance(TimeSpan.FromSeconds(61));
        Assert.Equal(HttpStatusCode.Unauthorized, (await b.PostAsync("sign-in", new { email, password })).StatusCode);
        app.Clock.Advance(TimeSpan.FromSeconds(61));
        Assert.Equal(HttpStatusCode.OK, (await b.PostAsync("sign-in", new { email, password })).StatusCode);
    }

    [Fact]
    public async Task Parallel_wrong_passwords_are_all_counted()
    {
        var (email, _) = await app.NewAccountAsync();
        var b = app.NewBrowser();
        await b.StartAsync();
        await Task.WhenAll(Enumerable.Range(0, 12).Select(_ => b.PostAsync("sign-in", new { email, password = "wrong wrong wrong" })));
        var row = Assert.Single(await SqlFixture.QueryAsync(app.Sql.Data, $"SELECT FailedCount FROM [identity].[User] WHERE Id='{await app.UserIdAsync(email)}'"));
        Assert.Equal(5, row[0]);
    }

    [Fact]
    public async Task Changes_without_the_anti_forgery_token_are_refused()
    {
        var b = app.NewBrowser();
        var answer = await b.PostAsync("sign-in", new { email = "a@example.test", password = "x" });
        Assert.Equal(HttpStatusCode.BadRequest, answer.StatusCode);
        Assert.Equal("reload", await Browser.CodeAsync(answer));
    }

    [Fact]
    public async Task A_session_ends_after_30_idle_minutes_and_after_12_hours()
    {
        var (email, password) = await app.NewAccountAsync();
        var b = await app.SignedInAsync(email, password);
        app.Clock.Advance(TimeSpan.FromMinutes(29));
        Assert.Equal(HttpStatusCode.OK, (await b.GetAsync("sessions")).StatusCode);
        app.Clock.Advance(TimeSpan.FromMinutes(31));
        Assert.Equal(HttpStatusCode.Unauthorized, (await b.GetAsync("sessions")).StatusCode);

        b = await app.SignedInAsync(email, password);
        for (var i = 0; i < 35; i++)
        {
            app.Clock.Advance(TimeSpan.FromMinutes(20));
            Assert.Equal(HttpStatusCode.OK, (await b.GetAsync("sessions")).StatusCode);
        }

        app.Clock.Advance(TimeSpan.FromMinutes(21));
        Assert.Equal(HttpStatusCode.Unauthorized, (await b.GetAsync("sessions")).StatusCode);
    }

    [Fact]
    public async Task A_stolen_token_stops_working_at_sign_out_and_at_suspension()
    {
        var (email, password) = await app.NewAccountAsync();
        var b = app.NewBrowser();
        await b.StartAsync();
        var answer = await b.PostAsync("sign-in", new { email, password });
        var stolen = answer.Headers.GetValues("Set-Cookie").Single(c => c.StartsWith("__Host-vms=", StringComparison.Ordinal)).Split(';')[0];
        await b.StartAsync();
        Assert.Equal(HttpStatusCode.OK, await WithCookieAsync(stolen));
        await b.PostAsync("sign-out");
        Assert.Equal(HttpStatusCode.Unauthorized, await WithCookieAsync(stolen));

        var other = await app.SignedInAsync(email, password);
        await SqlFixture.ExecuteAsync(app.Sql.Data, $"UPDATE [identity].[User] SET State='Suspended' WHERE Id='{await app.UserIdAsync(email)}'");
        Assert.Equal(HttpStatusCode.Unauthorized, (await other.GetAsync("sessions")).StatusCode);
    }

    [Fact]
    public async Task An_authenticator_app_becomes_a_needed_second_step_and_codes_work_once()
    {
        var (email, password) = await app.NewAccountAsync();
        var b = await app.SignedInAsync(email, password);
        var (secret, recovery) = await AddAppAsync(b);
        Assert.Equal(10, recovery.Distinct().Count());

        var c = app.NewBrowser();
        await c.StartAsync();
        var half = await c.PostAsync("sign-in", new { email, password });
        Assert.Equal("mfa", (await Browser.JsonAsync(half)).GetProperty("stage").GetString());
        var session = await c.StartAsync();
        Assert.Equal(JsonValueKind.Null, session.GetProperty("email").ValueKind);
        foreach (var path in new[] { "sessions", "mfa" })
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await c.GetAsync(path)).StatusCode);
        }

        Assert.Equal(HttpStatusCode.Forbidden, (await c.PostAsync("mfa/app/start")).StatusCode);
        app.Clock.Advance(TimeSpan.FromSeconds(60));
        var code = Totp.Code(secret, Totp.Step(app.Clock.GetUtcNow()));
        var halfToken = half.Headers.GetValues("Set-Cookie").Single(x => x.StartsWith("__Host-vms=", StringComparison.Ordinal)).Split(';')[0];
        var done = await c.PostAsync("second-step", new { kind = "totp", code });
        Assert.Equal(HttpStatusCode.OK, done.StatusCode);
        Assert.NotEqual(halfToken, done.Headers.GetValues("Set-Cookie").Single(x => x.StartsWith("__Host-vms=", StringComparison.Ordinal)).Split(';')[0]);
        Assert.Equal(HttpStatusCode.Unauthorized, await WithCookieAsync(halfToken));

        var again = app.NewBrowser();
        await again.StartAsync();
        await again.PostAsync("sign-in", new { email, password });
        await again.StartAsync();
        Assert.Equal(HttpStatusCode.Unauthorized, (await again.PostAsync("second-step", new { kind = "totp", code })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await again.PostAsync("second-step", new { kind = "recovery", code = recovery[0].ToLowerInvariant() })).StatusCode);

        var third = app.NewBrowser();
        await third.StartAsync();
        await third.PostAsync("sign-in", new { email, password });
        await third.StartAsync();
        Assert.Equal(HttpStatusCode.Unauthorized, (await third.PostAsync("second-step", new { kind = "recovery", code = recovery[0] })).StatusCode);
    }

    [Fact]
    public async Task A_person_who_must_use_MFA_can_do_nothing_else_first()
    {
        var (email, password) = await app.NewAccountAsync();
        await SqlFixture.ExecuteAsync(app.Sql.Data, $"UPDATE [identity].[User] SET IsMfaRequired=1 WHERE Id='{await app.UserIdAsync(email)}'");
        var b = app.NewBrowser();
        await b.StartAsync();
        Assert.Equal("setup", (await Browser.JsonAsync(await b.PostAsync("sign-in", new { email, password }))).GetProperty("stage").GetString());
        await b.StartAsync();
        Assert.Equal(HttpStatusCode.Forbidden, (await b.GetAsync("sessions")).StatusCode);
        await AddAppAsync(b);
        await b.StartAsync();
        Assert.Equal(HttpStatusCode.OK, (await b.GetAsync("sessions")).StatusCode);
        var method = (await Browser.JsonAsync(await b.GetAsync("mfa"))).GetProperty("methods")[0].GetProperty("id").GetGuid();
        Assert.Equal("last-method", await Browser.CodeAsync(await b.DeleteAsync("mfa/" + method)));
    }

    [Fact]
    public async Task Sensitive_changes_need_a_recent_sign_in()
    {
        var (email, password) = await app.NewAccountAsync();
        var b = await app.SignedInAsync(email, password);
        app.Clock.Advance(TimeSpan.FromMinutes(11));
        Assert.Equal("prove-again", await Browser.CodeAsync(await b.PostAsync("mfa/app/start")));
        Assert.Equal(HttpStatusCode.BadRequest, (await b.PostAsync("prove", new { kind = "password", value = "wrong wrong wrong" })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await b.PostAsync("prove", new { kind = "password", value = password })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await b.PostAsync("mfa/app/start")).StatusCode);
        await AddAppAsync(b);
        app.Clock.Advance(TimeSpan.FromMinutes(11));
        Assert.Equal(HttpStatusCode.BadRequest, (await b.PostAsync("prove", new { kind = "password", value = password })).StatusCode);
    }

    [Fact]
    public async Task A_reset_link_works_once_ends_sessions_and_keeps_the_second_step()
    {
        var (email, password) = await app.NewAccountAsync();
        var signedIn = await app.SignedInAsync(email, password);
        await AddAppAsync(signedIn);
        var b = app.NewBrowser();
        await b.StartAsync();
        await b.PostAsync("reset", new { email });
        var link = Link().Match(app.Mail(email)!);
        var id = link.Groups["id"].Value;
        var key = link.Groups["key"].Value;
        Assert.Equal("link", await Browser.CodeAsync(await b.PostAsync("reset/finish", new { id, key = key + "x", password = "new long phrase here" })));
        Assert.Equal("too-short", await Browser.CodeAsync(await b.PostAsync("reset/finish", new { id, key, password = "short" })));
        Assert.Equal(HttpStatusCode.NoContent, (await b.PostAsync("reset/finish", new { id, key, password = "new long phrase here" })).StatusCode);
        Assert.Equal("link", await Browser.CodeAsync(await b.PostAsync("reset/finish", new { id, key, password = "third long phrase here" })));
        Assert.Equal(HttpStatusCode.Unauthorized, (await signedIn.GetAsync("sessions")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await b.PostAsync("sign-in", new { email, password })).StatusCode);
        Assert.Equal("mfa", (await Browser.JsonAsync(await b.PostAsync("sign-in", new { email, password = "new long phrase here" }))).GetProperty("stage").GetString());
    }

    [Fact]
    public async Task A_reset_for_an_unknown_email_sends_nothing_and_an_old_link_expires()
    {
        var b = app.NewBrowser();
        await b.StartAsync();
        Assert.Equal(HttpStatusCode.NoContent, (await b.PostAsync("reset", new { email = "nobody-here@example.test" })).StatusCode);
        Assert.Equal(0, app.MailCount("nobody-here@example.test"));
        var (email, _) = await app.NewAccountAsync();
        await b.PostAsync("reset", new { email });
        var link = Link().Match(app.Mail(email)!);
        app.Clock.Advance(TimeSpan.FromMinutes(31));
        Assert.Equal("link", await Browser.CodeAsync(await b.PostAsync("reset/finish", new { id = link.Groups["id"].Value, key = link.Groups["key"].Value, password = "new long phrase here" })));
    }

    [Fact]
    public async Task A_person_can_see_and_end_only_their_own_sessions()
    {
        var (email, password) = await app.NewAccountAsync();
        var one = await app.SignedInAsync(email, password);
        var two = await app.SignedInAsync(email, password);
        var (otherEmail, otherPassword) = await app.NewAccountAsync();
        var stranger = await app.SignedInAsync(otherEmail, otherPassword);
        var list = await Browser.JsonAsync(await one.GetAsync("sessions"));
        Assert.Equal(2, list.GetArrayLength());
        var id = list.EnumerateArray().Single(s => !s.GetProperty("isCurrent").GetBoolean()).GetProperty("id").GetGuid();
        await stranger.DeleteAsync("sessions/" + id);
        Assert.Equal(HttpStatusCode.OK, (await two.GetAsync("sessions")).StatusCode);
        await one.DeleteAsync("sessions/" + id);
        Assert.Equal(HttpStatusCode.Unauthorized, (await two.GetAsync("sessions")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await one.GetAsync("sessions")).StatusCode);
    }

    [Fact]
    public async Task Too_many_requests_are_refused()
    {
        await using var strict = app.Create(5);
        var b = new Browser(strict.CreateClient(new() { BaseAddress = new Uri("https://localhost") }));
        await b.StartAsync();
        var codes = new List<HttpStatusCode>();
        for (var i = 0; i < 7; i++)
        {
            codes.Add((await b.PostAsync("reset", new { email = "x@example.test" })).StatusCode);
        }

        Assert.Equal(5, codes.Count(c => c == HttpStatusCode.NoContent));
        Assert.Equal(2, codes.Count(c => c == HttpStatusCode.TooManyRequests));
    }

    [Fact]
    public async Task Unconfirmed_sign_ups_are_removed_with_their_keys()
    {
        var (id, _, _) = await PendingAsync();
        var subject = (Guid)Assert.Single(await SqlFixture.QueryAsync(app.Sql.Data, $"SELECT SubjectId FROM [identity].[PendingSignUp] WHERE Id='{id}'"))[0]!;
        app.Clock.Advance(TimeSpan.FromHours(25));
        await using var scope = app.Services.CreateAsyncScope();
        Assert.True(await scope.ServiceProvider.GetRequiredService<Accounts>().RemoveExpiredAsync(TestContext.Current.CancellationToken) >= 1);
        Assert.Empty(await SqlFixture.QueryAsync(app.Sql.Data, $"SELECT Id FROM [identity].[PendingSignUp] WHERE Id='{id}'"));
        Assert.Empty(await SqlFixture.QueryAsync(app.Sql.Keys, $"SELECT Id FROM [keys].[SubjectKey] WHERE SubjectId='{subject}'"));
    }

    [Fact]
    public async Task No_password_code_or_email_is_readable_in_the_database()
    {
        var (email, password) = await app.NewAccountAsync();
        var b = await app.SignedInAsync(email, password);
        await AddAppAsync(b);
        foreach (var table in await SqlFixture.QueryAsync(app.Sql.Data, "SELECT QUOTENAME(s.name)+'.'+QUOTENAME(t.name) FROM sys.tables t JOIN sys.schemas s ON s.schema_id=t.schema_id"))
        {
            foreach (var cell in (await SqlFixture.QueryAsync(app.Sql.Data, "SELECT * FROM " + table[0])).SelectMany(r => r))
            {
                var text = cell switch { byte[] x => System.Text.Encoding.Latin1.GetString(x), string s => s, _ => string.Empty };
                Assert.DoesNotContain(email, text, StringComparison.OrdinalIgnoreCase);
                Assert.DoesNotContain(password, text, StringComparison.OrdinalIgnoreCase);
                Assert.DoesNotContain("otpauth", text, StringComparison.OrdinalIgnoreCase);
            }
        }
    }

    [Fact]
    public void Only_listed_addresses_work_without_signing_in()
    {
        string[] open =
        [
            "/api/identity/session", "/api/identity/sign-up", "/api/identity/sign-up/verify", "/api/identity/sign-in", "/api/identity/reset", "/api/identity/reset/finish",
            "/api/identity/passkey/sign-in/options", "/api/identity/passkey/sign-in", "/api/privacy/policies", "/api/privacy/track/{id:guid}", "/api/invitations/answer/open", "/api/invitations/answer/accept", "/api/invitations/answer/decline", "/health",
            "/ext/v1/jobs", "/ext/v1/jobs/{externalId}", "/ext/v1/jobs/{externalId}/files", "/ext/v1/jobs/{externalId}/allocation", "/ext/v1/jobs/{externalId}/completion", "/ext/v1/jobs/{externalId}/withdrawal",
        ];
        var found = app.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            .Where(e => e.Metadata.GetMetadata<IAllowAnonymous>() is not null)
            .Select(e => "/" + e.RoutePattern.RawText!.Trim('/').Replace("//", "/", StringComparison.Ordinal));
        Assert.Equal(open.Order(), found.Order());
    }

    private async Task<(Guid Id, string Email, Browser Browser)> PendingAsync()
    {
        var b = app.NewBrowser();
        await b.StartAsync();
        var email = $"pending-{Guid.NewGuid():N}@example.test";
        var answer = await b.PostAsync("sign-up", new { kind = "company", companyName = "Sample Pages", email, password = "river stone lamp seven", country = "IN", accepted = true });
        return ((await Browser.JsonAsync(answer)).GetProperty("id").GetGuid(), email, b);
    }

    private async Task<(byte[] Secret, List<string> Recovery)> AddAppAsync(Browser b)
    {
        var start = await Browser.JsonAsync(await b.PostAsync("mfa/app/start"));
        var key = start.GetProperty("key").GetString()!.Replace(" ", string.Empty, StringComparison.Ordinal);
        Assert.StartsWith("data:image/png;base64,", start.GetProperty("image").GetString(), StringComparison.Ordinal);
        var secret = FromBase32(key);
        Assert.Equal(HttpStatusCode.BadRequest, (await b.PostAsync("mfa/app/confirm", new { code = "" })).StatusCode);
        var answer = await b.PostAsync("mfa/app/confirm", new { code = Totp.Code(secret, Totp.Step(app.Clock.GetUtcNow())) });
        Assert.Equal(HttpStatusCode.OK, answer.StatusCode);
        return (secret, [.. (await Browser.JsonAsync(answer)).GetProperty("codes").EnumerateArray().Select(c => c.GetString()!)]);
    }

    private static byte[] FromBase32(string text)
    {
        var bytes = new List<byte>();
        int buffer = 0, bits = 0;
        foreach (var c in text)
        {
            buffer = ((buffer << 5) | "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567".IndexOf(c, StringComparison.Ordinal)) & 0xFFFF;
            bits += 5;
            if (bits >= 8)
            {
                bits -= 8;
                bytes.Add((byte)((buffer >> bits) & 255));
            }
        }

        return [.. bytes];
    }

    private async Task<HttpStatusCode> WithCookieAsync(string cookie)
    {
        using var client = ((WebApplicationFactory<Program>)typeof(ApiFixture).GetField("factory", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(app)!)
            .CreateClient(new() { BaseAddress = new Uri("https://localhost"), HandleCookies = false });
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri("/api/identity/sessions", UriKind.Relative));
        request.Headers.Add("Cookie", cookie);
        return (await client.SendAsync(request)).StatusCode;
    }

    [GeneratedRegex("\"traceId\":\"[^\"]*\"")]
    private static partial Regex TraceId();

    [GeneratedRegex("#id=(?<id>[0-9a-f-]{36})&key=(?<key>[A-Za-z0-9_-]+)")]
    private static partial Regex Link();
}
