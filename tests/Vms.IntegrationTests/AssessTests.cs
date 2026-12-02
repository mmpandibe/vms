using System.IO.Compression;
using System.Net;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Vms.Contracts;
using Vms.Notifications.Application;
using Xunit;

namespace Vms.IntegrationTests;

public sealed class AssessTests(ApiFixture app) : IClassFixture<ApiFixture>
{
    private const string TestLines = "First line of the test\nSecond line of the test\nThird line of the test";

    [Fact]
    public async Task A_test_is_assigned_done_rated_and_passed()
    {
        var c = await CaseAsync("ATW");
        Assert.Contains("/assessments", app.Mail(c.Email), StringComparison.Ordinal);
        var mine = Assert.Single(await MineAsync(c.Vendor));
        Assert.Equal("To do", mine.GetProperty("status").GetString());
        var id = mine.GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.OK, (await c.Vendor.GetAsync($"/api/assessments/{id}/files/test-file")).StatusCode);
        Assert.Equal("no-result", await Browser.CodeAsync(await c.Vendor.PostAsync($"/api/assessments/{id}/send")));
        Assert.Equal("test-type", await Browser.CodeAsync(await c.Vendor.PutAsync($"/api/assessments/{id}/result", "MZ"u8.ToArray(), "result.exe")));
        Assert.Equal(HttpStatusCode.NoContent, (await c.Vendor.PutAsync($"/api/assessments/{id}/result", Word("Old"), "old.docx")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await c.Vendor.PutAsync($"/api/assessments/{id}/result", Word("First line changed"), "result.docx")).StatusCode);

        // Nobody reads the result before it is sent, and the replaced file is gone.
        Assert.Equal(HttpStatusCode.NotFound, (await c.Bu.GetAsync($"/api/applications/{c.Key}/files/test-result")).StatusCode);
        Assert.Single(await SqlFixture.QueryAsync(app.Sql.Data, $"SELECT 1 FROM [documents].[Document] WHERE OwnerRecordId='{id}'"));
        Assert.Equal(HttpStatusCode.NoContent, (await c.Vendor.PostAsync($"/api/assessments/{id}/send")).StatusCode);
        Assert.Equal("not-found", await Browser.CodeAsync(await c.Vendor.PostAsync($"/api/assessments/{id}/send")));
        Assert.Equal("not-found", await Browser.CodeAsync(await c.Vendor.PutAsync($"/api/assessments/{id}/result", Word("Late"), "late.docx")));
        Assert.Contains("was submitted", app.Mail(c.BuEmail), StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.OK, (await c.Bu.GetAsync($"/api/applications/{c.Key}/files/test-result")).StatusCode);

        var process = (await DetailAsync(c.Bu, c.Key)).GetProperty("assessment").GetProperty("processes")[0];
        var codes = process.GetProperty("parameters").EnumerateArray().Select(p => p.GetProperty("code").GetString()!).ToList();
        Assert.Equal(3, codes.Count);
        Assert.Equal("ratings", await CodeAsync(c.Bu, c.Key, new { action = "bu-pass" }));
        Assert.Equal("ratings", await CodeAsync(c.Bu, c.Key, new { action = "bu-pass", ratings = codes.ToDictionary(x => x, _ => 6) }));
        Assert.Equal("ratings", await CodeAsync(c.Bu, c.Key, new { action = "bu-pass", ratings = new Dictionary<string, int> { [codes[0]] = 4 } }));
        Assert.Null(await CodeAsync(c.Bu, c.Key, new { action = "bu-pass", ratings = codes.ToDictionary(x => x, _ => 4), remarks = "Good work" }));
        var detail = await DetailAsync(c.Bu, c.Key);
        Assert.Equal("Contracting", detail.GetProperty("state").GetString());
        Assert.Equal("Good work", detail.GetProperty("assessment").GetProperty("remarks").GetString());
        Assert.Equal([4, 4, 4], detail.GetProperty("assessment").GetProperty("ratings").EnumerateArray().Select(r => r.GetProperty("rating").GetInt32()));
        Assert.Contains("Notice of acceptance", app.Mail(c.Email), StringComparison.Ordinal);

        // The vendor sees the status only.
        mine = Assert.Single(await MineAsync(c.Vendor));
        Assert.Equal("Passed", mine.GetProperty("status").GetString());
        Assert.DoesNotContain("Good work", mine.GetRawText(), StringComparison.Ordinal);
        Assert.All(await SqlFixture.QueryAsync(app.Sql.Data, $"SELECT RemarksEnc FROM [onboarding].[Assessment] WHERE Id='{id}'"), r => Assert.Equal(-1, ((byte[])r[0]!).AsSpan().IndexOf("Good"u8)));
    }

    [Fact]
    public async Task A_failed_test_has_a_reason_and_a_list_of_corrections()
    {
        var c = await CaseAsync("GR");
        var id = await SendAsync(c);
        Assert.Equal("excel-type", await Browser.CodeAsync(await c.Bu.PutAsync($"/api/applications/{c.Key}/corrections", Word("x"), "list.docx")));
        Assert.Equal(HttpStatusCode.NoContent, (await c.Bu.PutAsync($"/api/applications/{c.Key}/corrections", Sheet("Wrong word", "Right word"), "list.xlsx")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await c.Vendor.GetAsync($"/api/assessments/{id}/files/corrections")).StatusCode);
        Assert.Equal("reason", await CodeAsync(c.Bu, c.Key, new { action = "bu-fail" }));
        Assert.Null(await CodeAsync(c.Bu, c.Key, new { action = "bu-fail", reason = "Too many errors." }));
        Assert.Contains("Reason: Too many errors.", app.Mail(c.Email), StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.OK, (await c.Vendor.GetAsync($"/api/assessments/{id}/files/corrections")).StatusCode);
        Assert.Equal("Not passed", Assert.Single(await MineAsync(c.Vendor)).GetProperty("status").GetString());
        Assert.Equal("NotPassed", (await DetailAsync(c.Bu, c.Key)).GetProperty("state").GetString());
    }

    [Fact]
    public async Task Only_the_own_test_of_the_own_unit_and_service_can_be_used()
    {
        var unit = await app.UnitAsync();
        var (bu, _, _) = await app.StaffAsync("BuHead", unit);
        var otherUnit = await app.UnitAsync();
        var (otherBu, _, _) = await app.StaffAsync("BuHead", otherUnit);
        Assert.Equal("choose", await Browser.CodeAsync(await AddTestAsync(bu, otherUnit, "GR", "Not mine")));
        Assert.Equal("test-type", await Browser.CodeAsync(await bu.PutAsync($"/api/tests?name=x&service=GR&unit={unit}", "GIF89a"u8.ToArray(), "x.gif")));
        var theirs = await TestAsync(otherBu, otherUnit, "GR");
        var wrongService = await TestAsync(bu, unit, "IDX");
        var retired = await TestAsync(bu, unit, "GR");
        Assert.Equal("not-found", await Browser.CodeAsync(await otherBu.PostAsync($"/api/tests/{retired}/retire")));
        Assert.Equal(HttpStatusCode.NoContent, (await bu.PostAsync($"/api/tests/{retired}/retire")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await otherBu.GetAsync($"/api/tests/{wrongService}/file")).StatusCode);
        var (key, _, _, _) = await ReviewAsync(unit, "GR");
        var day = Day(7);
        foreach (var test in new[] { theirs, wrongService, retired, Guid.NewGuid() })
        {
            Assert.Equal("test-choose", await CodeAsync(bu, key, new { action = "bu-assess", dueOn = day, testFileId = test }));
        }

        Assert.Equal("BuReview", (await DetailAsync(bu, key)).GetProperty("state").GetString());
    }

    [Fact]
    public async Task Another_vendor_cannot_touch_the_assessment()
    {
        var c = await CaseAsync("GR");
        var id = Assert.Single(await MineAsync(c.Vendor)).GetProperty("id").GetGuid();
        var other = await CaseAsync("GR");
        Assert.Equal(HttpStatusCode.NotFound, (await other.Vendor.GetAsync($"/api/assessments/{id}/files/test-file")).StatusCode);
        Assert.Equal("not-found", await Browser.CodeAsync(await other.Vendor.PutAsync($"/api/assessments/{id}/result", Word("x"), "x.docx")));
        Assert.Equal("not-found", await Browser.CodeAsync(await other.Vendor.PostAsync($"/api/assessments/{id}/send")));
        Assert.Equal(HttpStatusCode.NotFound, (await other.Bu.GetAsync($"/api/applications/{c.Key}/files/test-file")).StatusCode);
    }

    [Fact]
    public async Task The_date_can_be_moved_and_an_undone_test_can_be_closed()
    {
        var c = await CaseAsync("GR");
        Assert.Equal("due", await Browser.CodeAsync(await c.Bu.PostAsync($"/api/applications/{c.Key}/test", new { dueOn = Day(-1) })));
        Assert.Equal(HttpStatusCode.NoContent, (await c.Bu.PostAsync($"/api/applications/{c.Key}/test", new { dueOn = Day(20) })).StatusCode);
        Assert.Equal(Day(20), DateOnly.FromDateTime(Assert.Single(await MineAsync(c.Vendor)).GetProperty("due").GetDateTime()));
        Assert.Null(await CodeAsync(c.Bu, c.Key, new { action = "bu-close", reason = "Not undertaken." }));
        var mine = Assert.Single(await MineAsync(c.Vendor));
        Assert.Equal("Closed", mine.GetProperty("status").GetString());
        Assert.Equal("not-found", await Browser.CodeAsync(await c.Vendor.PutAsync($"/api/assessments/{mine.GetProperty("id").GetGuid()}/result", Word("x"), "x.docx")));
    }

    [Fact]
    public async Task Reminders_go_to_the_vendor_after_the_date_and_to_the_BU_Head_after_the_result()
    {
        var c = await CaseAsync("GR");
        app.Clock.Advance(TimeSpan.FromDays(8));
        await RemindAsync();
        await MailAsync(c.Email, "not undertaken the assessment");
        var vendor = await app.SignedInAsync(c.Email, "river stone lamp seven");
        var id = Assert.Single(await MineAsync(vendor)).GetProperty("id").GetGuid();
        Assert.True(Assert.Single(await MineAsync(vendor)).GetProperty("late").GetBoolean());
        (await vendor.PutAsync($"/api/assessments/{id}/result", Word("x"), "x.docx")).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.NoContent, (await vendor.PostAsync($"/api/assessments/{id}/send")).StatusCode);
        app.Clock.Advance(TimeSpan.FromDays(5));
        await RemindAsync();
        await MailAsync(c.BuEmail, "awaiting your review");
    }

    [Fact]
    public async Task Ai_helps_reviewers_only_when_the_vendor_allowed_it()
    {
        var c = await CaseAsync("ATW", summary: "Sample Asha writes alt text, mail asha@example.test, call +44 20 7946 0000");
        Assert.Equal("ai-not-allowed", await Browser.CodeAsync(await c.Bu.PostAsync($"/api/applications/{c.Key}/ai/AI-02")));
        Assert.False((await DetailAsync(c.Bu, c.Key)).GetProperty("ai").GetProperty("allowed").GetBoolean());
        (await c.Vendor.PutAsync("/api/privacy/consents/ai-review")).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.NoContent, (await c.Bu.PostAsync($"/api/applications/{c.Key}/ai/AI-02")).StatusCode);
        var values = (await WaitAsync(c, "AI-02")).GetProperty("values").EnumerateArray().ToDictionary(v => v.GetProperty("field").GetString()!, v => v.GetProperty("value").GetString()!);
        Assert.Contains("8 years", values["summary"], StringComparison.Ordinal);
        Assert.Contains("Languages", values["summary"], StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.NoContent, (await c.Bu.PostAsync($"/api/applications/{c.Key}/ai/AI-03")).StatusCode);
        Assert.Contains("Alt-text writing", (await WaitAsync(c, "AI-03")).GetRawText(), StringComparison.Ordinal);
        Assert.Equal("not-found", await Browser.CodeAsync(await c.Bu.PostAsync($"/api/applications/{c.Key}/ai/AI-05")));
        Assert.Equal("no-text", await Browser.CodeAsync(await c.Bu.PostAsync($"/api/applications/{c.Key}/ai/AI-04")));

        // The name and contact details never leave.
        await using var scope = app.Services.CreateAsyncScope();
        var details = scope.ServiceProvider.GetRequiredService<IVendorDetails>();
        var vendorId = (Guid)(await SqlFixture.QueryAsync(app.Sql.Data, $"SELECT VendorId FROM [onboarding].[Application] WHERE RecordKey='{c.Key}'"))[0][0]!;
        var sent = await details.ProfessionalAsync(vendorId, CancellationToken.None);
        Assert.DoesNotContain("Asha", sent, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("@", sent, StringComparison.Ordinal);
        Assert.DoesNotContain("7946", sent, StringComparison.Ordinal);
        Assert.Equal("[removed] and Ashanti [removed].", await details.WithoutIdentityAsync(vendorId, "asha and Ashanti ASHA.", CancellationToken.None));

        // The state of the application is untouched, and taking the permission back stops new questions.
        Assert.Equal("AssessmentAssigned", (await DetailAsync(c.Bu, c.Key)).GetProperty("state").GetString());
        Assert.Equal(HttpStatusCode.NoContent, (await c.Bu.PutAsync($"/api/applications/{c.Key}/ai/AI-02", new { useful = true })).StatusCode);
        (await c.Vendor.DeleteAsync("/api/privacy/consents/ai-review")).EnsureSuccessStatusCode();
        Assert.Equal("ai-not-allowed", await Browser.CodeAsync(await c.Bu.PostAsync($"/api/applications/{c.Key}/ai/AI-02")));
    }

    [Fact]
    public async Task Suggested_ratings_are_only_suggestions_and_the_difference_is_recorded()
    {
        var c = await CaseAsync("ATW");
        (await c.Vendor.PutAsync("/api/privacy/consents/ai-review")).EnsureSuccessStatusCode();
        await SendAsync(c, "First line changed\nSecond line changed\nThird line changed");
        Assert.Equal(HttpStatusCode.NoContent, (await c.Bu.PostAsync($"/api/applications/{c.Key}/ai/AI-04")).StatusCode);
        var ai = await WaitAsync(c, "AI-04");
        var ratings = ai.GetProperty("ratings").EnumerateObject().ToDictionary(p => p.Name, p => p.Value.GetInt32());
        Assert.Equal(3, ratings.Count);
        Assert.All(ratings.Values, r => Assert.Equal(4, r));
        Assert.Equal(0, (await DetailAsync(c.Bu, c.Key)).GetProperty("assessment").GetProperty("ratings").GetArrayLength());
        ratings["ATW.2"] = 2;
        Assert.Null(await CodeAsync(c.Bu, c.Key, new { action = "bu-pass", ratings }));
        var log = Assert.Single(await SqlFixture.QueryAsync(app.Sql.Data, $"SELECT s.State, s.ChangedFields, r.FieldsSent FROM [assistant].[Suggestion] s JOIN [assistant].[AgentRun] r ON r.Id=s.AgentRunId JOIN [onboarding].[Application] a ON a.Id=r.RecordId WHERE a.RecordKey='{c.Key}' AND r.PurposeCode='AI-04'"));
        Assert.Equal("Changed", log[0]);
        Assert.Equal("ATW.2", log[1]);
        Assert.DoesNotContain("name", (string)log[2]!, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Other_readers_see_results_by_the_table_and_cannot_use_AI()
    {
        var c = await CaseAsync("GR");
        await SendAsync(c);
        Assert.Null(await CodeAsync(c.Bu, c.Key, new { action = "bu-pass", remarks = "Fine" }));
        var (ceo, _, _) = await app.StaffAsync("CEO");
        var (manager, _, _) = await app.StaffAsync("Manager", c.Unit);
        var seen = (await DetailAsync(ceo, c.Key)).GetProperty("assessment");
        Assert.Equal(JsonValueKind.Null, seen.GetProperty("result").ValueKind);
        Assert.Equal(0, seen.GetProperty("files").GetArrayLength());
        Assert.Equal(HttpStatusCode.NotFound, (await ceo.GetAsync($"/api/applications/{c.Key}/files/test-result")).StatusCode);
        Assert.Equal("pass", (await DetailAsync(manager, c.Key)).GetProperty("assessment").GetProperty("result").GetString());
        Assert.Equal(HttpStatusCode.OK, (await manager.GetAsync($"/api/applications/{c.Key}/files/test-result")).StatusCode);
        Assert.Equal(JsonValueKind.Null, (await DetailAsync(manager, c.Key)).GetProperty("ai").ValueKind);
        Assert.Equal("not-allowed", await Browser.CodeAsync(await manager.PostAsync($"/api/applications/{c.Key}/ai/AI-02")));
    }

    private static async Task<List<JsonElement>> MineAsync(Browser b) => [.. (await Browser.JsonAsync(await b.GetAsync("/api/assessments"))).EnumerateArray()];

    private static async Task<JsonElement> DetailAsync(Browser b, string key) => await Browser.JsonAsync(await b.GetAsync("/api/applications/" + key));

    private static async Task<string?> CodeAsync(Browser b, string key, object decision)
    {
        var body = JsonSerializer.SerializeToNode(decision)!.AsObject();
        body["version"] = (await DetailAsync(b, key)).GetProperty("version").GetString();
        var answer = await b.PostAsync($"/api/applications/{key}/decision", body);
        return answer.StatusCode == HttpStatusCode.NoContent ? null : await Browser.CodeAsync(answer);
    }

    private static Task<HttpResponseMessage> AddTestAsync(Browser b, Guid unit, string service, string name) =>
        b.PutAsync($"/api/tests?name={Uri.EscapeDataString(name)}&service={service}&unit={unit}", Word(TestLines), "test.docx");

    private static async Task<Guid> TestAsync(Browser b, Guid unit, string service)
    {
        var name = "Test " + Guid.NewGuid().ToString("N");
        (await AddTestAsync(b, unit, service, name)).EnsureSuccessStatusCode();
        return (await Browser.JsonAsync(await b.GetAsync("/api/tests"))).GetProperty("tests").EnumerateArray().Single(t => t.GetProperty("name").GetString() == name).GetProperty("id").GetGuid();
    }

    private static byte[] Word(string text) => Zip(("[Content_Types].xml", "<Types/>"), ("word/document.xml", $"<w:document xmlns:w=\"http://schemas.openxmlformats.org/wordprocessingml/2006/main\"><w:body>{string.Concat(text.Split('\n').Select(l => $"<w:p><w:r><w:t>{l}</w:t></w:r></w:p>"))}</w:body></w:document>"));

    private static byte[] Sheet(params string[] cells) => Zip(
        ("[Content_Types].xml", "<Types/>"),
        ("xl/workbook.xml", "<workbook/>"),
        ("xl/sharedStrings.xml", $"<sst xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\">{string.Concat(cells.Select(c => $"<si><t>{c}</t></si>"))}</sst>"),
        ("xl/worksheets/sheet1.xml", $"<worksheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\"><sheetData><row>{string.Concat(cells.Select((_, i) => $"<c t=\"s\"><v>{i}</v></c>"))}</row></sheetData></worksheet>"));

    private static byte[] Zip(params (string Name, string Content)[] parts)
    {
        using var stream = new MemoryStream();
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, true))
        {
            foreach (var (name, content) in parts)
            {
                using var writer = new StreamWriter(zip.CreateEntry(name).Open());
                writer.Write(content);
            }
        }

        return stream.ToArray();
    }

    [Fact]
    public void The_text_of_a_sheet_is_read_row_by_row() =>
        Assert.Equal("Wrong word\tRight word\t\n", new Vms.Documents.Application.SheetText().Read(Sheet("Wrong word", "Right word"), 1000));

    private DateOnly Day(int days) => DateOnly.FromDateTime(app.Clock.GetUtcNow().UtcDateTime).AddDays(days);

    /// <summary>The worker of the application may be the one that sends, so this waits a little.</summary>
    private async Task MailAsync(string to, string text)
    {
        for (var i = 0; i < 50 && !app.Mails(to).Any(m => m.Contains(text, StringComparison.Ordinal)); i++)
        {
            await Task.Delay(100, TestContext.Current.CancellationToken);
        }

        Assert.Single(app.Mails(to), m => m.Contains(text, StringComparison.Ordinal));
    }

    private async Task RemindAsync()
    {
        await using var scope = app.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<Reminders>().SendDueAsync(CancellationToken.None);
    }

    private async Task<JsonElement> WaitAsync(Case c, string purpose)
    {
        for (var i = 0; i < 100; i++)
        {
            app.Clock.Advance(TimeSpan.FromMilliseconds(500));
            await Task.Delay(100, TestContext.Current.CancellationToken);
            var item = (await DetailAsync(c.Bu, c.Key)).GetProperty("ai").GetProperty("items").EnumerateArray().Single(x => x.GetProperty("purpose").GetString() == purpose);
            if (item.GetProperty("state").GetString() != "Requested")
            {
                Assert.Equal("Ready", item.GetProperty("state").GetString());
                return item;
            }
        }

        throw new InvalidOperationException("The agent did not answer.");
    }

    private static async Task<Guid> SendAsync(Case c, string text = "First line changed")
    {
        var id = Assert.Single(await MineAsync(c.Vendor)).GetProperty("id").GetGuid();
        (await c.Vendor.PutAsync($"/api/assessments/{id}/result", Word(text), "result.docx")).EnsureSuccessStatusCode();
        (await c.Vendor.PostAsync($"/api/assessments/{id}/send")).EnsureSuccessStatusCode();
        return id;
    }

    /// <summary>An application in BU review of this unit.</summary>
    private async Task<(string Key, Browser Vendor, string Email, string Name)> ReviewAsync(Guid unit, string service, string? summary = null)
    {
        var (hr, _, _) = await app.StaffAsync("HrTeam");
        var name = "Vendor" + Guid.NewGuid().ToString("N")[..12];
        var (email, password) = await app.NewAccountAsync(country: "GB");
        var b = await app.SignedInAsync(email, password);
        var fields = new Dictionary<string, string>
        {
            ["firstName"] = "Asha", ["lastName"] = name, ["adult"] = "yes", ["mobile"] = "+44 20 7946 0000", ["street"] = "1 Sample Street", ["pinCode"] = "N1", ["experienceYears"] = "8",
            ["services"] = service, ["platforms"] = "Word", ["specializations"] = "Science", ["workType"] = "PART", ["languages"] = "English", ["summary"] = summary ?? string.Empty,
        };
        (await b.PutAsync("/api/registration/fields", new { fields = fields.Select(f => new { name = f.Key, value = f.Value }) })).EnsureSuccessStatusCode();
        (await b.PutAsync("/api/registration/answers", new { answers = Enumerable.Range(1, 5).ToDictionary(i => $"SI0{i}", _ => "yes") })).EnsureSuccessStatusCode();
        (await b.PostAsync("/api/registration/submit", new { declared = true })).EnsureSuccessStatusCode();
        (await b.PostAsync("/api/onboarding/nda", new { way = "typed", name = "Asha Sample", agree = true })).EnsureSuccessStatusCode();
        var key = (await Browser.JsonAsync(await hr.PostAsync("/api/applications/search", new { text = name }))).GetProperty("applications")[0].GetProperty("key").GetString()!;
        Assert.Null(await CodeAsync(hr, key, new { action = "hr-pass", unitId = unit }));
        return (key, b, email, name);
    }

    /// <summary>An application whose test was assigned.</summary>
    private async Task<Case> CaseAsync(string service, string? summary = null)
    {
        var unit = await app.UnitAsync();
        var (bu, _, buEmail) = await app.StaffAsync("BuHead", unit);
        var test = await TestAsync(bu, unit, service);
        var (key, vendor, email, _) = await ReviewAsync(unit, service, summary);
        Assert.Null(await CodeAsync(bu, key, new { action = "bu-assess", dueOn = Day(7), testFileId = test }));
        return new Case(unit, bu, buEmail, key, vendor, email);
    }

    private sealed record Case(Guid Unit, Browser Bu, string BuEmail, string Key, Browser Vendor, string Email);
}
