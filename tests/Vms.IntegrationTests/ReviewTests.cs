using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using Vms.Contracts;
using Vms.Identity.Application;
using Vms.Notifications.Application;
using Vms.Security;
using Xunit;

namespace Vms.IntegrationTests;

public sealed partial class ReviewTests(ApiFixture app) : IClassFixture<ApiFixture>
{
    private static int names;

    [Fact]
    public async Task HR_passes_and_the_BU_Head_of_that_unit_decides_for_each_service()
    {
        var unit = await app.UnitAsync();
        var (hr, _, _) = await app.StaffAsync("HrTeam");
        var (bu, _, buEmail) = await app.StaffAsync("BuHead", unit);
        var v = await VendorAsync("GR, XML");
        var keys = await KeysAsync(hr, v.Name);
        Assert.Equal(2, keys.Count);
        Assert.Empty(await KeysAsync(bu, v.Name));
        Assert.Equal(HttpStatusCode.NotFound, (await bu.GetAsync("/api/applications/" + keys[0])).StatusCode);

        Assert.Equal("unit-choose", await CodeAsync(hr, keys[0], new { action = "hr-pass" }));
        Assert.Null(await CodeAsync(hr, keys[0], new { action = "hr-pass", unitId = unit }));
        Assert.Contains("prospect", app.Mail(buEmail), StringComparison.Ordinal);
        Assert.DoesNotContain(v.Name, app.Mail(buEmail), StringComparison.Ordinal);
        Assert.Equal([keys[0]], await KeysAsync(bu, v.Name));

        // HR cannot take the decision of the BU Head, and a new registration has no shortcut past the assessment.
        Assert.Equal("not-allowed", await CodeAsync(hr, keys[0], new { action = "bu-assess", dueOn = "2099-01-01" }));
        Assert.Equal(["bu-assess", "bu-reject"], Strings((await DetailAsync(bu, keys[0])).GetProperty("actions")));
        Assert.Equal("not-allowed", await CodeAsync(bu, keys[0], new { action = "bu-accept" }));
        Assert.Equal("due", await CodeAsync(bu, keys[0], new { action = "bu-assess" }));
        var day = DateOnly.FromDateTime(app.Clock.GetUtcNow().UtcDateTime).AddDays(7);
        Assert.Equal("test-choose", await CodeAsync(bu, keys[0], new { action = "bu-assess", dueOn = day }));
        (await bu.PutAsync($"/api/tests?name=Sample&service=GR&unit={unit}", "%PDF-1.7 sample"u8.ToArray(), "test.pdf")).EnsureSuccessStatusCode();
        var test = (await DetailAsync(bu, keys[0])).GetProperty("tests")[0].GetProperty("id").GetGuid();
        Assert.Null(await CodeAsync(bu, keys[0], new { action = "bu-assess", dueOn = day, testFileId = test }));
        Assert.Equal("AssessmentAssigned", (await DetailAsync(bu, keys[0])).GetProperty("state").GetString());

        // The other service has its own decision.
        Assert.Equal("HrReview", (await DetailAsync(hr, keys[1])).GetProperty("state").GetString());
        Assert.Equal("reason", await CodeAsync(hr, keys[1], new { action = "hr-reject", reason = " " }));
        Assert.Null(await CodeAsync(hr, keys[1], new { action = "hr-reject", reason = "No experience with the tool." }));
        Assert.Contains("Reason: No experience with the tool.", app.Mail(v.Email), StringComparison.Ordinal);
        var status = await Browser.JsonAsync(await v.Browser.GetAsync("/api/onboarding"));
        Assert.Equal(["AssessmentAssigned", "NotAccepted"], status.GetProperty("applications").EnumerateArray().Select(a => a.GetProperty("state").GetString()!).Order());
        Assert.DoesNotContain("No experience", status.GetRawText(), StringComparison.Ordinal);
        var reason = (await DetailAsync(hr, keys[1])).GetProperty("activity")[0];
        Assert.Equal("No experience with the tool.", reason.GetProperty("reason").GetString());
        Assert.Equal("Sample HrTeam", reason.GetProperty("by").GetString());
    }

    [Fact]
    public async Task A_BU_Head_of_another_unit_or_without_a_unit_sees_nothing()
    {
        var unit = await app.UnitAsync();
        var (hr, _, _) = await app.StaffAsync("HrTeam");
        var (other, _, _) = await app.StaffAsync("BuHead", await app.UnitAsync());
        var (none, _, _) = await app.StaffAsync("BuHead");
        var v = await VendorAsync("GR");
        var key = Assert.Single(await KeysAsync(hr, v.Name));
        Assert.Null(await CodeAsync(hr, key, new { action = "hr-pass", unitId = unit }));
        foreach (var b in new[] { other, none })
        {
            Assert.Equal(0, (await Browser.JsonAsync(await b.PostAsync("/api/applications/search"))).GetProperty("total").GetInt32());
            Assert.Equal(HttpStatusCode.NotFound, (await b.GetAsync("/api/applications/" + key)).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await b.GetAsync($"/api/applications/{key}/files/resume")).StatusCode);
            Assert.Equal("not-found", await CodeAsync(b, key, new { action = "bu-reject", reason = "Not mine" }, "AA=="));
            Assert.DoesNotContain(key, await (await b.PostAsync("/api/applications/export")).Content.ReadAsStringAsync(TestContext.Current.CancellationToken), StringComparison.Ordinal);
        }
    }

    [Theory]
    [InlineData("HrTeam")]
    [InlineData("BuHead")]
    [InlineData("CEO")]
    [InlineData("Manager")]
    [InlineData("TeamLeader")]
    [InlineData("ProjectManager")]
    public async Task Each_reader_sees_exactly_the_fields_of_the_approved_table(string role)
    {
        var unit = await app.UnitAsync();
        var (hr, _, _) = await app.StaffAsync("HrTeam");
        var (reader, _, _) = await app.StaffAsync(role, unit);
        var v = await VendorAsync("GR", tax: true);
        var key = Assert.Single(await KeysAsync(hr, v.Name));
        Assert.Null(await CodeAsync(hr, key, new { action = "hr-pass", unitId = unit }));
        var detail = await DetailAsync(reader, key);
        var items = detail.GetProperty("sections").EnumerateArray().SelectMany(s => s.GetProperty("items").EnumerateArray()).ToDictionary(i => i.GetProperty("label").GetString()!, i => i.GetProperty("value").GetString()!);
        var rules = PermissionSeed.Load().Rules.Where(r => r.Role == role).ToDictionary(r => r.Item, r => r.Access);
        Check("VM-001", "Name", "Asha " + v.Name, null);
        Check("VM-002", "Email", v.Email, "p***@example.test");
        Check("VM-003", "Mobile", "+91 98765 43210", "****3210");
        Check("VM-005", "Date of birth", "1990-01-01", null);
        Check("VM-006", "Gender", "Female", null);
        Check("VM-010", "PAN", v.Pan!, "XXXXX" + v.Pan![5..9] + "X");
        Check("VM-008", "Aadhaar", "XXXX-XXXX-0123", "XXXX-XXXX-0123");
        Check("VM-018", "Experience", "8 years", null);
        Check("VM-021", "Additional information", "More about me", null);
        Assert.Equal(rules["VM-004"] is "F" or "E" or "V", items.ContainsKey("Address"));
        Assert.Equal(rules["VM-004"] == "M", items.ContainsKey("City and country"));
        Assert.DoesNotContain("1 Sample Street", rules["VM-004"] is "F" or "E" or "V" ? string.Empty : detail.GetRawText(), StringComparison.Ordinal);
        var asks = rules["UI-03"] is "F" or "E" or "V";
        Assert.Equal(!asks, items.ContainsKey("Security questions"));
        Assert.Equal(rules["VM-022"] is not ("F" or "E" or "V"), detail.GetProperty("notes").ValueKind == JsonValueKind.Null);

        // Files follow the table on their own address too, not only in the list.
        var shown = detail.GetProperty("files").EnumerateArray().Select(f => f.GetProperty("kind").GetString()!).ToHashSet();
        foreach (var (kind, item) in new[] { ("photo", "VM-007"), ("pan-photo", "VM-011"), ("nda", "VM-024") })
        {
            var may = rules[item] is "F" or "E" or "V" && (kind == "nda" || rules["UI-15"] is "F" or "E" or "V");
            Assert.True(shown.Contains(kind) == may, $"{role} {kind}");
            Assert.Equal(may ? HttpStatusCode.OK : HttpStatusCode.NotFound, (await reader.GetAsync($"/api/applications/{key}/files/{kind}")).StatusCode);
        }

        void Check(string item, string label, string full, string? masked)
        {
            var expected = rules[item] switch { "F" or "E" or "V" => full, "M" => masked, _ => null };
            Assert.True(items.GetValueOrDefault(label) == expected, $"{role} {item} {label}: {items.GetValueOrDefault(label)} instead of {expected}");
        }
    }

    [Fact]
    public async Task A_decision_on_an_old_view_and_two_decisions_at_once_are_stopped()
    {
        var (hr, _, _) = await app.StaffAsync("HrTeam");
        var v = await VendorAsync("GR");
        var key = Assert.Single(await KeysAsync(hr, v.Name));
        Assert.Equal("changed-elsewhere", await CodeAsync(hr, key, new { action = "hr-reject", reason = "Some reason" }, "AAAAAAAAAAE="));
        var version = (await DetailAsync(hr, key)).GetProperty("version").GetString();
        var answers = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => hr.PostAsync($"/api/applications/{key}/decision", new { version, action = "hr-reject", reason = "Some reason" })));
        Assert.Single(answers, a => a.StatusCode == HttpStatusCode.NoContent);
        Assert.All(answers, a => Assert.True((int)a.StatusCode < 500));
        Assert.Equal("not-allowed", await CodeAsync(hr, key, new { action = "hr-pass", unitId = await app.UnitAsync() }));
    }

    [Fact]
    public async Task HR_confirms_or_lifts_a_hold()
    {
        var (hr, _, _) = await app.StaffAsync("HrTeam");
        var first = await VendorAsync("GR", hold: true);
        var key = Assert.Single(await KeysAsync(hr, first.Name));
        Assert.Equal(["hr-continue", "hr-decline"], Strings((await DetailAsync(hr, key)).GetProperty("actions")));
        Assert.Null(await CodeAsync(hr, key, new { action = "hr-continue" }));
        Assert.Contains("can go on", app.Mail(first.Email), StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.NoContent, (await first.Browser.PostAsync("/api/onboarding/nda", new { way = "typed", name = "Asha Sample", agree = true })).StatusCode);
        var second = await VendorAsync("GR", hold: true);
        key = Assert.Single(await KeysAsync(hr, second.Name));
        Assert.Null(await CodeAsync(hr, key, new { action = "hr-decline", reason = "Security requirements are not met." }));
        Assert.Equal("NotAccepted", (await DetailAsync(hr, key)).GetProperty("state").GetString());
    }

    [Fact]
    public async Task Reopening_needs_a_reason_and_a_second_person()
    {
        var (hr, hrId, _) = await app.StaffAsync("HrTeam");
        var (admin, _, _) = await app.StaffAsync("TechnologyAdmin");
        var v = await VendorAsync("GR");
        var key = Assert.Single(await KeysAsync(hr, v.Name));
        Assert.Null(await CodeAsync(hr, key, new { action = "hr-reject", reason = "First view" }));
        Assert.DoesNotContain(key, (await Browser.JsonAsync(await admin.GetAsync("/api/reopen"))).GetRawText(), StringComparison.Ordinal);
        Assert.Equal("reason", await Browser.CodeAsync(await hr.PostAsync($"/api/applications/{key}/allow-reopen", new { text = "" })));
        Assert.Equal(HttpStatusCode.NoContent, (await hr.PostAsync($"/api/applications/{key}/allow-reopen", new { text = "New certificate" })).StatusCode);
        Assert.Equal("not-allowed", await Browser.CodeAsync(await hr.PostAsync($"/api/applications/{key}/allow-reopen", new { text = "Again" })));
        var open = await Browser.JsonAsync(await admin.GetAsync("/api/reopen"));
        var row = open.EnumerateArray().Single(r => r.GetProperty("key").GetString() == key);
        Assert.DoesNotContain(v.Name, open.GetRawText(), StringComparison.Ordinal);
        var id = row.GetProperty("id").GetGuid();
        await SqlFixture.ExecuteAsync(app.Sql.Data, $"UPDATE [onboarding].[Application] SET ReopenAllowedByUserId=(SELECT TOP 1 ActorUserId FROM [audit].[Entry] WHERE ActionCode='user.view') WHERE 1=0");
        Assert.Equal(HttpStatusCode.Forbidden, (await hr.PostAsync($"/api/reopen/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.PostAsync($"/api/reopen/{id}")).StatusCode);
        Assert.Equal("HrReview", (await DetailAsync(hr, key)).GetProperty("state").GetString());
        Assert.Equal("not-found", await Browser.CodeAsync(await admin.PostAsync($"/api/reopen/{id}")));

        // Someone with both roles still needs another person.
        Assert.Null(await CodeAsync(hr, key, new { action = "hr-reject", reason = "Second view" }));
        await hr.PostAsync($"/api/applications/{key}/allow-reopen", new { text = "Once more" });
        await using var scope = app.Services.CreateAsyncScope();
        Assert.Equal("second-person", await scope.ServiceProvider.GetRequiredService<Vms.Onboarding.Application.Applications>().ReopenAsync(new Me(hrId), id, CancellationToken.None));
    }

    [Fact]
    public async Task Reminders_are_sent_once_after_two_working_days_and_not_after_the_decision()
    {
        var (hr, _, hrEmail) = await app.StaffAsync("HrTeam");
        var v = await VendorAsync("GR");
        var key = Assert.Single(await KeysAsync(hr, v.Name));
        var due = (await DetailAsync(hr, key)).GetProperty("due").GetDateTime();
        Assert.True(due >= app.Clock.GetUtcNow().UtcDateTime.AddDays(1.9));
        await SendAsync();
        Assert.Equal(0, Chasers());
        app.Clock.Advance(due - app.Clock.GetUtcNow().UtcDateTime + TimeSpan.FromMinutes(1));
        await SendAsync();
        await SendAsync();
        for (var i = 0; i < 50 && Chasers() == 0; i++)
        {
            // The worker of the application may be the one that sends.
            await Task.Delay(100, TestContext.Current.CancellationToken);
        }

        Assert.Equal(1, Chasers());
        Assert.DoesNotContain(v.Name, app.Mails(hrEmail).Single(m => m.Contains("Chaser", StringComparison.Ordinal) && m.Contains(key, StringComparison.Ordinal)), StringComparison.Ordinal);

        // The clock has moved on, so the session is a new one.
        var (hr2, _, _) = await app.StaffAsync("HrTeam");
        var w = await VendorAsync("GR");
        var other = Assert.Single(await KeysAsync(hr2, w.Name));
        Assert.Null(await CodeAsync(hr2, other, new { action = "hr-reject", reason = "Some reason" }));
        app.Clock.Advance(TimeSpan.FromDays(6));
        await SendAsync();
        Assert.DoesNotContain(app.Mails(hrEmail), m => m.Contains(other + "\n", StringComparison.Ordinal) && m.Contains("Chaser", StringComparison.Ordinal));

        int Chasers() => app.Mails(hrEmail).Count(m => m.Contains("Chaser", StringComparison.Ordinal) && m.Contains(key + "\n", StringComparison.Ordinal));
        async Task SendAsync()
        {
            await using var scope = app.Services.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<Reminders>().SendDueAsync(CancellationToken.None);
        }
    }

    [Fact]
    public async Task The_export_masks_emails_neutralizes_formulas_and_is_logged()
    {
        var (hr, hrId, _) = await app.StaffAsync("HrTeam");
        var v = await VendorAsync("GR", firstName: "=HYPERLINK(1)");
        var answer = await hr.PostAsync("/api/applications/export", new { text = v.Name });
        var csv = await answer.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.Contains("\"'=HYPERLINK(1) " + v.Name + "\"", csv, StringComparison.Ordinal);
        Assert.Contains("\"p***@example.test\"", csv, StringComparison.Ordinal);
        Assert.DoesNotContain(v.Email, csv, StringComparison.Ordinal);
        Assert.Single(await SqlFixture.QueryAsync(app.Sql.Data, $"SELECT 1 FROM [audit].[Entry] WHERE ActionCode='application.export' AND ActorUserId='{hrId}'"));
        var (ceo, _, _) = await app.StaffAsync("CEO");
        Assert.Equal(HttpStatusCode.Forbidden, (await ceo.PostAsync("/api/applications/export")).StatusCode);
    }

    [Fact]
    public async Task Notes_and_priority_belong_to_HR_and_notes_are_encrypted()
    {
        var unit = await app.UnitAsync();
        var (hr, _, _) = await app.StaffAsync("HrTeam");
        var (bu, _, _) = await app.StaffAsync("BuHead", unit);
        var v = await VendorAsync("GR");
        var key = Assert.Single(await KeysAsync(hr, v.Name));
        Assert.Null(await CodeAsync(hr, key, new { action = "hr-pass", unitId = unit }));
        Assert.Equal(HttpStatusCode.NoContent, (await hr.PostAsync($"/api/applications/{key}/notes", new { text = "Call back on Monday" })).StatusCode);
        Assert.Equal("note", await Browser.CodeAsync(await hr.PostAsync($"/api/applications/{key}/notes", new { text = " " })));
        Assert.Equal(HttpStatusCode.Forbidden, (await bu.PostAsync($"/api/applications/{key}/notes", new { text = "x" })).StatusCode);
        Assert.Equal("Call back on Monday", (await DetailAsync(bu, key)).GetProperty("notes")[0].GetProperty("text").GetString());
        Assert.All(await SqlFixture.QueryAsync(app.Sql.Data, "SELECT NoteEnc FROM [vendors].[StaffNote]"), r => Assert.Equal(-1, ((byte[])r[0]!).AsSpan().IndexOf("Monday"u8)));
        Assert.Equal(HttpStatusCode.NoContent, (await hr.PutAsync($"/api/applications/{key}/priority", new { priority = "High" })).StatusCode);
        Assert.Equal("not-found", await Browser.CodeAsync(await hr.PutAsync($"/api/applications/{key}/priority", new { priority = "Urgent" })));
        Assert.Equal(HttpStatusCode.Forbidden, (await bu.PutAsync($"/api/applications/{key}/priority", new { priority = "Low" })).StatusCode);
        Assert.Equal("High", (await DetailAsync(bu, key)).GetProperty("priority").GetString());
    }

    [Fact]
    public async Task HR_sets_the_usual_unit_of_a_service()
    {
        var unit = await app.UnitAsync();
        var (hr, _, _) = await app.StaffAsync("HrTeam");
        Assert.Equal(HttpStatusCode.NoContent, (await hr.PutAsync("/api/services/MATH", new { unitId = unit })).StatusCode);
        Assert.Equal("not-found", await Browser.CodeAsync(await hr.PutAsync("/api/services/NONE", new { unitId = unit })));
        Assert.Equal("not-found", await Browser.CodeAsync(await hr.PutAsync("/api/services/MATH", new { unitId = Guid.NewGuid() })));
        var v = await VendorAsync("MATH");
        var key = Assert.Single(await KeysAsync(hr, v.Name));
        Assert.Equal(unit, (await DetailAsync(hr, key)).GetProperty("usualUnit").GetGuid());
        Assert.Equal(HttpStatusCode.NoContent, (await hr.PutAsync("/api/services/MATH", new { unitId = (Guid?)null })).StatusCode);
    }

    [Fact]
    public async Task An_invited_person_registers_and_the_BU_Head_may_skip_the_assessment()
    {
        var unit = await app.UnitAsync();
        var (hr, _, hrEmail) = await app.StaffAsync("HrTeam");
        var (bu, _, buEmail) = await app.StaffAsync("BuHead", unit);
        var email = $"invited-{Guid.NewGuid():N}@example.test";
        Assert.Equal(HttpStatusCode.NoContent, (await InviteAsync(bu, unit, email)).StatusCode);
        Assert.Equal("invited-already", (await Browser.JsonAsync(await InviteAsync(bu, unit, email))).GetProperty("errors").GetProperty("email")[0].GetString());
        var (id, key) = LinkOf(app.Mail(email)!);
        var open = app.NewBrowser();
        await open.StartAsync();
        Assert.Equal("link", await Browser.CodeAsync(await open.PostAsync("/api/invitations/answer/open", new { id, key = "wrong" })));
        Assert.Equal("link", await Browser.CodeAsync(await open.PostAsync("/api/invitations/answer/accept", new { id = Guid.NewGuid(), key })));
        var seen = await Browser.JsonAsync(await open.PostAsync("/api/invitations/answer/open", new { id, key }));
        Assert.Equal(["route", "service"], seen.EnumerateObject().Select(p => p.Name).Order());
        Assert.Equal(HttpStatusCode.NoContent, (await open.PostAsync("/api/invitations/answer/accept", new { id, key })).StatusCode);
        Assert.Equal("link", await Browser.CodeAsync(await open.PostAsync("/api/invitations/answer/decline", new { id, key })));
        Assert.Contains("/sign-up", app.Mail(email), StringComparison.Ordinal);
        Assert.Contains("accepted", app.Mail(hrEmail), StringComparison.Ordinal);
        Assert.Contains("accepted", app.Mail(buEmail), StringComparison.Ordinal);

        var v = await VendorAsync(null, email: email);
        var mine = await KeysAsync(hr, v.Name);
        var app1 = await DetailAsync(hr, Assert.Single(mine));
        Assert.Equal("invited", app1.GetProperty("route").GetString());
        Assert.Equal("Sample unit", app1.GetProperty("unit").GetString()![..11]);
        Assert.Null(await CodeAsync(hr, mine[0], new { action = "hr-pass", unitId = unit }));
        Assert.Equal(["bu-accept", "bu-assess", "bu-reject"], Strings((await DetailAsync(bu, mine[0])).GetProperty("actions")));
        Assert.Null(await CodeAsync(bu, mine[0], new { action = "bu-accept" }));
        Assert.Equal("Contracting", (await DetailAsync(bu, mine[0])).GetProperty("state").GetString());
        Assert.Contains("Notice of acceptance", app.Mail(email), StringComparison.Ordinal);
        Assert.Contains("contract and rate negotiation", app.Mail(hrEmail), StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_direct_route_skips_HR_and_can_only_be_accepted()
    {
        var unit = await app.UnitAsync();
        var (bu, _, _) = await app.StaffAsync("BuHead", unit);
        var email = $"direct-{Guid.NewGuid():N}@example.test";
        var refused = await Browser.JsonAsync(await InviteAsync(bu, unit, email, route: "direct", customerChecked: false));
        Assert.Equal("customer-check", refused.GetProperty("errors").GetProperty("customerChecked")[0].GetString());
        Assert.Equal(HttpStatusCode.NoContent, (await InviteAsync(bu, unit, email, route: "direct", needsContract: true)).StatusCode);
        await AcceptAsync(email);
        var v = await VendorAsync(null, email: email);
        var key = Assert.Single(await KeysAsync(bu, v.Name));
        var detail = await DetailAsync(bu, key);
        Assert.Equal("BuReview", detail.GetProperty("state").GetString());
        Assert.Equal(["bu-accept"], Strings(detail.GetProperty("actions")));
        Assert.Equal("not-allowed", await CodeAsync(bu, key, new { action = "bu-reject", reason = "Some reason" }));
        Assert.Null(await CodeAsync(bu, key, new { action = "bu-accept" }));
        Assert.Equal("Contracting", (await DetailAsync(bu, key)).GetProperty("state").GetString());
    }

    [Theory]
    [InlineData(false, "Onboarding")]
    [InlineData(true, "NdaPending")]
    public async Task With_the_short_form_no_questions_are_asked(bool needsContract, string state)
    {
        var unit = await app.UnitAsync();
        var (bu, _, _) = await app.StaffAsync("BuHead", unit);
        var email = $"short-{Guid.NewGuid():N}@example.test";
        await InviteAsync(bu, unit, email, route: "direct", shortForm: true, needsContract: needsContract);
        await AcceptAsync(email);
        var v = await VendorAsync(null, email: email, sign: false, questions: false);
        var status = await Browser.JsonAsync(await v.Browser.GetAsync("/api/onboarding"));
        Assert.Equal(state, status.GetProperty("applications")[0].GetProperty("state").GetString());
        if (needsContract)
        {
            await v.Browser.PostAsync("/api/onboarding/nda", new { way = "typed", name = "Asha Sample", agree = true });
            Assert.Equal("Contracting", (await Browser.JsonAsync(await v.Browser.GetAsync("/api/onboarding"))).GetProperty("applications")[0].GetProperty("state").GetString());
        }
    }

    [Fact]
    public async Task A_direct_vendor_without_a_contract_goes_to_onboarding_after_acceptance()
    {
        var unit = await app.UnitAsync();
        var (bu, _, _) = await app.StaffAsync("BuHead", unit);
        var email = $"nocontract-{Guid.NewGuid():N}@example.test";
        await InviteAsync(bu, unit, email, route: "direct");
        await AcceptAsync(email);
        var v = await VendorAsync(null, email: email);
        var key = Assert.Single(await KeysAsync(bu, v.Name));
        Assert.Null(await CodeAsync(bu, key, new { action = "bu-accept" }));
        Assert.Equal("Onboarding", (await DetailAsync(bu, key)).GetProperty("state").GetString());
    }

    [Fact]
    public async Task A_registered_vendor_accepts_and_the_service_is_added_without_a_second_NDA()
    {
        var unit = await app.UnitAsync();
        var (hr, _, _) = await app.StaffAsync("HrTeam");
        var v = await VendorAsync("GR");
        Assert.Equal(HttpStatusCode.NoContent, (await InviteAsync(hr, unit, v.Email, service: "IDX")).StatusCode);
        await AcceptAsync(v.Email);
        var apps = (await Browser.JsonAsync(await v.Browser.GetAsync("/api/onboarding"))).GetProperty("applications").EnumerateArray().ToDictionary(a => a.GetProperty("service").GetString()!, a => a.GetProperty("state").GetString());
        Assert.Equal("HrReview", apps["Indexing"]);
        Assert.Equal(2, apps.Count);
    }

    [Fact]
    public async Task Invitations_can_be_declined_cancelled_and_sent_again_and_run_out()
    {
        var unit = await app.UnitAsync();
        var (bu, _, buEmail) = await app.StaffAsync("BuHead", unit);
        var (other, _, _) = await app.StaffAsync("BuHead", await app.UnitAsync());
        var email = $"again-{Guid.NewGuid():N}@example.test";
        Assert.Equal("choose", (await Browser.JsonAsync(await InviteAsync(other, unit, email))).GetProperty("errors").GetProperty("unit")[0].GetString());
        await InviteAsync(bu, unit, email);
        var first = LinkOf(app.Mail(email)!);
        Assert.Empty((await Browser.JsonAsync(await other.GetAsync("/api/invitations"))).GetProperty("invitations").EnumerateArray());
        Assert.Equal("not-found", await Browser.CodeAsync(await other.PostAsync($"/api/invitations/{first.Id}/cancel")));
        app.Clock.Advance(TimeSpan.FromSeconds(2));
        Assert.Equal(HttpStatusCode.NoContent, (await bu.PostAsync($"/api/invitations/{first.Id}/resend")).StatusCode);
        var open = app.NewBrowser();
        await open.StartAsync();
        Assert.Equal("link", await Browser.CodeAsync(await open.PostAsync("/api/invitations/answer/open", new { id = first.Id, key = first.Key })));
        var newest = LinkOf(app.Mails(email).Single(m => !m.Contains(first.Key, StringComparison.Ordinal)));
        Assert.Equal(HttpStatusCode.NoContent, (await open.PostAsync("/api/invitations/answer/decline", new { id = newest.Id, key = newest.Key })).StatusCode);
        Assert.Contains("declined", app.Mail(buEmail), StringComparison.Ordinal);
        var second = $"late-{Guid.NewGuid():N}@example.test";
        await InviteAsync(bu, unit, second);
        var late = LinkOf(app.Mail(second)!);
        app.Clock.Advance(TimeSpan.FromDays(8));
        Assert.Equal("link", await Browser.CodeAsync(await open.PostAsync("/api/invitations/answer/accept", new { id = late.Id, key = late.Key })));
    }

    [Fact]
    public async Task A_role_can_be_held_for_two_units()
    {
        await using var scope = app.Services.CreateAsyncScope();
        var admin = scope.ServiceProvider.GetRequiredService<UserAdmin>();
        var (_, id, _) = await app.StaffAsync("BuHead", await app.UnitAsync());
        Assert.Equal("unit", await admin.RequestRoleAsync(Guid.NewGuid(), id, "BuHead", Guid.NewGuid(), CancellationToken.None));
        Assert.Null(await admin.RequestRoleAsync(Guid.NewGuid(), id, "BuHead", await app.UnitAsync(), CancellationToken.None));
    }

    private static List<string> Strings(JsonElement list) => [.. list.EnumerateArray().Select(a => a.GetString()!).Order()];

    private static async Task<JsonElement> DetailAsync(Browser b, string key) => await Browser.JsonAsync(await b.GetAsync("/api/applications/" + key));

    private static async Task<List<string>> KeysAsync(Browser b, string name) =>
        [.. (await Browser.JsonAsync(await b.PostAsync("/api/applications/search", new { text = name }))).GetProperty("applications").EnumerateArray().Select(a => a.GetProperty("key").GetString()!).Order()];

    /// <summary>Decides on the newest view, or on the given version. Gives the problem code or null.</summary>
    private static async Task<string?> CodeAsync(Browser b, string key, object decision, string? version = null)
    {
        version ??= (await DetailAsync(b, key)).GetProperty("version").GetString();
        var body = JsonSerializer.SerializeToNode(decision)!.AsObject();
        body["version"] = version;
        var answer = await b.PostAsync($"/api/applications/{key}/decision", body);
        return answer.StatusCode == HttpStatusCode.NoContent ? null : await Browser.CodeAsync(answer);
    }

    private static Task<HttpResponseMessage> InviteAsync(Browser b, Guid unit, string email, string route = "invited", string service = "GR", bool customerChecked = true, bool shortForm = false, bool needsContract = false) =>
        b.PostAsync("/api/invitations", new { route, kind = "individual", name = "Asha Sample", email, service, unitId = unit, customerChecked, shortForm, needsContract, needsBank = false });

    private static (Guid Id, string Key) LinkOf(string mail)
    {
        var m = Link().Match(mail);
        return (Guid.Parse(m.Groups[1].Value), m.Groups[2].Value);
    }

    [GeneratedRegex("/invitation#id=([0-9a-f-]{36})&key=([0-9a-f]+)")]
    private static partial Regex Link();

    private async Task AcceptAsync(string email)
    {
        var (id, key) = LinkOf(app.Mails(email).Single(m => m.Contains("/invitation#", StringComparison.Ordinal)));
        var open = app.NewBrowser();
        await open.StartAsync();
        (await open.PostAsync("/api/invitations/answer/accept", new { id, key })).EnsureSuccessStatusCode();
    }

    /// <summary>A registered vendor with a last name of its own, so that a search finds only this one.</summary>
    private async Task<(Browser Browser, string Email, string Name, string? Pan)> VendorAsync(string? services, bool tax = false, bool hold = false, bool sign = true, bool questions = true, string? email = null, string firstName = "Asha")
    {
        var number = Interlocked.Increment(ref names);
        var name = "Vendor" + Guid.NewGuid().ToString("N")[..12];
        var (address, password) = await app.NewAccountAsync(country: tax ? "IN" : "GB", email: email);
        var b = await app.SignedInAsync(address, password);
        var fields = new List<(string Name, string Value)>
        {
            ("firstName", firstName), ("lastName", name), ("adult", "yes"), ("mobile", "+91 98765 43210"), ("street", "1 Sample Street"), ("city", "Chennai"), ("pinCode", "600001"), ("birthDate", "1990-01-01"), ("gender", "F"),
            ("experienceYears", "8"), ("platforms", "Word"), ("specializations", "Science"), ("workType", "PART"), ("additionalInfo", "More about me"),
        };
        if (services is not null)
        {
            fields.Add(("services", services));
        }

        (await b.PutAsync("/api/registration/fields", new { fields = fields.Select(f => new { name = f.Name, value = f.Value }) })).EnsureSuccessStatusCode();
        string? pan = null;
        if (tax)
        {
            pan = $"QR{(char)('A' + (number % 26))}PE{number + 2000:0000}F";
            (await b.PutAsync("/api/registration/tax", new { pan, aadhaar = "2345 6789 0123" })).EnsureSuccessStatusCode();
            byte[] png = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==");
            (await b.PutAsync("/api/registration/pictures/photo", png, "me.png")).EnsureSuccessStatusCode();
            (await b.PutAsync("/api/registration/pictures/pan-photo", png, "pan.png")).EnsureSuccessStatusCode();
        }

        var codes = (await Browser.JsonAsync(await b.GetAsync("/api/registration"))).GetProperty("questions").EnumerateArray().Select(q => q.GetProperty("code").GetString()!).ToList();
        Assert.Equal(questions, codes.Count > 0);
        if (questions)
        {
            (await b.PutAsync("/api/registration/answers", new { answers = codes.ToDictionary(c => c, c => hold && c == "SI01" ? "no" : "yes") })).EnsureSuccessStatusCode();
        }

        var sent = await b.PostAsync("/api/registration/submit", new { declared = true });
        Assert.True(sent.IsSuccessStatusCode, await sent.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        if (sign && !hold)
        {
            (await b.PostAsync("/api/onboarding/nda", new { way = "typed", name = "Asha Sample", agree = true })).EnsureSuccessStatusCode();
        }

        return (b, address, name, pan);
    }

    private sealed record Me(Guid UserId) : ICurrentUser
    {
        public Guid SubjectId => Guid.Empty;

        public bool IsRecent => true;
    }
}
