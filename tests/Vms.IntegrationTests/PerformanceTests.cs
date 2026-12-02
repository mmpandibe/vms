using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using Xunit;

namespace Vms.IntegrationTests;

/// <summary>Scores, confirmed ratings, contests, the open pool and measures.</summary>
public sealed class PerformanceTests(ApiFixture app) : IClassFixture<ApiFixture>
{
    private static int articles;

    [Fact]
    public async Task The_score_follows_the_formula_and_shows_its_parts()
    {
        var c = await CaseAsync(1);
        var v = c.Vendors[0];
        var files = new List<string>();
        for (var i = 0; i < 4; i++)
        {
            files.Add(await FileAsync(c, v, late: i == 0));
        }

        Assert.Equal(JsonValueKind.Null, Line(await CardAsync(c.Pm, v.Key)).GetProperty("total").ValueKind);
        files.Add(await FileAsync(c, v));
        await FeedbackAsync(c, files[0], "POS");
        await FeedbackAsync(c, files[1], "NEG", close: true);
        await FeedbackAsync(c, files[1], "NEG");
        await FeedbackAsync(c, files[2], "CUST");
        await FeedbackAsync(c, files[3], "SUBJ");
        var line = Line(await CardAsync(c.Pm, v.Key));
        Assert.Equal(5, line.GetProperty("files").GetInt32());
        Assert.Equal(4, line.GetProperty("sampled").GetInt32());
        Assert.Equal(80, line.GetProperty("sampledPct").GetDecimal());
        Assert.Equal(80, line.GetProperty("tat").GetDecimal());
        Assert.Equal(20, line.GetProperty("positive").GetDecimal());
        Assert.Equal(20, line.GetProperty("negative").GetDecimal());
        Assert.Equal(20, line.GetProperty("customerNegative").GetDecimal());
        Assert.Equal(60, line.GetProperty("total").GetDecimal());

        // The vendor sees the same figures. Other people see only their units.
        var mine = Assert.Single((await Browser.JsonAsync(await v.Vendor.GetAsync("/api/my-performance"))).EnumerateArray());
        Assert.Equal(60, Line(mine.GetProperty("card")).GetProperty("total").GetDecimal());
        foreach (var role in new List<string> { "CEO", "Manager", "TeamLeader" })
        {
            var (reader, _, _) = await app.StaffAsync(role, c.Unit);
            Assert.Equal(60, Line(await CardAsync(reader, v.Key)).GetProperty("total").GetDecimal());
            Assert.Contains(v.Name, (await Browser.JsonAsync(await reader.PostAsync("/api/performance/search", new { service = "ATW", text = v.Key }))).GetRawText(), StringComparison.Ordinal);
            Assert.Equal(HttpStatusCode.Forbidden, (await reader.PutAsync($"/api/performance/vendors/{v.Key}/ratings", new { process = "ATW" })).StatusCode);
        }

        var (elsewhere, _, _) = await app.StaffAsync("BuHead", await app.UnitAsync());
        Assert.Equal(HttpStatusCode.NotFound, (await elsewhere.GetAsync("/api/performance/vendors/" + v.Key)).StatusCode);
        Assert.Equal(0, (await Browser.JsonAsync(await elsewhere.PostAsync("/api/performance/search", new { }))).GetProperty("total").GetInt32());
        Assert.Equal("not-found", await CodeAsync(await elsewhere.PutAsync($"/api/performance/vendors/{v.Key}/ratings", new { process = "ATW", ratings = Three(3) })));
        Assert.Equal(HttpStatusCode.Forbidden, (await v.Vendor.GetAsync("/api/performance/vendors/" + v.Key)).StatusCode);

        // Days away lower the availability, not the score.
        var today = DateOnly.FromDateTime(app.Clock.GetUtcNow().UtcDateTime.AddHours(5.5));
        await SqlFixture.QueryAsync(app.Sql.Data, $"INSERT INTO [vendors].[Availability] (Id, VendorId, FromDate, ToDate) VALUES (NEWID(), '{v.VendorId}', '{today.AddDays(-72):yyyy-MM-dd}', '{today:yyyy-MM-dd}')");
        Assert.Equal(80, (await CardAsync(c.Pm, v.Key)).GetProperty("availability").GetDecimal());
        Assert.Equal(60, Line(await CardAsync(c.Pm, v.Key)).GetProperty("total").GetDecimal());
    }

    [Fact]
    public async Task A_person_confirms_ratings_and_the_vendor_contests_them()
    {
        var c = await CaseAsync(1);
        var v = c.Vendors[0];
        var url = $"/api/performance/vendors/{v.Key}/ratings";
        Assert.Equal("ratings", await CodeAsync(await c.Pm.PutAsync(url, new { process = "X", ratings = Three(3) })));
        Assert.Equal("ratings", await CodeAsync(await c.Pm.PutAsync(url, new { process = "ATW", ratings = Three(6) })));
        Assert.Equal("ratings", await CodeAsync(await c.Pm.PutAsync(url, new { process = "ATW", ratings = new Dictionary<string, int> { ["ATW.1"] = 3 } })));
        Assert.Equal("sensitive", await CodeAsync(await c.Pm.PutAsync(url, new { process = "ATW", ratings = Three(3), remark = "Was ill often." })));
        Assert.Null(await CodeAsync(await c.Pm.PutAsync(url, new { process = "ATW", ratings = Three(2), remark = "Please check the writing style." })));
        Assert.DoesNotContain("style", app.Mail(v.Email), StringComparison.Ordinal);
        Assert.All(await SqlFixture.QueryAsync(app.Sql.Data, "SELECT RemarkEnc FROM [performance].[RatingSet] WHERE RemarkEnc IS NOT NULL"), r => Assert.Equal(-1, ((byte[])r[0]!).AsSpan().IndexOf("style"u8)));
        var rating = Assert.Single((await OwnCardAsync(v.Vendor)).GetProperty("ratings").EnumerateArray());
        Assert.Equal("Please check the writing style.", rating.GetProperty("remark").GetString());
        Assert.Equal(3, rating.GetProperty("items").GetArrayLength());

        var set = rating.GetProperty("id").GetGuid();
        Assert.Equal("reason", await ContestAsync(v.Vendor, new { kind = "rating", service = "ATW", set, reason = " a " }));
        Assert.Equal("not-found", await ContestAsync(v.Vendor, new { kind = "rating", service = "ATW", set = Guid.NewGuid(), reason = "It is not right." }));
        Assert.Null(await ContestAsync(v.Vendor, new { kind = "rating", service = "ATW", set, reason = "It is not right." }));
        Assert.Equal("contest-open", await ContestAsync(v.Vendor, new { kind = "rating", service = "ATW", set, reason = "It is not right." }));
        var key = Assert.Single((await Browser.JsonAsync(await c.Bu.GetAsync("/api/performance/contests"))).EnumerateArray()).GetProperty("key").GetString()!;
        Assert.Contains("/performance/contests/" + key, app.Mail(c.BuEmail), StringComparison.Ordinal);
        Assert.DoesNotContain("not right", app.Mail(c.BuEmail), StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.Forbidden, (await c.Pm.GetAsync("/api/performance/contests/" + key)).StatusCode);
        var (elsewhere, _, _) = await app.StaffAsync("BuHead", await app.UnitAsync());
        Assert.Equal(HttpStatusCode.NotFound, (await elsewhere.GetAsync("/api/performance/contests/" + key)).StatusCode);
        Assert.Equal("not-found", await CodeAsync(await elsewhere.PostAsync($"/api/performance/contests/{key}/decide", new { accept = true, answer = "Agreed." })));
        var view = await Browser.JsonAsync(await c.Bu.GetAsync("/api/performance/contests/" + key));
        Assert.Equal("It is not right.", view.GetProperty("reason").GetString());
        var version = view.GetProperty("version").GetString();
        Assert.Equal("choose", await DecideAsync(c.Bu, key, new { answer = "Agreed.", version }));
        Assert.Equal("reason", await DecideAsync(c.Bu, key, new { accept = true, version }));
        Assert.Equal("changed-elsewhere", await DecideAsync(c.Bu, key, new { accept = true, answer = "Agreed.", version = "AAAA" }));
        Assert.Null(await DecideAsync(c.Bu, key, new { accept = true, answer = "Agreed, it is removed.", version }));
        Assert.Equal("changed-elsewhere", await DecideAsync(c.Bu, key, new { accept = false, answer = "No.", version }));
        var card = await OwnCardAsync(v.Vendor);
        Assert.Empty(card.GetProperty("ratings").EnumerateArray());
        var told = Assert.Single(card.GetProperty("contests").EnumerateArray());
        Assert.Equal("Accepted", told.GetProperty("state").GetString());
        Assert.Equal("Agreed, it is removed.", told.GetProperty("answer").GetString());
    }

    [Fact]
    public async Task A_contested_score_changes_only_when_the_BU_Head_leaves_files_out()
    {
        var c = await CaseAsync(1);
        var v = c.Vendors[0];
        var late = await FileAsync(c, v, late: true);
        await FileAsync(c, v);
        await RuleAsync(c, 1, 0);
        var line = Own(await OwnCardAsync(v.Vendor), c.Customer);
        Assert.Equal(50, line.GetProperty("total").GetDecimal());
        var body = new { kind = "score", service = "ATW", level = 2, customer = (Guid?)c.Customer, reason = "The files came late to me." };
        Assert.Equal("not-found", await ContestAsync(v.Vendor, new { kind = "score", service = "ATW", level = 3, reason = "There are none." }));
        Assert.Equal("not-found", await ContestAsync(v.Vendor, new { kind = "score", service = "ATW", level = 2, customer = (Guid?)Guid.NewGuid(), reason = "Another." }));
        Assert.Null(await ContestAsync(v.Vendor, body));
        Assert.Equal("contest-open", await ContestAsync(v.Vendor, body));
        Assert.Null(await ContestAsync(v.Vendor, new { kind = "score", service = "ATW", level = 2, reason = "Also the standard score." }));
        var contests = (await Browser.JsonAsync(await c.Bu.GetAsync("/api/performance/contests"))).EnumerateArray().Select(x => x.GetProperty("key").GetString()!).ToList();
        Assert.Equal(2, contests.Count);
        var key = contests[1];
        var view = await Browser.JsonAsync(await c.Bu.GetAsync("/api/performance/contests/" + key));
        Assert.Equal(50, view.GetProperty("score").GetProperty("totalScore").GetDecimal());
        Assert.Equal(2, view.GetProperty("files").GetArrayLength());
        var version = view.GetProperty("version").GetString();
        Assert.Equal("contest-files", await DecideAsync(c.Bu, key, new { accept = true, answer = "Agreed.", version }));
        Assert.Equal("contest-files", await DecideAsync(c.Bu, key, new { accept = true, answer = "Agreed.", version, jobs = new List<string> { "JOB-999999" } }));
        Assert.Null(await DecideAsync(c.Bu, key, new { accept = true, answer = "Agreed.", version, jobs = new List<string> { late } }));
        line = Own(await OwnCardAsync(v.Vendor), c.Customer);
        Assert.Equal(1, line.GetProperty("files").GetInt32());
        Assert.Equal(100, line.GetProperty("total").GetDecimal());
        var other = await Browser.JsonAsync(await c.Bu.GetAsync("/api/performance/contests/" + contests[0]));
        Assert.Null(await DecideAsync(c.Bu, contests[0], new { accept = false, answer = "It was decided before.", version = other.GetProperty("version").GetString() }));
        Assert.Equal(100, Own(await OwnCardAsync(v.Vendor), c.Customer).GetProperty("total").GetDecimal());
        Assert.Equal(2, (await SqlFixture.QueryAsync(app.Sql.Data, $"SELECT 1 FROM [performance].[VendorScore] WHERE VendorId='{v.VendorId}'")).Count);
    }

    [Fact]
    public async Task The_open_pool_uses_the_highest_score_and_then_the_next()
    {
        var c = await CaseAsync(3, perDay: 3);
        await RuleAsync(c, 1, 0);
        var (first, second, fresh) = (c.Vendors[0], c.Vendors[1], c.Vendors[2]);

        // The second vendor is better, although the first one waited longer.
        await FileAsync(c, first, late: true);
        await FileAsync(c, second);
        Assert.Equal(HttpStatusCode.NoContent, (await c.Pm.PutAsync($"/api/titles/{c.Title}/rules/ATW", new { mode = "auto", pool = "open", method = "performance", qc = "none", vendors = new List<Guid>(), version = c.RuleVersion })).StatusCode);
        var due = NextWorkingDay();
        var keys = new List<string>();
        for (var i = 0; i < 3; i++)
        {
            keys.Add((await AddAsync(c, due, 3)).Key);
        }

        var details = new List<JsonElement>();
        foreach (var key in keys)
        {
            details.Add(await Browser.JsonAsync(await c.Pm.GetAsync("/api/jobs/" + key)));
        }

        Assert.EndsWith(second.Name, details[0].GetProperty("vendor").GetString(), StringComparison.Ordinal);
        var why = details[0].GetProperty("why").GetProperty("candidates").EnumerateArray().ToList();
        Assert.Equal(100, why[0].GetProperty("score").GetDecimal());
        Assert.Equal(0, why[1].GetProperty("score").GetDecimal());
        Assert.Equal(JsonValueKind.Null, why[2].GetProperty("score").ValueKind);

        // Today and the due day have room for two, so the pool goes on when one is full.
        var order = details.Select(d => d.GetProperty("vendor").GetString()!).ToList();
        Assert.Contains(order, o => o.EndsWith(second.Name, StringComparison.Ordinal));
        var rest = new List<JsonElement>();
        for (var i = 0; i < 6 && !rest.Exists(r => r.GetProperty("vendor").GetString()!.EndsWith(fresh.Name, StringComparison.Ordinal)); i++)
        {
            rest.Add(await Browser.JsonAsync(await c.Pm.GetAsync("/api/jobs/" + (await AddAsync(c, due, 3)).Key)));
        }

        order.AddRange(rest.Select(r => r.GetProperty("vendor").GetString()!));
        var ranks = order.Select(o => o.EndsWith(second.Name, StringComparison.Ordinal) ? 0 : o.EndsWith(first.Name, StringComparison.Ordinal) ? 1 : 2).ToList();
        Assert.Equal(ranks.Order(), ranks);
        Assert.Equal(2, ranks[^1]);
        Assert.Contains(1, ranks);
    }

    [Fact]
    public async Task Each_customer_can_have_its_own_rule()
    {
        var c = await CaseAsync(1);
        var v = c.Vendors[0];
        await FileAsync(c, v, late: true);
        var file = await FileAsync(c, v);
        await FeedbackAsync(c, file, "NEG");
        Assert.Equal("rule-values", await SetRuleAsync(c.Bu, c.Customer, new { periodDays = 10, minFiles = 1, tat = 1, positive = 1, negative = 1, customerNegative = 1, version = 0 }));
        Assert.Equal("rule-values", await SetRuleAsync(c.Bu, c.Customer, new { periodDays = 90, minFiles = 1, tat = 2.5, positive = 1, negative = 1, customerNegative = 1, version = 0 }));
        Assert.Null(await SetRuleAsync(c.Bu, c.Customer, new { periodDays = 90, minFiles = 1, tat = 1, positive = 1, negative = 0.5, customerNegative = 1, version = 0 }));
        Assert.Equal("changed-elsewhere", await SetRuleAsync(c.Bu, c.Customer, new { periodDays = 90, minFiles = 1, tat = 1, positive = 1, negative = 0, customerNegative = 1, version = 0 }));
        Assert.Equal(25, Own(await OwnCardAsync(v.Vendor), c.Customer).GetProperty("total").GetDecimal());
        Assert.Null(await SetRuleAsync(c.Bu, c.Customer, new { periodDays = 90, minFiles = 1, ownFilesOnly = true, tat = 0, positive = 1, negative = 2, customerNegative = 1, version = 1 }));
        var line = Own(await OwnCardAsync(v.Vendor), c.Customer);
        Assert.Equal(0, line.GetProperty("total").GetDecimal());
        Assert.Equal(-100, line.GetProperty("raw").GetDecimal());
        Assert.Equal(1, (await Browser.JsonAsync(await c.Pm.PostAsync("/api/performance/search", new { customer = c.Customer, text = v.Key }))).GetProperty("total").GetInt32());
        Assert.Equal(HttpStatusCode.Forbidden, (await c.Pm.PutAsync($"/api/performance/rules/{c.Customer}", new { periodDays = 90 })).StatusCode);
        var (elsewhere, _, _) = await app.StaffAsync("BuHead", await app.UnitAsync());
        Assert.Equal("not-found", await SetRuleAsync(elsewhere, c.Customer, new { periodDays = 90, minFiles = 1, tat = 1, positive = 1, negative = 1, customerNegative = 1, version = 2 }));
        Assert.Empty((await Browser.JsonAsync(await elsewhere.GetAsync("/api/performance/rules"))).EnumerateArray());
        Assert.Equal(1, (await Browser.JsonAsync(await c.Bu.GetAsync("/api/performance/rules"))).GetArrayLength());
    }

    [Fact]
    public async Task Ai_gets_only_figures_and_a_person_confirms()
    {
        var c = await CaseAsync(1);
        var v = c.Vendors[0];
        var url = $"/api/performance/vendors/{v.Key}/ai";
        Assert.Equal("ai-not-allowed", await CodeAsync(await c.Pm.PostAsync(url, new { process = "ATW" })));
        await v.Vendor.PutAsync("/api/privacy/consents/ai-work");
        Assert.Equal("no-files", await CodeAsync(await c.Pm.PostAsync(url, new { process = "ATW" })));
        Assert.Equal("choose", await CodeAsync(await c.Pm.PostAsync(url, new { process = "X" })));
        await FileAsync(c, v);
        Assert.Null(await CodeAsync(await c.Pm.PostAsync(url, new { process = "ATW" })));
        JsonElement ai = default;
        for (var i = 0; i < 100; i++)
        {
            app.Clock.Advance(TimeSpan.FromMilliseconds(500));
            await Task.Delay(100, TestContext.Current.CancellationToken);
            ai = (await Browser.JsonAsync(await c.Pm.GetAsync("/api/performance/vendors/" + v.Key))).GetProperty("ai");
            if (ai.GetProperty("state").GetString() != "Requested")
            {
                break;
            }
        }

        Assert.Equal("Ready", ai.GetProperty("state").GetString());
        Assert.Contains("100% on time", ai.GetProperty("summary").GetString(), StringComparison.Ordinal);
        var ratings = ai.GetProperty("ratings").EnumerateObject().ToDictionary(p => p.Name, p => p.Value.GetInt32());
        Assert.Equal(3, ratings.Count);
        Assert.Empty((await OwnCardAsync(v.Vendor)).GetProperty("ratings").EnumerateArray());
        ratings["ATW.3"] = 1;
        Assert.Null(await CodeAsync(await c.Pm.PutAsync($"/api/performance/vendors/{v.Key}/ratings", new { process = "ATW", ratings })));
        var log = Assert.Single(await SqlFixture.QueryAsync(app.Sql.Data, $"SELECT s.State, s.ChangedFields, r.FieldsSent FROM [assistant].[Suggestion] s JOIN [assistant].[AgentRun] r ON r.Id=s.AgentRunId JOIN [onboarding].[Application] a ON a.Id=r.RecordId WHERE a.RecordKey='{v.Key}' AND r.PurposeCode='AI-07'"));
        Assert.Equal("Changed", log[0]);
        Assert.Equal("ATW.3", log[1]);
        Assert.Equal("figures,parameters,service", log[2]);
        Assert.Equal("not-found", await CodeAsync(await c.Pm.DeleteAsync(url)));
    }

    [Fact]
    public async Task Measures_give_average_days_of_the_own_units()
    {
        var c = await CaseAsync(1);
        var v = c.Vendors[0];
        var file = await FileAsync(c, v);
        var thread = await FeedbackAsync(c, file, "NEG", close: true);
        await SqlFixture.QueryAsync(app.Sql.Data, $"UPDATE [feedback].[Thread] SET OpenedAt = DATEADD(day, -4, ClosedAt) WHERE RecordKey = '{thread}'");
        var all = await MeasuresAsync(c.Bu, new { });
        Assert.Equal(6, all.Count);
        Assert.Equal(1, all["feedback"].GetProperty("items").GetInt32());
        Assert.Equal(4, all["feedback"].GetProperty("averageDays").GetDecimal());
        Assert.Equal(1, all["onboarding"].GetProperty("items").GetInt32());
        Assert.Equal(0, all["tests"].GetProperty("items").GetInt32());
        Assert.Equal(JsonValueKind.Null, all["tests"].GetProperty("averageDays").ValueKind);

        // HR and the CEO can look at one unit. A unit of others gives nothing.
        var (hr, _, _) = await app.StaffAsync("HrTeam");
        Assert.Equal(1, (await MeasuresAsync(hr, new { unit = c.Unit }))["feedback"].GetProperty("items").GetInt32());
        var (elsewhere, _, _) = await app.StaffAsync("Manager", await app.UnitAsync());
        Assert.Equal(0, (await MeasuresAsync(elsewhere, new { }))["feedback"].GetProperty("items").GetInt32());
        Assert.Equal(0, (await MeasuresAsync(elsewhere, new { unit = c.Unit }))["onboarding"].GetProperty("items").GetInt32());
        Assert.Equal(HttpStatusCode.Forbidden, (await c.Pm.PostAsync("/api/performance/measures", new { })).StatusCode);
        Assert.Equal("period", await Browser.CodeAsync(await c.Bu.PostAsync("/api/performance/measures", new { from = "2026-12-02", to = "2026-12-01" })));
        Assert.Equal(0, (await MeasuresAsync(c.Bu, new { from = "2020-01-01", to = "2020-02-01" }))["onboarding"].GetProperty("items").GetInt32());
    }

    private static Dictionary<string, int> Three(int rating) => new() { ["ATW.1"] = rating, ["ATW.2"] = rating, ["ATW.3"] = rating };

    private static JsonElement Line(JsonElement card) => card.GetProperty("lines").EnumerateArray().Single(l => l.GetProperty("customerId").ValueKind == JsonValueKind.Null);

    private static JsonElement Own(JsonElement card, Guid customer) => card.GetProperty("lines").EnumerateArray().Single(l => l.GetProperty("customerId").ValueKind != JsonValueKind.Null && l.GetProperty("customerId").GetGuid() == customer);

    private static async Task<JsonElement> CardAsync(Browser b, string key) => (await Browser.JsonAsync(await b.GetAsync("/api/performance/vendors/" + key))).GetProperty("card");

    private static async Task<JsonElement> OwnCardAsync(Browser b) => Assert.Single((await Browser.JsonAsync(await b.GetAsync("/api/my-performance"))).EnumerateArray()).GetProperty("card");

    private static async Task<Dictionary<string, JsonElement>> MeasuresAsync(Browser b, object body) => (await Browser.JsonAsync(await b.PostAsync("/api/performance/measures", body))).GetProperty("rows").EnumerateArray().ToDictionary(r => r.GetProperty("code").GetString()!);

    private static async Task<string?> CodeAsync(HttpResponseMessage answer) => answer.StatusCode == HttpStatusCode.NoContent ? null : await Browser.CodeAsync(answer);

    private static async Task<string?> ContestAsync(Browser b, object body) => await CodeAsync(await b.PostAsync("/api/my-performance/contests", body));

    private static async Task<string?> DecideAsync(Browser b, string key, object body) => await CodeAsync(await b.PostAsync($"/api/performance/contests/{key}/decide", body));

    private static async Task<string?> SetRuleAsync(Browser b, Guid customer, object body) => await CodeAsync(await b.PutAsync("/api/performance/rules/" + customer, body));

    private static async Task RuleAsync(Case c, int minFiles, int version) => Assert.Null(await SetRuleAsync(c.Bu, c.Customer, new { periodDays = 365, minFiles, tat = 1, positive = 1, negative = 1, customerNegative = 1, version }));

    private static async Task<string> FeedbackAsync(Case c, string job, string type, bool close = false)
    {
        var key = (await Browser.JsonAsync(await c.Pm.PostAsync("/api/feedback/of-job/" + job, new { type, text = "Please read this." }))).GetProperty("key").GetString()!;
        if (close)
        {
            var version = (await Browser.JsonAsync(await c.Pm.GetAsync("/api/feedback/" + key))).GetProperty("version").GetString();
            Assert.Equal(HttpStatusCode.NoContent, (await c.Pm.PostAsync($"/api/feedback/{key}/close", new { version })).StatusCode);
        }

        return key;
    }

    /// <summary>A file that this vendor sent back.</summary>
    private async Task<string> FileAsync(Case c, Roster v, bool late = false)
    {
        if (c.First != v.VendorId)
        {
            Assert.Equal(HttpStatusCode.NoContent, (await c.Pm.PutAsync($"/api/titles/{c.Title}/rules/ATW", new { mode = "auto", pool = "dedicated", method = "primary-secondary", qc = "none", vendors = new List<Guid> { v.VendorId }, version = c.RuleVersion })).StatusCode);
            c.First = v.VendorId;
            c.RuleVersion++;
        }

        var (key, article) = await AddAsync(c, DateOnly.FromDateTime(app.Clock.GetUtcNow().UtcDateTime).AddDays(30), 1);
        Assert.Equal(HttpStatusCode.NoContent, (await v.Vendor.PutAsync($"/api/assignments/{key}/result", Encoding.ASCII.GetBytes("%PDF-1.7 result"), article + ".pdf")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await v.Vendor.PostAsync($"/api/assignments/{key}/send", new { amount = 1 })).StatusCode);
        if (late)
        {
            await SqlFixture.QueryAsync(app.Sql.Data, $"UPDATE s SET IsLate = 1 FROM [work].[Submission] s JOIN [work].[Job] j ON j.Id = s.JobId WHERE j.RecordKey = '{key}'");
        }

        return key;
    }

    private static async Task<(string Key, string Article)> AddAsync(Case c, DateOnly due, int units)
    {
        var article = "PER-" + Interlocked.Increment(ref articles).ToString(CultureInfo.InvariantCulture);
        var answer = await c.Pm.PutAsync(string.Create(CultureInfo.InvariantCulture, $"/api/jobs?title={c.Title}&service=ATW&article={article}&units={units}&unit=IMAGE&due={due:yyyy-MM-dd}&priority=Medium"), Encoding.ASCII.GetBytes("%PDF-1.7 in"), "in.pdf");
        Assert.Equal(HttpStatusCode.OK, answer.StatusCode);
        var job = await Browser.JsonAsync(answer);
        Assert.Equal("Assigned", job.GetProperty("state").GetString());
        return (job.GetProperty("key").GetString()!, article);
    }

    private DateOnly NextWorkingDay()
    {
        var day = DateOnly.FromDateTime(app.Clock.GetUtcNow().UtcDateTime.AddHours(5.5)).AddDays(1);
        while (day.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
        {
            day = day.AddDays(1);
        }

        return day;
    }

    private async Task<Case> CaseAsync(int vendors, decimal perDay = 500)
    {
        var unit = await app.UnitAsync();
        var (bu, _, buEmail) = await app.StaffAsync("BuHead", unit);
        var (pm, pmId, _) = await app.StaffAsync("ProjectManager", unit);
        var customer = (await Browser.JsonAsync(await bu.PostAsync("/api/customers", new { code = "C-" + Guid.NewGuid().ToString("N")[..12], name = "Sample Press", unitId = unit }))).GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.NoContent, (await bu.PutAsync($"/api/customers/{customer}/upload-rules/ATW", new { pattern = "{code}", types = new List<string> { "pdf" }, maxMegabytes = 1 })).StatusCode);
        var title = (await Browser.JsonAsync(await bu.PostAsync($"/api/customers/{customer}/titles", new { activity = "JOURNAL", code = "T-1", name = "Sample Journal", complexity = 2, pm = pmId, isActive = true, cycle = "MONTH", alertDays = 1 }))).GetProperty("id").GetGuid();
        var list = new List<Roster>();
        for (var i = 0; i < vendors; i++)
        {
            var v = await app.RosterVendorAsync(bu, unit, "ATW", perDay);
            Assert.Equal(HttpStatusCode.NoContent, (await bu.PostAsync($"/api/customers/{customer}/vendors", new { vendorId = v.VendorId, service = "ATW" })).StatusCode);
            list.Add(new Roster(v.VendorId, v.Key, v.Name, v.Vendor, v.Email));
        }

        return new Case(bu, buEmail, pm, unit, customer, title, list);
    }

    private sealed record Roster(Guid VendorId, string Key, string Name, Browser Vendor, string Email);

    private sealed record Case(Browser Bu, string BuEmail, Browser Pm, Guid Unit, Guid Customer, Guid Title, List<Roster> Vendors)
    {
        public Guid First { get; set; }

        public int RuleVersion { get; set; }
    }
}
