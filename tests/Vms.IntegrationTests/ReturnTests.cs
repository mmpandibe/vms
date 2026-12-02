using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Vms.Notifications.Application;
using Xunit;

namespace Vms.IntegrationTests;

/// <summary>Results, quality check, threshold, rejection and withdrawal.</summary>
public sealed class ReturnTests(ApiFixture app) : IClassFixture<ApiFixture>
{
    private static int articles;

    [Fact]
    public async Task A_result_is_checked_replaced_and_sent()
    {
        var c = await CaseAsync(1);
        Assert.Equal(HttpStatusCode.NoContent, (await c.Bu.PutAsync($"/api/customers/{c.Customer}/upload-rules/GR", new { pattern = "{code}_art*", types = new List<string> { "pdf", "png" }, maxMegabytes = 1 })).StatusCode);
        var (key, article) = await JobAsync(c);
        var v = c.Vendors[0].Vendor;
        Assert.Equal("result-name", await ResultAsync(v, key, "other_art.pdf"));
        Assert.Equal("result-name", await ResultAsync(v, key, article + ".pdf"));
        Assert.Equal("result-type", await ResultAsync(v, key, article + "_art.docx"));
        Assert.Equal("job-file-type", await ResultAsync(v, key, article + "_art.pdf", "no pdf"));
        Assert.Equal("job-file-size", await ResultAsync(v, key, article + "_art.pdf", "%PDF-" + new string('x', 1024 * 1024)));
        Assert.Equal("no-result", await SendAsync(v, key, 5));
        Assert.Null(await ResultAsync(v, key, article + "_art.pdf"));
        Assert.Null(await ResultAsync(v, key, article.ToUpperInvariant() + "_ART.pdf", "%PDF-1.7 newer"));
        Assert.Null(await ResultAsync(v, key, article + "_art 2.pdf"));
        var mine = Assert.Single((await MineAsync(v)).EnumerateArray());
        Assert.Equal("InProgress", mine.GetProperty("state").GetString());
        var results = mine.GetProperty("results").EnumerateArray().ToList();
        Assert.Equal(2, results.Count);
        var second = results.Single(r => r.GetProperty("name").GetString()!.Contains("_art 2", StringComparison.Ordinal)).GetProperty("id").GetGuid();
        var first = results.Single(r => r.GetProperty("id").GetGuid() != second).GetProperty("id").GetGuid();

        // Staff see nothing before it is sent.
        Assert.Equal(HttpStatusCode.NotFound, (await c.Pm.GetAsync($"/api/jobs/{key}/files/{first}")).StatusCode);
        Assert.Equal(JsonValueKind.Null, (await DetailAsync(c.Pm, key)).GetProperty("result").ValueKind);
        Assert.Equal(HttpStatusCode.NoContent, (await v.DeleteAsync($"/api/assignments/{key}/result/{second}")).StatusCode);
        Assert.Equal("units", await SendAsync(v, key, 0));
        Assert.Null(await SendAsync(v, key, 5));
        Assert.Contains("has been submitted by you", app.Mail(c.Vendors[0].Email), StringComparison.Ordinal);
        Assert.Equal("not-found", await SendAsync(v, key, 5));
        Assert.Equal("not-found", await ResultAsync(v, key, article + "_art.pdf"));
        var detail = await DetailAsync(c.Pm, key);
        Assert.Equal("Completed", detail.GetProperty("state").GetString());
        Assert.Equal(5, detail.GetProperty("result").GetProperty("unitsFinal").GetDecimal());
        Assert.Equal(HttpStatusCode.OK, (await c.Pm.GetAsync($"/api/jobs/{key}/files/{first}")).StatusCode);
        Assert.Equal(2, (await SqlFixture.QueryAsync(app.Sql.Data, $"SELECT 1 FROM [documents].[Document] d JOIN [work].[Job] j ON j.Id=d.OwnerRecordId WHERE j.RecordKey='{key}'")).Count);
    }

    [Fact]
    public async Task The_quality_check_returns_a_result_until_it_is_good()
    {
        var c = await CaseAsync(1);
        await RuleAsync(c, "all", null);
        var (key, article) = await JobAsync(c);
        var v = c.Vendors[0].Vendor;
        var (leader, _, _) = await app.StaffAsync("TeamLeader", c.Unit);
        var (colleague, _, _) = await app.StaffAsync("ProjectManager", c.Unit);
        var (elsewhere, _, _) = await app.StaffAsync("Manager", await app.UnitAsync());
        Assert.Null(await ResultAsync(v, key, article + ".pdf"));
        Assert.Null(await SendAsync(v, key, 5));
        Assert.Equal("InQc", (await DetailAsync(leader, key)).GetProperty("state").GetString());
        Assert.Equal("not-found", await CheckAsync(colleague, key, true));
        Assert.Equal("not-found", await CheckAsync(elsewhere, key, true));
        Assert.Equal("reason", await CheckAsync(leader, key, false));
        Assert.Equal("due-day", await CheckAsync(leader, key, false, "Two images are missing.", Today().AddDays(-1)));
        Assert.Equal("changed-elsewhere", await Browser.CodeAsync(await leader.PostAsync($"/api/jobs/{key}/check", new { pass = true, version = "AAAA" })));
        Assert.Null(await CheckAsync(leader, key, false, "Two images are missing.", Today().AddDays(21)));
        Assert.Equal("job-state", await CheckAsync(leader, key, true));
        Assert.Contains("points to correct", app.Mail(c.Vendors[0].Email), StringComparison.Ordinal);
        Assert.DoesNotContain("Two images", app.Mail(c.Vendors[0].Email), StringComparison.Ordinal);
        var mine = Assert.Single((await MineAsync(v)).EnumerateArray());
        Assert.Equal("Returned", mine.GetProperty("state").GetString());
        Assert.Equal("Two images are missing.", mine.GetProperty("remark").GetString());
        Assert.False(mine.GetProperty("mayReject").GetBoolean());
        Assert.Equal("not-found", await RejectAsync(v, key, "Too much work"));
        Assert.Equal("no-result", await SendAsync(v, key, 5));
        Assert.Null(await ResultAsync(v, key, article + ".pdf", "%PDF-1.7 better"));

        // A new version is always checked.
        await RuleAsync(c, "none", null, 2);
        Assert.Null(await SendAsync(v, key, 6));
        Assert.Equal("InQc", (await DetailAsync(leader, key)).GetProperty("state").GetString());
        Assert.Null(await CheckAsync(leader, key, true));
        var result = (await DetailAsync(c.Pm, key)).GetProperty("result");
        Assert.Equal(2, result.GetProperty("rounds").GetArrayLength());
        Assert.Equal(6, result.GetProperty("unitsFinal").GetDecimal());
        Assert.Equal([true, false], result.GetProperty("rounds").EnumerateArray().Select(r => r.GetProperty("check").GetProperty("passed").GetBoolean()));
        Assert.All(await SqlFixture.QueryAsync(app.Sql.Data, "SELECT RemarkEnc FROM [work].[QcCheck] WHERE RemarkEnc IS NOT NULL"), r => Assert.Equal(-1, ((byte[])r[0]!).AsSpan().IndexOf("images"u8)));
    }

    [Fact]
    public async Task Every_Xth_and_random_files_are_drawn()
    {
        var c = await CaseAsync(1);
        await RuleAsync(c, "every", 3);
        var states = new List<string?>();
        for (var i = 0; i < 6; i++)
        {
            var (key, article) = await JobAsync(c, 1);
            await ResultAsync(c.Vendors[0].Vendor, key, article + ".pdf");
            await SendAsync(c.Vendors[0].Vendor, key, 1);
            states.Add((await DetailAsync(c.Pm, key)).GetProperty("state").GetString());
        }

        Assert.Equal(["Completed", "Completed", "InQc", "Completed", "Completed", "InQc"], states);
        await RuleAsync(c, "random", 2, 2);
        var drawn = 0;
        for (var i = 0; i < 12; i++)
        {
            var (key, article) = await JobAsync(c, 1);
            await ResultAsync(c.Vendors[0].Vendor, key, article + ".pdf");
            await SendAsync(c.Vendors[0].Vendor, key, 1);
            drawn += (await DetailAsync(c.Pm, key)).GetProperty("state").GetString() == "InQc" ? 1 : 0;
        }

        // One of two on average. All or none of twelve would be an error with near certainty.
        Assert.InRange(drawn, 1, 11);
    }

    [Theory]
    [InlineData(true, 120)]
    [InlineData(false, 100)]
    public async Task Above_the_threshold_the_Project_Manager_decides(bool approve, int counted)
    {
        var c = await CaseAsync(1, threshold: ("IMAGE", 100));
        await RuleAsync(c, "all", null);
        var (key, article) = await JobAsync(c, 90);
        var v = c.Vendors[0].Vendor;
        await ResultAsync(v, key, article + ".pdf");
        Assert.Equal("threshold-reason", await SendAsync(v, key, 120));
        Assert.Null(await SendAsync(v, key, 120, "The author added twenty images."));
        Assert.Contains("The author added twenty images.", app.Mails(c.PmEmail).Single(m => m.Contains("Threshold Value Exceeded", StringComparison.Ordinal)), StringComparison.Ordinal);
        var (manager, _, _) = await app.StaffAsync("Manager", c.Unit);
        Assert.Equal(HttpStatusCode.Forbidden, (await manager.PostAsync($"/api/jobs/{key}/threshold", new { approve = true })).StatusCode);
        Assert.Null(await CheckAsync(manager, key, true));
        var detail = await DetailAsync(c.Pm, key);
        Assert.Equal("ThresholdHold", detail.GetProperty("state").GetString());
        Assert.Equal(JsonValueKind.Null, detail.GetProperty("result").GetProperty("unitsFinal").ValueKind);
        Assert.Equal("changed-elsewhere", await Browser.CodeAsync(await c.Pm.PostAsync($"/api/jobs/{key}/threshold", new { approve = true, version = "AAAA" })));
        Assert.Equal("reason", await DecideAsync(c.Pm, key, false));
        Assert.Null(await DecideAsync(c.Pm, key, approve, "Checked with the customer."));
        Assert.Equal("job-state", await DecideAsync(c.Pm, key, true, "Again"));
        detail = await DetailAsync(c.Pm, key);
        Assert.Equal("Completed", detail.GetProperty("state").GetString());
        Assert.Equal(counted, detail.GetProperty("result").GetProperty("unitsFinal").GetDecimal());
        Assert.Contains("Threshold decision", app.Mail(c.Vendors[0].Email), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_threshold_in_another_unit_is_asked_for_and_an_approval_stays_good()
    {
        var c = await CaseAsync(1, threshold: ("WORD", 1000));
        await RuleAsync(c, "all", null);
        var (key, article) = await JobAsync(c, 10);
        var v = c.Vendors[0].Vendor;
        await ResultAsync(v, key, article + ".pdf");
        Assert.Equal("threshold-amount", await SendAsync(v, key, 10));
        Assert.Null(await SendAsync(v, key, 10, "The text grew.", 1500));
        Assert.Null(await DecideAsync(c.Pm, key, true));
        Assert.Equal("InQc", (await DetailAsync(c.Pm, key)).GetProperty("state").GetString());
        Assert.Null(await CheckAsync(c.Pm, key, false, "Please correct page two."));
        await ResultAsync(v, key, article + ".pdf");
        Assert.Null(await SendAsync(v, key, 10, "As before.", 1400));
        Assert.Null(await CheckAsync(c.Pm, key, true));
        Assert.Equal("Completed", (await DetailAsync(c.Pm, key)).GetProperty("state").GetString());

        // A larger amount than the approved one is asked for again.
        var (other, name) = await JobAsync(c, 10);
        await ResultAsync(v, other, name + ".pdf");
        Assert.Null(await SendAsync(v, other, 10, "The text grew.", 1500));
        Assert.Null(await DecideAsync(c.Pm, other, true));
        Assert.Null(await CheckAsync(c.Pm, other, false, "Please correct page two."));
        await ResultAsync(v, other, name + ".pdf");
        Assert.Null(await SendAsync(v, other, 10, "It grew again.", 1600));
        Assert.Null(await CheckAsync(c.Pm, other, true));
        Assert.Equal("ThresholdHold", (await DetailAsync(c.Pm, other)).GetProperty("state").GetString());
    }

    [Fact]
    public async Task A_rejected_job_goes_to_the_next_vendor_and_never_back()
    {
        var c = await CaseAsync(2, manager: true);
        await RuleAsync(c, "none", null, 1, [c.Vendors[0].VendorId, c.Vendors[1].VendorId]);
        var (key, article) = await JobAsync(c);
        var (one, two) = (c.Vendors[0], c.Vendors[1]);
        await ResultAsync(one.Vendor, key, article + ".pdf");
        var draft = (await MineAsync(one.Vendor))[0].GetProperty("results")[0].GetProperty("id").GetGuid();
        Assert.Equal("reason", await RejectAsync(one.Vendor, key, " "));
        Assert.Equal("not-found", await RejectAsync(two.Vendor, key, "Not mine"));
        Assert.Null(await RejectAsync(one.Vendor, key, "I am not free this week."));
        Assert.Empty((await MineAsync(one.Vendor)).EnumerateArray());
        var mine = Assert.Single((await MineAsync(two.Vendor)).EnumerateArray());
        Assert.Equal(0, mine.GetProperty("results").GetArrayLength());

        // What the first vendor uploaded is gone, for everybody.
        Assert.Equal(HttpStatusCode.NotFound, (await two.Vendor.GetAsync($"/api/assignments/{key}/files/{draft}")).StatusCode);
        Assert.Empty(await SqlFixture.QueryAsync(app.Sql.Data, $"SELECT 1 FROM [work].[JobFile] WHERE Id='{draft}'"));
        Assert.Single(await SqlFixture.QueryAsync(app.Sql.Data, $"SELECT 1 FROM [documents].[Document] d JOIN [work].[Job] j ON j.Id=d.OwnerRecordId WHERE j.RecordKey='{key}'"));
        app.Clock.Advance(TimeSpan.FromSeconds(1));
        Assert.Null(await RejectAsync(two.Vendor, key, "Also not free."));
        var detail = await DetailAsync(c.Pm, key);
        Assert.Equal("NeedsPerson", detail.GetProperty("state").GetString());
        Assert.Equal("rejected", detail.GetProperty("need").GetString());
        Assert.Equal(["rejected", "rejected"], detail.GetProperty("why").GetProperty("candidates").EnumerateArray().Select(x => x.GetProperty("result").GetString()));
        foreach (var email in new[] { c.PmEmail, c.BuEmail, c.ManagerEmail! })
        {
            Assert.Contains("Also not free.", app.Mail(email), StringComparison.Ordinal);
        }

        Assert.Equal("still-full", await Browser.CodeAsync(await c.Pm.PostAsync($"/api/jobs/{key}/retry")));
        Assert.Contains("I am not free this week.", detail.GetProperty("activity").GetRawText(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_job_is_withdrawn_for_somebody_else_or_for_good()
    {
        var c = await CaseAsync(2);
        var (key, article) = await JobAsync(c);
        await ResultAsync(c.Vendors[0].Vendor, key, article + ".pdf");
        Assert.Equal("reason", await WithdrawAsync(c.Pm, key, " ", false));
        Assert.Null(await WithdrawAsync(c.Pm, key, "The customer sent a new file.", false));
        var detail = await DetailAsync(c.Pm, key);
        Assert.Equal("NeedsPerson", detail.GetProperty("state").GetString());
        Assert.Equal("withdrawn", detail.GetProperty("need").GetString());
        Assert.Contains("The customer sent a new file.", app.Mail(c.Vendors[0].Email), StringComparison.Ordinal);
        Assert.Equal("job-state", await WithdrawAsync(c.Pm, key, "Again", false));
        Assert.Equal(HttpStatusCode.NoContent, (await c.Pm.PostAsync($"/api/jobs/{key}/assign", new { vendorId = c.Vendors[1].VendorId, version = detail.GetProperty("version").GetString() })).StatusCode);

        // For good, even while it is being checked.
        await RuleAsync(c, "all", null);
        await ResultAsync(c.Vendors[1].Vendor, key, article + ".pdf");
        Assert.Null(await SendAsync(c.Vendors[1].Vendor, key, 5));
        Assert.Null(await WithdrawAsync(c.Bu, key, "The customer cancelled.", true));
        Assert.Equal("Withdrawn", (await DetailAsync(c.Pm, key)).GetProperty("state").GetString());
        Assert.Equal("job-state", await CheckAsync(c.Pm, key, true));
        Assert.Equal("job-state", await WithdrawAsync(c.Pm, key, "Again", true));
        var (again, _) = await JobAsync(c);
        Assert.NotEqual(key, again);

        // Only the first waits for a person, so only that one is chased.
        var (waits, _) = await JobAsync(c);
        Assert.Null(await WithdrawAsync(c.Pm, waits, "Another vendor fits better.", false));
        var (gone, _) = await JobAsync(c);
        Assert.Null(await WithdrawAsync(c.Pm, gone, "Not needed.", true));
        app.Clock.Advance(TimeSpan.FromDays(5));
        await using (var scope = app.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<Reminders>().SendDueAsync(CancellationToken.None);
        }

        for (var i = 0; i < 50 && !app.Mails(c.BuEmail).Exists(m => m.Contains("Chaser", StringComparison.Ordinal)); i++)
        {
            await Task.Delay(100, TestContext.Current.CancellationToken);
        }

        Assert.Contains(waits, Assert.Single(app.Mails(c.BuEmail), m => m.Contains("Chaser", StringComparison.Ordinal)), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_vendor_who_had_the_job_before_sees_nothing_of_the_next_one()
    {
        var c = await CaseAsync(2);
        await RuleAsync(c, "all", null);
        var (key, article) = await JobAsync(c);
        var (one, two) = (c.Vendors.Single(v => v.Name == c.First), c.Vendors.Single(v => v.Name != c.First));
        await ResultAsync(one.Vendor, key, article + ".pdf");
        Assert.Null(await SendAsync(one.Vendor, key, 5));
        var sent = (await DetailAsync(c.Pm, key)).GetProperty("result").GetProperty("rounds")[0].GetProperty("files")[0].GetProperty("id").GetGuid();
        Assert.Null(await CheckAsync(c.Pm, key, false, "Please correct it."));
        Assert.Equal(HttpStatusCode.OK, (await one.Vendor.GetAsync($"/api/assignments/{key}/files/{sent}")).StatusCode);
        var version = (await DetailAsync(c.Pm, key)).GetProperty("version").GetString();
        Assert.Equal(HttpStatusCode.NoContent, (await c.Pm.PostAsync($"/api/jobs/{key}/assign", new { vendorId = two.VendorId, reason = "The first vendor is ill.", version })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await one.Vendor.GetAsync($"/api/assignments/{key}/files/{sent}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await two.Vendor.GetAsync($"/api/assignments/{key}/files/{sent}")).StatusCode);
        Assert.Equal(JsonValueKind.Null, (await MineAsync(two.Vendor))[0].GetProperty("remark").ValueKind);
        Assert.Equal(HttpStatusCode.OK, (await c.Pm.GetAsync($"/api/jobs/{key}/files/{sent}")).StatusCode);
    }

    [Fact]
    public async Task Sending_at_the_same_time_counts_once()
    {
        var c = await CaseAsync(1);
        var (key, article) = await JobAsync(c);
        await ResultAsync(c.Vendors[0].Vendor, key, article + ".pdf");
        var answers = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => SendAsync(c.Vendors[0].Vendor, key, 5)));
        Assert.Single(answers, a => a is null);
        Assert.Single(await SqlFixture.QueryAsync(app.Sql.Data, $"SELECT 1 FROM [work].[Submission] s JOIN [work].[Job] j ON j.Id=s.JobId WHERE j.RecordKey='{key}'"));
    }

    private static async Task<JsonElement> DetailAsync(Browser b, string key) => await Browser.JsonAsync(await b.GetAsync("/api/jobs/" + key));

    private static async Task<JsonElement> MineAsync(Browser b) => await Browser.JsonAsync(await b.GetAsync("/api/assignments"));

    private static async Task<string?> OfAsync(HttpResponseMessage answer) => answer.StatusCode == HttpStatusCode.NoContent ? null : await Browser.CodeAsync(answer);

    private static async Task<string?> ResultAsync(Browser b, string key, string name, string content = "%PDF-1.7 result") => await OfAsync(await b.PutAsync($"/api/assignments/{key}/result", Encoding.ASCII.GetBytes(content), name));

    private static async Task<string?> SendAsync(Browser b, string key, decimal amount, string? reason = null, decimal? thresholdAmount = null) => await OfAsync(await b.PostAsync($"/api/assignments/{key}/send", new { amount, thresholdAmount, reason }));

    private static async Task<string?> RejectAsync(Browser b, string key, string reason) => await OfAsync(await b.PostAsync($"/api/assignments/{key}/reject", new { reason }));

    private static async Task<string?> VersionAsync(Browser b, string key)
    {
        var detail = await DetailAsync(b, key);
        return detail.TryGetProperty("version", out var v) ? v.GetString() : null;
    }

    private static async Task<string?> CheckAsync(Browser b, string key, bool pass, string? remark = null, DateOnly? dueOn = null)
    {
        var answer = await b.GetAsync("/api/jobs/" + key);
        var version = answer.StatusCode == HttpStatusCode.OK ? (await Browser.JsonAsync(answer)).GetProperty("version").GetString() : null;
        return await OfAsync(await b.PostAsync($"/api/jobs/{key}/check", new { pass, remark, dueOn, version }));
    }

    private static async Task<string?> DecideAsync(Browser b, string key, bool approve, string? remark = null) => await OfAsync(await b.PostAsync($"/api/jobs/{key}/threshold", new { approve, remark, version = await VersionAsync(b, key) }));

    private static async Task<string?> WithdrawAsync(Browser b, string key, string reason, bool permanent) => await OfAsync(await b.PostAsync($"/api/jobs/{key}/withdraw", new { reason, permanent, version = await VersionAsync(b, key) }));

    private static async Task RuleAsync(Case c, string qc, int? every, int version = 1, Guid[]? vendors = null) =>
        Assert.Equal(HttpStatusCode.NoContent, (await c.Pm.PutAsync($"/api/titles/{c.Title}/rules/GR", new { mode = "auto", pool = "dedicated", method = "primary-secondary", qc, qcEvery = every, vendors = vendors ?? [.. c.Vendors.Select(v => v.VendorId)], version })).StatusCode);

    private DateOnly Today() => DateOnly.FromDateTime(app.Clock.GetUtcNow().UtcDateTime.AddHours(5.5));

    /// <summary>A job that the rule gave to a vendor.</summary>
    private async Task<(string Key, string Article)> JobAsync(Case c, decimal units = 5)
    {
        var article = "RET-" + Interlocked.Increment(ref articles).ToString(CultureInfo.InvariantCulture);
        var answer = await c.Pm.PutAsync(string.Create(CultureInfo.InvariantCulture, $"/api/jobs?title={c.Title}&service=GR&article={article}&units={units}&unit=IMAGE&due={Today().AddDays(30):yyyy-MM-dd}&priority=Medium"), Encoding.ASCII.GetBytes("%PDF-1.7 in"), "in.pdf");
        Assert.Equal(HttpStatusCode.OK, answer.StatusCode);
        var job = await Browser.JsonAsync(answer);
        Assert.Equal("Assigned", job.GetProperty("state").GetString());
        return (job.GetProperty("key").GetString()!, article);
    }

    private async Task<Case> CaseAsync(int vendors, (string Unit, decimal Value)? threshold = null, bool manager = false)
    {
        var unit = await app.UnitAsync();
        var (bu, _, buEmail) = await app.StaffAsync("BuHead", unit);
        var (pm, pmId, pmEmail) = await app.StaffAsync("ProjectManager", unit);
        Guid? managerId = null;
        string? managerEmail = null;
        if (manager)
        {
            (_, managerId, managerEmail) = await app.StaffAsync("Manager", unit);
        }

        var customer = (await Browser.JsonAsync(await bu.PostAsync("/api/customers", new { code = "C-" + Guid.NewGuid().ToString("N")[..12], name = "Sample Press", unitId = unit }))).GetProperty("id").GetGuid();
        var title = (await Browser.JsonAsync(await bu.PostAsync($"/api/customers/{customer}/titles", new { activity = "JOURNAL", code = "T-1", name = "Sample Journal", complexity = 2, pm = pmId, accountManager = managerId, thresholdUnit = threshold?.Unit, thresholdValue = threshold?.Value, isActive = true, cycle = "MONTH", alertDays = 1 }))).GetProperty("id").GetGuid();
        var list = new List<(Guid VendorId, string Key, string Name, Browser Vendor, string Email)>();
        for (var i = 0; i < vendors; i++)
        {
            list.Add(await app.RosterVendorAsync(bu, unit, perDay: 500));
            Assert.Equal(HttpStatusCode.NoContent, (await bu.PostAsync($"/api/customers/{customer}/vendors", new { vendorId = list[i].VendorId, service = "GR" })).StatusCode);
        }

        var c = new Case(bu, buEmail, pm, pmEmail, managerEmail, unit, customer, title, list, list[0].Name);
        await RuleAsync(c, "none", null, 0);
        return c;
    }

    private sealed record Case(Browser Bu, string BuEmail, Browser Pm, string PmEmail, string? ManagerEmail, Guid Unit, Guid Customer, Guid Title, List<(Guid VendorId, string Key, string Name, Browser Vendor, string Email)> Vendors, string First);
}
