using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Vms.Contracts;
using Vms.Identity.Application;
using Vms.Identity.Domain;
using Xunit;

namespace Vms.IntegrationTests;

public sealed partial class RoleTests(ApiFixture app) : IClassFixture<ApiFixture>
{
    private const string Password = "river stone lamp seven";
    private const string AdminEmail = "first-admin@example.test";
    private static readonly Guid Tester = new("00000000-0000-0000-0000-0000000000aa");
    private static readonly Guid SecondTester = new("00000000-0000-0000-0000-0000000000ab");

    public static TheoryData<string> Staff => new("Client", "CEO", "TechnologyAdmin", "BuHead", "Manager", "TeamLeader", "ProjectManager", "HrTeam", "FinancialTeam");

    [Theory]
    [MemberData(nameof(Staff))]
    public async Task Every_role_reaches_only_its_own_addresses(string role)
    {
        var rules = PermissionSeed.Load();
        var (b, _, _) = await StaffAsync(role);
        var marks = app.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>().Where(e => e.Metadata.GetMetadata<ActionMark>() is not null).ToList();
        Assert.True(marks.Count >= 14);
        foreach (var e in marks)
        {
            var action = e.Metadata.GetMetadata<ActionMark>()!.Action;
            var allowed = rules.Rules.Any(r => r.Kind == "action" && r.Item == action && r.Role == role && r.Access == "F");
            var path = "/" + e.RoutePattern.RawText!.Trim('/').Replace("{id:guid}", Guid.NewGuid().ToString(), StringComparison.Ordinal).Replace("{scopeId:guid}", Guid.NewGuid().ToString(), StringComparison.Ordinal).Replace("{key}", "APP-0", StringComparison.Ordinal).Replace("{kind}", "photo", StringComparison.Ordinal).Replace("{code}", "GR", StringComparison.Ordinal).Replace("{purpose}", "AI-02", StringComparison.Ordinal);
            var answer = e.Metadata.GetMetadata<HttpMethodMetadata>()!.HttpMethods[0] switch
            {
                "GET" => await b.GetAsync(path),
                "DELETE" => await b.DeleteAsync(path),
                "PUT" => await b.PutAsync(path),
                _ => await b.PostAsync(path),
            };
            Assert.True((answer.StatusCode != HttpStatusCode.Forbidden) == allowed, $"{role} {path}: {answer.StatusCode}");
            Assert.True((int)answer.StatusCode < 500, $"{role} {path}: {answer.StatusCode}");
        }
    }

    [Fact]
    public async Task A_freelancer_reaches_no_administration()
    {
        var (email, password) = await app.NewAccountAsync();
        var b = await app.SignedInAsync(email, password);
        Assert.Equal(HttpStatusCode.Forbidden, (await b.PostAsync("/api/admin/users/search")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await b.PostAsync("/api/audit/search")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await b.GetAsync("/api/admin/role-requests")).StatusCode);
        Assert.Equal("registration.self", Assert.Single((await b.StartAsync()).GetProperty("actions").EnumerateArray()).GetString());
    }

    [Fact]
    public void Every_address_has_a_rule_or_is_listed()
    {
        var found = app.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            .Where(e => e.Metadata.GetMetadata<ActionMark>() is null && e.Metadata.GetMetadata<IAllowAnonymous>() is null)
            .Select(e => "/" + e.RoutePattern.RawText!.Trim('/').Replace("//", "/", StringComparison.Ordinal)).ToList();
        Assert.NotEmpty(found);

        // These addresses only ever work on the signed-in person's own account. The start page counts what each module allows this person.
        Assert.All(found, p => Assert.True(p is "/api/start" or "/api/help" or "/api/help/ai" || p.StartsWith("/api/identity/", StringComparison.Ordinal) || p.StartsWith("/api/privacy/consents", StringComparison.Ordinal) || p.StartsWith("/api/privacy/my-", StringComparison.Ordinal), p));
    }

    [Fact]
    public async Task A_new_colleague_needs_a_second_person_and_then_signs_in()
    {
        var (admin, _, _) = await StaffAsync("TechnologyAdmin");
        var (hr, _, _) = await StaffAsync("HrTeam");
        var email = $"new-{Guid.NewGuid():N}@example.test";
        Assert.Equal(HttpStatusCode.NoContent, (await admin.PostAsync("/api/admin/users", new { name = "Sample Person", email, role = "TeamLeader" })).StatusCode);
        Assert.Equal("email-used", await Browser.CodeAsync(await admin.PostAsync("/api/admin/users", new { name = "Sample Person", email = email.ToUpperInvariant(), role = "TeamLeader" })));
        Assert.Null(app.Mail(email));
        var request = await OpenAsync(await app.UserIdAsync(email));
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.PostAsync($"/api/admin/role-requests/{request}/approve")).StatusCode);
        var shown = (await Browser.JsonAsync(await hr.GetAsync("/api/admin/role-requests"))).EnumerateArray().Single(r => r.GetProperty("id").GetGuid() == request);
        Assert.Equal("Sample Person", shown.GetProperty("person").GetString());
        Assert.True(shown.GetProperty("mayDecide").GetBoolean());
        Assert.Equal(HttpStatusCode.NoContent, (await hr.PostAsync($"/api/admin/role-requests/{request}/approve")).StatusCode);
        Assert.Equal("not-found", await Browser.CodeAsync(await hr.PostAsync($"/api/admin/role-requests/{request}/approve")));

        var b = app.NewBrowser();
        await b.StartAsync();
        await ChooseAsync(b, app.Mail(email)!);
        Assert.Equal("policy", (await Browser.JsonAsync(await b.PostAsync("sign-in", new { email, password = Password }))).GetProperty("stage").GetString());
        await b.StartAsync();
        Assert.Equal(HttpStatusCode.Forbidden, (await b.GetAsync("sessions")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await b.PostAsync("policies/accept")).StatusCode);
        await b.StartAsync();
        Assert.Equal(HttpStatusCode.OK, (await b.GetAsync("sessions")).StatusCode);
        Assert.Equal("not-expected", await Browser.CodeAsync(await b.PostAsync("policies/accept")));
    }

    [Fact]
    public async Task An_invitation_works_once_only_in_time_and_only_the_newest()
    {
        var (admin, _, _) = await StaffAsync("TechnologyAdmin");
        var (id, email) = await ApprovedAsync("TeamLeader");
        var first = app.Mail(email)!;
        app.Clock.Advance(TimeSpan.FromSeconds(2));
        Assert.Equal(HttpStatusCode.NoContent, (await admin.PostAsync($"/api/admin/users/{id}/invite")).StatusCode);
        var b = app.NewBrowser();
        await b.StartAsync();
        Assert.Equal(HttpStatusCode.BadRequest, (await FinishAsync(b, first)).StatusCode);
        var newest = app.Mails(email).Single(m => m != first);
        Assert.Equal(HttpStatusCode.NoContent, (await FinishAsync(b, newest)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await FinishAsync(b, newest)).StatusCode);
        Assert.Equal("not-found", await Browser.CodeAsync(await admin.PostAsync($"/api/admin/users/{id}/invite")));
        var (_, late) = await ApprovedAsync("TeamLeader");
        app.Clock.Advance(TimeSpan.FromDays(8));
        var c = app.NewBrowser();
        await c.StartAsync();
        Assert.Equal(HttpStatusCode.BadRequest, (await FinishAsync(c, app.Mail(late)!)).StatusCode);
    }

    [Fact]
    public async Task Nobody_decides_about_a_role_they_asked_for_or_would_get()
    {
        await using var scope = app.Services.CreateAsyncScope();
        var admin = scope.ServiceProvider.GetRequiredService<UserAdmin>();
        var (_, hrId, _) = await StaffAsync("HrTeam");
        var (id, _) = await ApprovedAsync("Manager");
        Assert.Null(await admin.RequestRoleAsync(hrId, id, "CEO", null, CancellationToken.None));
        var own = await OpenAsync(id);
        Assert.Equal("second-person", await admin.DecideAsync(hrId, own, true, CancellationToken.None));
        Assert.Equal("second-person", await admin.DecideAsync(id, own, true, CancellationToken.None));
        Assert.Equal("already", await admin.RequestRoleAsync(Tester, id, "CEO", null, CancellationToken.None));
        Assert.Equal("role", await admin.RequestRoleAsync(Tester, id, "Vendor", null, CancellationToken.None));
        Assert.Equal("role", await admin.RequestRoleAsync(Tester, await app.UserIdAsync((await app.NewAccountAsync()).Email), "CEO", null, CancellationToken.None));

        // The database refuses it too.
        await Assert.ThrowsAsync<Microsoft.Data.SqlClient.SqlException>(() => SqlFixture.ExecuteAsync(app.Sql.Data, $"UPDATE [identity].[RoleRequest] SET DecidedByUserId=RequestedByUserId WHERE Id='{own}'"));
        Assert.Null(await admin.DecideAsync(Tester, own, false, CancellationToken.None));
        Assert.DoesNotContain("CEO", await RolesAsync(id));
    }

    [Fact]
    public async Task Two_approvals_at_once_give_one_role()
    {
        var (id, _) = await ApprovedAsync("Manager");
        await using (var scope = app.Services.CreateAsyncScope())
        {
            Assert.Null(await scope.ServiceProvider.GetRequiredService<UserAdmin>().RequestRoleAsync(Tester, id, "CEO", null, CancellationToken.None));
        }

        var request = await OpenAsync(id);
        var answers = await Task.WhenAll(Enumerable.Range(0, 8).Select(async _ =>
        {
            await using var scope = app.Services.CreateAsyncScope();
            return await scope.ServiceProvider.GetRequiredService<UserAdmin>().DecideAsync(SecondTester, request, true, CancellationToken.None);
        }));
        Assert.Single(answers, a => a is null);
        Assert.Single(await RolesAsync(id), r => r == "CEO");
    }

    [Fact]
    public async Task A_removed_role_stops_working_at_once_and_ends_the_sessions()
    {
        var (admin, _, _) = await StaffAsync("TechnologyAdmin");
        var (other, otherId, _) = await StaffAsync("TechnologyAdmin");
        var role = (Guid)Assert.Single(await SqlFixture.QueryAsync(app.Sql.Data, $"SELECT Id FROM [identity].[UserRole] WHERE UserId='{otherId}' AND EndedAt IS NULL"))[0]!;
        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync("/api/admin/user-roles/" + role)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await other.GetAsync("/api/admin/lists")).StatusCode);
    }

    [Fact]
    public async Task Suspended_people_are_out_and_cannot_come_back_until_reactivated()
    {
        var (admin, adminId, _) = await StaffAsync("TechnologyAdmin");
        var (person, id, email) = await StaffAsync("ProjectManager");
        Assert.Equal("not-yourself", await Browser.CodeAsync(await admin.PostAsync($"/api/admin/users/{adminId}/suspend")));
        Assert.Equal(HttpStatusCode.NoContent, (await admin.PostAsync($"/api/admin/users/{id}/suspend")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await person.GetAsync("sessions")).StatusCode);
        await person.StartAsync();
        Assert.Equal(HttpStatusCode.Unauthorized, (await person.PostAsync("sign-in", new { email, password = Password })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.PostAsync($"/api/admin/users/{id}/reactivate")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await person.PostAsync("sign-in", new { email, password = Password })).StatusCode);
    }

    [Fact]
    public async Task Changes_need_a_recent_proof()
    {
        var (admin, _, _) = await StaffAsync("TechnologyAdmin");
        app.Clock.Advance(TimeSpan.FromMinutes(11));
        Assert.Equal("prove-again", await Browser.CodeAsync(await admin.PostAsync("/api/admin/units", new { name = "Later" })));
        Assert.Equal(HttpStatusCode.OK, (await admin.PostAsync("/api/admin/users/search")).StatusCode);
    }

    [Fact]
    public async Task Lists_show_only_what_the_role_may_see()
    {
        var (vendorEmail, _) = await app.NewAccountAsync();
        var vendor = await app.UserIdAsync(vendorEmail);
        foreach (var role in new[] { "TechnologyAdmin", "HrTeam" })
        {
            var (b, _, own) = await StaffAsync(role);
            var letter = PermissionSeed.Load().Rules.Single(r => r.Item == "VM-002" && r.Role == role).Access;
            var email = (await Browser.JsonAsync(await b.GetAsync("/api/admin/users/" + vendor))).GetProperty("email").GetString();
            Assert.Equal(letter switch { "F" or "E" or "V" => vendorEmail, "M" => "p***@example.test", _ => null }, email);

            // Searching for a hidden part must not reveal it.
            var found = (await Browser.JsonAsync(await b.PostAsync("/api/admin/users/search", new { text = vendorEmail }))).GetProperty("total").GetInt32();
            Assert.Equal(letter is "F" or "E" or "V" ? 1 : 0, found);
            Assert.Equal(1, (await Browser.JsonAsync(await b.PostAsync("/api/admin/users/search", new { text = own }))).GetProperty("total").GetInt32());
        }
    }

    [Fact]
    public async Task The_audit_log_can_be_read_checked_and_shows_who_read_it()
    {
        var (admin, adminId, _) = await StaffAsync("TechnologyAdmin");
        await admin.PostAsync("/api/audit/search", new { action = "role." });
        var page = await Browser.JsonAsync(await admin.PostAsync("/api/audit/search", new { action = "audit.read", actorUserId = adminId }));
        Assert.Equal("audit.read", page.GetProperty("entries")[0].GetProperty("action").GetString());
        Assert.Equal("Sample TechnologyAdmin", page.GetProperty("entries")[0].GetProperty("actor").GetString());
        var two = await Browser.JsonAsync(await admin.PostAsync("/api/audit/search", new { size = 2 }));
        Assert.True(two.GetProperty("more").GetBoolean());
        var last = two.GetProperty("entries")[1].GetProperty("entryNo").GetInt64();
        var next = await Browser.JsonAsync(await admin.PostAsync("/api/audit/search", new { size = 2, before = last }));
        Assert.Equal(last - 1, next.GetProperty("entries")[0].GetProperty("entryNo").GetInt64());
        Assert.Equal(HttpStatusCode.OK, (await admin.PostAsync("/api/audit/check")).StatusCode);
        Assert.DoesNotContain("@example.test", page.GetRawText(), StringComparison.Ordinal);
        var (ceo, _, _) = await StaffAsync("CEO");
        Assert.Equal(HttpStatusCode.OK, (await ceo.PostAsync("/api/audit/search")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await ceo.PostAsync("/api/audit/check")).StatusCode);
    }

    [Fact]
    public async Task Optional_consent_can_be_given_and_taken_back_and_the_proof_stays()
    {
        var (email, password) = await app.NewAccountAsync();
        var b = await app.SignedInAsync(email, password);
        var start = await Browser.JsonAsync(await b.GetAsync("/api/privacy/consents"));
        Assert.Equal(2, start.GetProperty("policies").GetArrayLength());
        Assert.All(start.GetProperty("optional").EnumerateArray(), o => Assert.Equal(JsonValueKind.Null, o.GetProperty("since").ValueKind));
        Assert.Equal(HttpStatusCode.NotFound, (await b.PutAsync("/api/privacy/consents/policy")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await b.DeleteAsync("/api/privacy/consents/policy")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await b.PutAsync("/api/privacy/consents/ai-resume")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await b.PutAsync("/api/privacy/consents/ai-resume")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await b.DeleteAsync("/api/privacy/consents/ai-resume")).StatusCode);
        var rows = await SqlFixture.QueryAsync(app.Sql.Data, $"SELECT c.WithdrawnAt FROM [privacy].[Consent] c JOIN [identity].[User] u ON u.SubjectId=c.SubjectId WHERE u.Id='{await app.UserIdAsync(email)}' AND c.Purpose='ai-resume'");
        Assert.IsType<DateTime>(Assert.Single(rows)[0]);
    }

    [Fact]
    public async Task Policies_can_be_read_without_an_account()
    {
        var policies = await Browser.JsonAsync(await app.NewBrowser().GetAsync("/api/privacy/policies"));
        Assert.Equal(2, policies.GetArrayLength());
        Assert.All(policies.EnumerateArray(), p => Assert.StartsWith("PLACEHOLDER", p.GetProperty("bodyText").GetString(), StringComparison.Ordinal));
    }

    [Fact]
    public async Task The_set_up_tool_makes_the_first_two_people_once()
    {
        await using var scope = app.Services.CreateAsyncScope();
        var admin = scope.ServiceProvider.GetRequiredService<UserAdmin>();
        Assert.Null(await admin.CreateFirstAsync("A", "ceo@example.test", "CEO", CancellationToken.None));
        var link = await admin.CreateFirstAsync("First Admin", AdminEmail, "TechnologyAdmin", CancellationToken.None);
        Assert.Contains("/reset-password#id=", link, StringComparison.Ordinal);
        Assert.Null(await admin.CreateFirstAsync("Someone Else", "else@example.test", "TechnologyAdmin", CancellationToken.None));
        Assert.NotNull(await admin.CreateFirstAsync("First HR", "first-hr@example.test", "HrTeam", CancellationToken.None));
        var again = await admin.CreateFirstAsync("First Admin", AdminEmail, "TechnologyAdmin", CancellationToken.None);
        Assert.NotNull(again);
        var b = app.NewBrowser();
        await b.StartAsync();
        Assert.Equal(HttpStatusCode.BadRequest, (await FinishAsync(b, link!)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await FinishAsync(b, again!)).StatusCode);
        await using var later = app.Services.CreateAsyncScope();
        Assert.Null(await later.ServiceProvider.GetRequiredService<UserAdmin>().CreateFirstAsync("First Admin", AdminEmail, "TechnologyAdmin", CancellationToken.None));
        Assert.Equal("setup", (await Browser.JsonAsync(await b.PostAsync("sign-in", new { email = AdminEmail, password = Password }))).GetProperty("stage").GetString());
    }

    private static async Task ChooseAsync(Browser b, string text) => (await FinishAsync(b, text)).EnsureSuccessStatusCode();

    private static Task<HttpResponseMessage> FinishAsync(Browser b, string text)
    {
        var m = Link().Match(text);
        return b.PostAsync("reset/finish", new { id = Guid.Parse(m.Groups[1].Value), key = m.Groups[2].Value, password = Password });
    }

    [GeneratedRegex("#id=([0-9a-f-]{36})&key=([^&\\s]+)")]
    private static partial Regex Link();

    /// <summary>A signed-in colleague with this role, made the same way as a real one.</summary>
    private async Task<(Browser Browser, Guid Id, string Email)> StaffAsync(string role)
    {
        var (id, email) = await ApprovedAsync(role);
        var b = app.NewBrowser();
        await b.StartAsync();
        await ChooseAsync(b, app.Mail(email)!);
        (await b.PostAsync("sign-in", new { email, password = Password })).EnsureSuccessStatusCode();
        var stage = (await b.StartAsync()).GetProperty("stage").GetString();
        Assert.Equal(PermissionSeed.Load().Roles.Single(r => r.Code == role).Mfa ? "setup" : "policy", stage);
        if (stage == "setup")
        {
            var key = (await Browser.JsonAsync(await b.PostAsync("mfa/app/start"))).GetProperty("key").GetString()!.Replace(" ", string.Empty, StringComparison.Ordinal);
            var bits = string.Concat(key.Select(c => Convert.ToString("ABCDEFGHIJKLMNOPQRSTUVWXYZ234567".IndexOf(c, StringComparison.Ordinal), 2).PadLeft(5, '0')));
            var secret = Enumerable.Range(0, bits.Length / 8).Select(i => Convert.ToByte(bits.Substring(i * 8, 8), 2)).ToArray();
            (await b.PostAsync("mfa/app/confirm", new { code = Totp.Code(secret, Totp.Step(app.Clock.GetUtcNow())) })).EnsureSuccessStatusCode();
            Assert.Equal("policy", (await b.StartAsync()).GetProperty("stage").GetString());
        }

        (await b.PostAsync("policies/accept")).EnsureSuccessStatusCode();
        Assert.Equal("full", (await b.StartAsync()).GetProperty("stage").GetString());
        return (b, id, email);
    }

    private async Task<(Guid Id, string Email)> ApprovedAsync(string role)
    {
        var email = $"{role.ToLowerInvariant()}-{Guid.NewGuid():N}@example.test";
        await using var scope = app.Services.CreateAsyncScope();
        var admin = scope.ServiceProvider.GetRequiredService<UserAdmin>();
        Assert.Null(await admin.CreateAsync(Tester, new NewStaff("Sample " + role, email, role, null), CancellationToken.None));
        var id = await app.UserIdAsync(email);
        Assert.Null(await admin.DecideAsync(SecondTester, await OpenAsync(id), true, CancellationToken.None));
        return (id, email);
    }

    private async Task<Guid> OpenAsync(Guid user) => (Guid)Assert.Single(await SqlFixture.QueryAsync(app.Sql.Data, $"SELECT Id FROM [identity].[RoleRequest] WHERE UserId='{user}' AND State='Open'"))[0]!;

    private async Task<List<string>> RolesAsync(Guid user) => [.. (await SqlFixture.QueryAsync(app.Sql.Data, $"SELECT RoleCode FROM [identity].[UserRole] WHERE UserId='{user}' AND EndedAt IS NULL")).Select(r => (string)r[0]!)];
}
