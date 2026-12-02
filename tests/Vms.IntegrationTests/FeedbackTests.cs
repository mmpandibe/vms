using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using Xunit;

namespace Vms.IntegrationTests;

/// <summary>Feedback between the Project Manager and the vendor.</summary>
public sealed class FeedbackTests(ApiFixture app) : IClassFixture<ApiFixture>
{
    private static int articles;

    [Fact]
    public async Task Feedback_goes_back_and_forth_until_the_Project_Manager_closes_it()
    {
        var c = await CaseAsync();
        var (job, article) = await JobAsync(c, false);
        Assert.Equal("feedback-early", await Browser.CodeAsync(await OpenAsync(c.Pm, job)));
        await SendAsync(c, job, article);
        Assert.True((await OfJobAsync(c.Pm, job)).GetProperty("mayOpen").GetBoolean());
        Assert.Equal("choose", await Browser.CodeAsync(await OpenAsync(c.Pm, job, type: "X")));
        Assert.Equal("feedback-text", await Browser.CodeAsync(await OpenAsync(c.Pm, job, " a ")));
        Assert.Equal("feedback-text", await Browser.CodeAsync(await OpenAsync(c.Pm, job, new string('x', 4001))));
        var key = (await Browser.JsonAsync(await OpenAsync(c.Pm, job, "Two images are missing."))).GetProperty("key").GetString()!;
        Assert.StartsWith("FBK-", key, StringComparison.Ordinal);
        Assert.Equal("feedback-open", await Browser.CodeAsync(await OpenAsync(c.Pm, job)));
        var mail = app.Mail(c.VendorEmail)!;
        Assert.Contains("/my-feedback/" + key, mail, StringComparison.Ordinal);
        Assert.DoesNotContain("images", mail, StringComparison.Ordinal);

        // The vendor reads and replies, but cannot close or change it.
        Assert.Equal(key, Assert.Single((await Browser.JsonAsync(await c.Vendor.GetAsync("/api/my-feedback"))).EnumerateArray()).GetProperty("key").GetString());
        var mine = await MineAsync(c.Vendor, key);
        Assert.Equal("Two images are missing.", mine.GetProperty("messages")[0].GetProperty("text").GetString());
        Assert.Equal(HttpStatusCode.Forbidden, (await c.Vendor.GetAsync("/api/feedback/" + key)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await c.Vendor.PostAsync($"/api/feedback/{key}/close", new { version = Version(mine) })).StatusCode);
        Assert.Equal("changed-elsewhere", await CodeAsync(c.Vendor, $"/api/my-feedback/{key}/messages", new { text = "I will send them.", version = "AAAA" }));
        Assert.Null(await CodeAsync(c.Vendor, $"/api/my-feedback/{key}/messages", new { text = "I will send them.", version = Version(mine) }));
        Assert.Contains("/feedback/" + key, app.Mail(c.PmEmail), StringComparison.Ordinal);
        Assert.Contains("Reply to feedback", app.Mail(c.PmEmail), StringComparison.Ordinal);
        var view = await ViewAsync(c.Pm, key);
        Assert.Equal("WaitingForPm", view.GetProperty("state").GetString());
        Assert.Equal([false, true], view.GetProperty("messages").EnumerateArray().Select(m => m.GetProperty("isVendor").GetBoolean()));
        Assert.Null(await CodeAsync(c.Pm, $"/api/feedback/{key}/messages", new { text = "Thank you.", version = Version(view) }));
        view = await ViewAsync(c.Pm, key);
        Assert.Equal("WaitingForVendor", view.GetProperty("state").GetString());
        Assert.Equal("CUST", (await TypeAsync(c, key, "CUST", view)).GetProperty("type").GetString());
        view = await ViewAsync(c.Pm, key);
        Assert.Null(await CodeAsync(c.Pm, $"/api/feedback/{key}/close", new { version = Version(view) }));

        // Closed stays closed. New feedback starts a new one.
        view = await ViewAsync(c.Pm, key);
        Assert.False(view.GetProperty("mayWrite").GetBoolean());
        Assert.Equal("changed-elsewhere", await CodeAsync(c.Pm, $"/api/feedback/{key}/messages", new { text = "One more.", version = Version(view) }));
        Assert.Equal("changed-elsewhere", await CodeAsync(c.Vendor, $"/api/my-feedback/{key}/messages", new { text = "One more.", version = Version(view) }));
        Assert.False((await MineAsync(c.Vendor, key)).GetProperty("mayWrite").GetBoolean());
        Assert.Equal(HttpStatusCode.OK, (await OpenAsync(c.Pm, job, "Better now.", "POS")).StatusCode);
        Assert.Equal(2, (await OfJobAsync(c.Pm, job)).GetProperty("threads").GetArrayLength());
        Assert.All(await SqlFixture.QueryAsync(app.Sql.Data, "SELECT BodyEnc FROM [feedback].[Message]"), r => Assert.Equal(-1, ((byte[])r[0]!).AsSpan().IndexOf("images"u8)));
        Assert.Equal(5, (await SqlFixture.QueryAsync(app.Sql.Data, $"SELECT 1 FROM [audit].[Entry] a JOIN [feedback].[Thread] t ON a.RecordId=t.Id WHERE t.RecordKey='{key}' AND a.ActionCode IN ('feedback.open','feedback.reply','feedback.write','feedback.type','feedback.close')")).Count);
    }

    [Fact]
    public async Task People_see_only_the_feedback_of_their_jobs()
    {
        var c = await CaseAsync();
        var (job, article) = await JobAsync(c, true);
        Assert.NotEmpty(article);
        var key = (await Browser.JsonAsync(await OpenAsync(c.Bu, job, "Good work.", "POS"))).GetProperty("key").GetString()!;
        foreach (var role in new List<string> { "CEO", "Manager", "TeamLeader" })
        {
            var (reader, _, _) = await app.StaffAsync(role, c.Unit);
            var seen = await ViewAsync(reader, key);
            Assert.False(seen.GetProperty("mayWrite").GetBoolean());
            Assert.Equal(1, (await SearchAsync(reader, "WaitingForVendor")).GetProperty("threads").EnumerateArray().Count(t => t.GetProperty("key").GetString() == key));
            Assert.Equal(HttpStatusCode.Forbidden, (await reader.PostAsync($"/api/feedback/{key}/close", new { version = Version(seen) })).StatusCode);
        }

        // The title belongs to another Project Manager, the unit to another team, the vendor to another person.
        var (colleague, _, _) = await app.StaffAsync("ProjectManager", c.Unit);
        var (elsewhere, _, _) = await app.StaffAsync("BuHead", await app.UnitAsync());
        var (hr, _, _) = await app.StaffAsync("HrTeam");
        foreach (var other in new List<Browser> { colleague, elsewhere })
        {
            Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync("/api/feedback/" + key)).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync("/api/feedback/of-job/" + job)).StatusCode);
            Assert.Equal("not-found", await Browser.CodeAsync(await OpenAsync(other, job)));
            Assert.Equal("not-found", await CodeAsync(other, $"/api/feedback/{key}/close", new { version = "AAAA" }));
            Assert.Equal("not-found", await CodeAsync(other, $"/api/feedback/of-job/{job}/ai", new { text = "Two images are missing." }));
            Assert.Equal(0, (await SearchAsync(other, null)).GetProperty("total").GetInt32());
        }

        Assert.Equal(HttpStatusCode.Forbidden, (await hr.GetAsync("/api/feedback/" + key)).StatusCode);
        var stranger = await CaseAsync();
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.Vendor.GetAsync("/api/my-feedback/" + key)).StatusCode);
        Assert.Equal("not-found", await CodeAsync(stranger.Vendor, $"/api/my-feedback/{key}/messages", new { text = "Mine?", version = "AAAA" }));
        Assert.Empty((await Browser.JsonAsync(await stranger.Vendor.GetAsync("/api/my-feedback"))).EnumerateArray());
    }

    [Fact]
    public async Task Only_one_of_two_answers_at_the_same_time_is_kept()
    {
        var c = await CaseAsync();
        var (job, _) = await JobAsync(c, true);
        var both = await Task.WhenAll(OpenAsync(c.Pm, job), OpenAsync(c.Bu, job));
        Assert.Equal(1, both.Count(b => b.StatusCode == HttpStatusCode.OK));
        var key = (await OfJobAsync(c.Pm, job)).GetProperty("threads")[0].GetProperty("key").GetString()!;
        var version = Version(await ViewAsync(c.Pm, key));
        var codes = await Task.WhenAll(CodeAsync(c.Pm, $"/api/feedback/{key}/close", new { version }), CodeAsync(c.Vendor, $"/api/my-feedback/{key}/messages", new { text = "I reply now.", version }));
        Assert.Single(codes, code => code is null);
        Assert.Single(codes, code => code == "changed-elsewhere");
    }

    [Fact]
    public async Task Sensitive_words_give_a_warning_and_never_go_to_AI()
    {
        var c = await CaseAsync();
        var (job, _) = await JobAsync(c, true);
        const string text = "I know that you were in hospital.";
        Assert.Equal("sensitive", await Browser.CodeAsync(await OpenAsync(c.Pm, job, text)));
        await c.Vendor.PutAsync("/api/privacy/consents/ai-work");
        Assert.Equal("sensitive-ai", await CodeAsync(c.Pm, $"/api/feedback/of-job/{job}/ai", new { text }));
        Assert.Empty(await SqlFixture.QueryAsync(app.Sql.Data, $"SELECT 1 FROM [assistant].[AgentRun] r JOIN [work].[Job] j ON j.Id=r.RecordId WHERE j.RecordKey='{job}'"));
        Assert.Equal(HttpStatusCode.OK, (await OpenAsync(c.Pm, job, text, "SUBJ", true)).StatusCode);
    }

    [Fact]
    public async Task Ai_suggests_only_with_permission_and_without_names()
    {
        var c = await CaseAsync();
        var (job, _) = await JobAsync(c, true);
        var ask = $"/api/feedback/of-job/{job}/ai";
        var draft = new { text = "Dear " + c.VendorName + ", two   images are missing. Call +44 20 7946 0000." };
        Assert.Equal("ai-not-allowed", await CodeAsync(c.Pm, ask, draft));
        await c.Vendor.PutAsync("/api/privacy/consents/ai-review");
        Assert.Equal("ai-not-allowed", await CodeAsync(c.Pm, ask, draft));
        await c.Vendor.PutAsync("/api/privacy/consents/ai-work");
        Assert.Null(await CodeAsync(c.Pm, ask, draft));
        JsonElement ai = default;
        for (var i = 0; i < 100; i++)
        {
            app.Clock.Advance(TimeSpan.FromMilliseconds(500));
            await Task.Delay(100, TestContext.Current.CancellationToken);
            ai = await Browser.JsonAsync(await c.Pm.GetAsync(ask));
            if (ai.GetProperty("state").GetString() != "Requested")
            {
                break;
            }
        }

        Assert.Equal("Ready", ai.GetProperty("state").GetString());
        Assert.Equal("NEG", ai.GetProperty("type").GetString());
        Assert.Equal("Completeness", ai.GetProperty("theme").GetString());
        var wording = ai.GetProperty("draft").GetString()!;
        Assert.Contains("two images are missing", wording, StringComparison.Ordinal);
        Assert.DoesNotContain(c.VendorName, wording, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("7946", wording, StringComparison.Ordinal);

        // Nothing is saved or sent before a person does it.
        Assert.Equal(0, (await OfJobAsync(c.Pm, job)).GetProperty("threads").GetArrayLength());
        Assert.Equal(HttpStatusCode.NoContent, (await c.Pm.PutAsync(ask, new { useful = true })).StatusCode);
        Assert.Equal("not-found", await Browser.CodeAsync(await c.Pm.PutAsync(ask, new { useful = true })));
        var log = Assert.Single(await SqlFixture.QueryAsync(app.Sql.Data, $"SELECT s.State, r.FieldsSent FROM [assistant].[Suggestion] s JOIN [assistant].[AgentRun] r ON r.Id=s.AgentRunId JOIN [work].[Job] j ON j.Id=r.RecordId WHERE j.RecordKey='{job}'"));
        Assert.Equal("Accepted", log[0]);
        Assert.Equal("text,service", log[1]);
    }

    private static string? Version(JsonElement view) => view.GetProperty("version").GetString();

    private static async Task<JsonElement> ViewAsync(Browser b, string key) => await Browser.JsonAsync(await b.GetAsync("/api/feedback/" + key));

    private static async Task<JsonElement> MineAsync(Browser b, string key) => await Browser.JsonAsync(await b.GetAsync("/api/my-feedback/" + key));

    private static async Task<JsonElement> OfJobAsync(Browser b, string job) => await Browser.JsonAsync(await b.GetAsync("/api/feedback/of-job/" + job));

    private static async Task<JsonElement> SearchAsync(Browser b, string? state) => await Browser.JsonAsync(await b.PostAsync("/api/feedback/search", new { state }));

    private static Task<HttpResponseMessage> OpenAsync(Browser b, string job, string text = "Please check it.", string type = "NEG", bool sure = false) => b.PostAsync("/api/feedback/of-job/" + job, new { type, text, sure });

    private static async Task<string?> CodeAsync(Browser b, string path, object body)
    {
        var answer = await b.PostAsync(path, body);
        return answer.StatusCode == HttpStatusCode.NoContent ? null : await Browser.CodeAsync(answer);
    }

    private static async Task<JsonElement> TypeAsync(Case c, string key, string type, JsonElement view)
    {
        Assert.Equal(HttpStatusCode.NoContent, (await c.Pm.PutAsync($"/api/feedback/{key}/type", new { type, version = Version(view) })).StatusCode);
        return await ViewAsync(c.Pm, key);
    }

    private static async Task SendAsync(Case c, string key, string article)
    {
        Assert.Equal(HttpStatusCode.NoContent, (await c.Vendor.PutAsync($"/api/assignments/{key}/result", Encoding.ASCII.GetBytes("%PDF-1.7 result"), article + ".pdf")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await c.Vendor.PostAsync($"/api/assignments/{key}/send", new { amount = 5 })).StatusCode);
    }

    private async Task<(string Key, string Article)> JobAsync(Case c, bool sent)
    {
        var article = "FBA-" + Interlocked.Increment(ref articles).ToString(CultureInfo.InvariantCulture);
        var due = DateOnly.FromDateTime(app.Clock.GetUtcNow().UtcDateTime).AddDays(30);
        var answer = await c.Pm.PutAsync(string.Create(CultureInfo.InvariantCulture, $"/api/jobs?title={c.Title}&service=GR&article={article}&units=5&unit=IMAGE&due={due:yyyy-MM-dd}&priority=Medium"), Encoding.ASCII.GetBytes("%PDF-1.7 in"), "in.pdf");
        Assert.Equal(HttpStatusCode.OK, answer.StatusCode);
        var key = (await Browser.JsonAsync(answer)).GetProperty("key").GetString()!;
        if (sent)
        {
            await SendAsync(c, key, article);
        }

        return (key, article);
    }

    private async Task<Case> CaseAsync()
    {
        var unit = await app.UnitAsync();
        var (bu, _, _) = await app.StaffAsync("BuHead", unit);
        var (pm, pmId, pmEmail) = await app.StaffAsync("ProjectManager", unit);
        var customer = (await Browser.JsonAsync(await bu.PostAsync("/api/customers", new { code = "C-" + Guid.NewGuid().ToString("N")[..12], name = "Sample Press", unitId = unit }))).GetProperty("id").GetGuid();
        var title = (await Browser.JsonAsync(await bu.PostAsync($"/api/customers/{customer}/titles", new { activity = "JOURNAL", code = "T-1", name = "Sample Journal", complexity = 2, pm = pmId, isActive = true, cycle = "MONTH", alertDays = 1 }))).GetProperty("id").GetGuid();
        var v = await app.RosterVendorAsync(bu, unit, perDay: 500);
        Assert.Equal(HttpStatusCode.NoContent, (await bu.PostAsync($"/api/customers/{customer}/vendors", new { vendorId = v.VendorId, service = "GR" })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await pm.PutAsync($"/api/titles/{title}/rules/GR", new { mode = "auto", pool = "dedicated", method = "primary-secondary", qc = "none", vendors = new List<Guid> { v.VendorId }, version = 0 })).StatusCode);
        return new Case(bu, pm, pmEmail, unit, title, v.Vendor, v.Email, v.Name);
    }

    private sealed record Case(Browser Bu, Browser Pm, string PmEmail, Guid Unit, Guid Title, Browser Vendor, string VendorEmail, string VendorName);
}
