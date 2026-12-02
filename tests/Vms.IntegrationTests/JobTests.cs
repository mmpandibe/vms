using System.Globalization;
using System.IO.Compression;
using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Vms.Notifications.Application;
using Xunit;

namespace Vms.IntegrationTests;

/// <summary>Jobs, their files and who gets them.</summary>
public sealed class JobTests(ApiFixture app) : IClassFixture<ApiFixture>
{
    private static int articles;

    [Fact]
    public async Task Primary_and_secondary_are_used_in_order_until_they_are_full()
    {
        var c = await CaseAsync(2);
        await RuleAsync(c, "primary-secondary", [c.Vendors[1].VendorId, c.Vendors[0].VendorId]);
        var due = NextWorkingDay();

        // Each vendor takes 30 a day. Days until the due date count together.
        var days = WorkingDays(due);
        var first = await AddAsync(c, days * 30, due);
        Assert.Equal("Assigned", first.GetProperty("state").GetString());
        Assert.EndsWith(c.Vendors[1].Name, first.GetProperty("vendor").GetString(), StringComparison.Ordinal);
        Assert.EndsWith(c.Vendors[0].Name, (await AddAsync(c, 10, due)).GetProperty("vendor").GetString(), StringComparison.Ordinal);
        Assert.Equal("NeedsPerson", (await AddAsync(c, days * 30, due)).GetProperty("state").GetString());
        Assert.Contains("Full Vendor Capacity", app.Mail(c.PmEmail), StringComparison.Ordinal);
        Assert.EndsWith(c.Vendors[0].Name, (await AddAsync(c, (days * 30) - 10, due)).GetProperty("vendor").GetString(), StringComparison.Ordinal);
        Assert.Contains("available for download", app.Mail(c.Vendors[1].Email), StringComparison.Ordinal);

        // The reason is written down.
        var why = (await DetailAsync(c.Pm, first.GetProperty("key").GetString()!)).GetProperty("why");
        Assert.Equal(1, why.GetProperty("ruleVersion").GetInt32());
        Assert.Equal(["fits", "fits"], why.GetProperty("candidates").EnumerateArray().Select(x => x.GetProperty("result").GetString()));
    }

    [Fact]
    public async Task Round_robin_takes_turns_and_the_pool_the_one_who_waited_longest()
    {
        var c = await CaseAsync(3);
        await RuleAsync(c, "round-robin", [.. c.Vendors.Select(v => v.VendorId)]);
        var due = NextWorkingDay();
        var got = new List<string>();
        for (var i = 0; i < 4; i++)
        {
            app.Clock.Advance(TimeSpan.FromSeconds(1));
            got.Add(VendorOf(c, await AddAsync(c, 1, due)));
        }

        Assert.Equal([c.Vendors[0].Name, c.Vendors[1].Name, c.Vendors[2].Name, c.Vendors[0].Name], got);
        Assert.Equal(HttpStatusCode.NoContent, (await c.Pm.PutAsync($"/api/titles/{c.Title}/rules/GR", new { mode = "auto", pool = "open", method = "performance", qc = "none", vendors = Array.Empty<Guid>(), version = 1 })).StatusCode);
        Assert.Equal(c.Vendors[1].Name, VendorOf(c, await AddAsync(c, 1, due)));
        app.Clock.Advance(TimeSpan.FromSeconds(1));
        Assert.Equal(c.Vendors[2].Name, VendorOf(c, await AddAsync(c, 1, due)));
    }

    [Fact]
    public async Task Vendors_who_are_away_or_out_of_scope_get_nothing()
    {
        var c = await CaseAsync(2);
        await RuleAsync(c, "primary-secondary", [.. c.Vendors.Select(v => v.VendorId)]);
        var due = NextWorkingDay();
        Assert.Equal(HttpStatusCode.NoContent, (await c.Vendors[0].Vendor.PostAsync("/api/absences", new { from = Today(), to = due, reason = "HOLIDAY" })).StatusCode);
        Assert.Equal(c.Vendors[1].Name, VendorOf(c, await AddAsync(c, 5, due)));
        var key = (await AddAsync(c, 100_000, due)).GetProperty("key").GetString()!;
        var detail = await DetailAsync(c.Pm, key);
        Assert.Equal("full", detail.GetProperty("need").GetString());
        Assert.Equal(["away", "full"], detail.GetProperty("candidates").EnumerateArray().Select(x => x.GetProperty("result").GetString()).Order());

        // A vendor on the roster whom the BU Head did not add cannot be chosen, also not by hand.
        var stranger = await app.RosterVendorAsync(c.Bu, c.Unit);
        Assert.Equal("choose", await AssignAsync(c.Pm, key, stranger.VendorId));
        Assert.Equal("choose", await AssignAsync(c.Pm, key, c.Vendors[0].VendorId));
    }

    [Fact]
    public async Task Jobs_at_the_same_time_never_take_the_same_place()
    {
        var c = await CaseAsync(1);
        await RuleAsync(c, "primary-secondary", [c.Vendors[0].VendorId]);
        var due = NextWorkingDay();
        var fits = WorkingDays(due) * 3;
        var made = await Task.WhenAll(Enumerable.Range(0, (int)fits + 4).Select(_ => AddAsync(c, 10, due)));
        Assert.Equal(fits, made.Count(m => m.GetProperty("state").GetString() == "Assigned"));
        Assert.Equal(4, made.Count(m => m.GetProperty("state").GetString() == "NeedsPerson"));
        Assert.All(await SqlFixture.QueryAsync(app.Sql.Data, $"SELECT SUM(UnitsReserved) FROM [work].[CapacityReservation] WHERE VendorId='{c.Vendors[0].VendorId}' GROUP BY WorkDate"), r => Assert.True((decimal)r[0]! <= 30));
        Assert.Equal(made.Length, made.Select(m => m.GetProperty("key").GetString()).Distinct().Count());
    }

    [Fact]
    public async Task Manual_jobs_wait_for_a_person_who_is_reminded()
    {
        var c = await CaseAsync(2, manager: true);
        var due = NextWorkingDay().AddDays(20);
        var job = await AddAsync(c, 10, due);
        Assert.Equal("no-rule", job.GetProperty("need").GetString());
        Assert.Contains("available for allocation", app.Mail(c.PmEmail), StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.NoContent, (await c.Pm.PutAsync($"/api/titles/{c.Title}/rules/GR", new { mode = "manual", pool = "dedicated", method = "by-hand", qc = "none", vendors = Array.Empty<Guid>(), version = 0 })).StatusCode);
        Assert.Equal("manual", (await AddAsync(c, 10, due)).GetProperty("need").GetString());
        var key = job.GetProperty("key").GetString()!;
        Assert.Equal("rule-manual", await Browser.CodeAsync(await c.Pm.PostAsync($"/api/jobs/{key}/retry")));
        var other = await DetailAsync(c.Pm, key);
        Assert.Equal("changed-elsewhere", await Browser.CodeAsync(await c.Pm.PostAsync($"/api/jobs/{key}/assign", new { vendorId = c.Vendors[0].VendorId, version = "AAAA" })));
        Assert.NotNull(other.GetProperty("version").GetString());
        app.Clock.Advance(TimeSpan.FromDays(5));
        await using (var scope = app.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<Reminders>().SendDueAsync(CancellationToken.None);
        }

        for (var i = 0; i < 50 && !app.Mails(c.ManagerEmail!).Exists(m => m.Contains("Chaser 1", StringComparison.Ordinal)); i++)
        {
            await Task.Delay(100, TestContext.Current.CancellationToken);
        }

        Assert.Equal(2, app.Mails(c.ManagerEmail!).Count(m => m.Contains("Chaser 1", StringComparison.Ordinal)));
        Assert.Contains(app.Mails(c.BuEmail), m => m.Contains("Chaser 1", StringComparison.Ordinal));
    }

    [Fact]
    public async Task A_person_assigns_reassigns_with_a_reason_and_confirms_to_go_over()
    {
        var c = await CaseAsync(2);
        var due = NextWorkingDay();
        var size = WorkingDays(due) * 30;
        var key = (await AddAsync(c, size, due)).GetProperty("key").GetString()!;
        Assert.Null(await AssignAsync(c.Pm, key, c.Vendors[0].VendorId));
        Assert.Equal("reason", await AssignAsync(c.Pm, key, c.Vendors[1].VendorId));
        Assert.Equal("choose", await AssignAsync(c.Pm, key, c.Vendors[0].VendorId, "Same vendor again"));
        Assert.Null(await AssignAsync(c.Pm, key, c.Vendors[1].VendorId, "The first vendor asked for it."));
        Assert.Contains("The first vendor asked for it.", app.Mail(c.Vendors[0].Email), StringComparison.Ordinal);
        Assert.Empty((await MineAsync(c.Vendors[0].Vendor)).EnumerateArray());
        Assert.Single((await MineAsync(c.Vendors[1].Vendor)).EnumerateArray());

        // The first vendor has the place back, the second has none left.
        var second = (await AddAsync(c, size, due)).GetProperty("key").GetString()!;
        Assert.Equal("over", await AssignAsync(c.Pm, second, c.Vendors[1].VendorId));
        Assert.Equal("NeedsPerson", (await DetailAsync(c.Pm, second)).GetProperty("state").GetString());
        Assert.Null(await AssignAsync(c.Pm, second, c.Vendors[0].VendorId));
        var third = (await AddAsync(c, 5, due)).GetProperty("key").GetString()!;
        Assert.Null(await AssignAsync(c.Pm, third, c.Vendors[0].VendorId, over: true));
        var detail = await DetailAsync(c.Bu, key);
        Assert.Equal(2, detail.GetProperty("assignments").GetArrayLength());
        Assert.Contains("asked for it", detail.GetProperty("activity").GetRawText(), StringComparison.Ordinal);
        Assert.All(await SqlFixture.QueryAsync(app.Sql.Data, "SELECT ReasonEnc FROM [work].[JobStateChange] WHERE ReasonEnc IS NOT NULL"), r => Assert.Equal(-1, ((byte[])r[0]!).AsSpan().IndexOf("asked"u8)));
    }

    [Fact]
    public async Task Every_field_and_file_is_checked()
    {
        var c = await CaseAsync(0);
        var due = NextWorkingDay();
        var good = Query(c, "A-1", 10, due);
        foreach (var (query, code) in new[]
        {
            (good.Replace("service=GR", "service=XX", StringComparison.Ordinal), "choose"), (good.Replace("unit=IMAGE", "unit=WORD", StringComparison.Ordinal), "choose"), (good.Replace("priority=Medium", "priority=Now", StringComparison.Ordinal), "choose"),
            (good.Replace("article=A-1", "article=a/b", StringComparison.Ordinal), "article"), (good.Replace("units=10", "units=0", StringComparison.Ordinal), "units"), (good.Replace("units=10", "units=1.234", StringComparison.Ordinal), "units"),
            (Query(c, "A-1", 10, Today().AddDays(-1)), "due-day"), (Query(c, "A-1", 10, Today().AddDays(366)), "due-day"),
        })
        {
            Assert.Equal(code, await Browser.CodeAsync(await c.Pm.PutAsync(query, Pdf(), "a.pdf")));
        }

        foreach (var (content, name, code) in new[]
        {
            ("MZ"u8.ToArray(), "a.exe", "job-file-type"), ("hello"u8.ToArray(), "a.pdf", "job-file-type"), ("no xml"u8.ToArray(), "a.xml", "job-file-type"), (Zip(("run.exe", "MZ")), "a.zip", "job-file-type"), (Zip(("inner.zip", "PK")), "a.zip", "job-file-type"),
            (Zip(("[Content_Types].xml", "<Types/>"), ("word/document.xml", "<x/>"), ("word/vbaProject.bin", "x")), "a.docx", "job-file-type"), (Zip(("notes.txt", "UNSAFE-CONTENT")), "a.zip", "file-unsafe"),
        })
        {
            Assert.Equal(code, await Browser.CodeAsync(await c.Pm.PutAsync(good, content, name)));
        }

        // Manuscripts hold equations as embedded objects.
        Assert.Equal(HttpStatusCode.OK, (await c.Pm.PutAsync(good, Zip(("[Content_Types].xml", "<Types/>"), ("word/document.xml", "<x/>"), ("word/embeddings/oleObject1.bin", "x")), "a.docx")).StatusCode);
        Assert.Equal("article-used", await Browser.CodeAsync(await c.Pm.PutAsync(good, Pdf(), "a.pdf")));
        Assert.Equal(1L, Convert.ToInt64((await SqlFixture.QueryAsync(app.Sql.Data, $"SELECT COUNT(*) FROM [documents].[Document] d JOIN [work].[Job] j ON j.Id=d.OwnerRecordId WHERE j.TitleId='{c.Title}'"))[0][0], CultureInfo.InvariantCulture));
        foreach (var (content, name) in new[] { ("<a/>"u8.ToArray(), "a.xml"), ("\\documentclass{a}"u8.ToArray(), "a.tex"), (Zip(("mimetype", "application/epub+zip")), "a.epub"), (Zip(("[Content_Types].xml", "<Types/>"), ("ppt/presentation.xml", "<x/>")), "a.pptx"), (Zip(("fig/1.txt", "x")), "a.zip") })
        {
            Assert.Equal(HttpStatusCode.OK, (await c.Pm.PutAsync(Query(c, NewArticle(), 10, due), content, name)).StatusCode);
        }

        // A closed title takes no more, and the size follows the upload rule.
        Assert.Equal(HttpStatusCode.NoContent, (await c.Bu.PutAsync($"/api/customers/{c.Customer}/upload-rules/GR", new { pattern = "{code}", types = new List<string> { "pdf" }, maxMegabytes = 1 })).StatusCode);
        var large = new byte[(1024 * 1024) + 1];
        "%PDF-"u8.CopyTo(large);
        Assert.Equal("job-file-size", await Browser.CodeAsync(await c.Pm.PutAsync(Query(c, NewArticle(), 10, due), large, "a.pdf")));
        var version = (await Browser.JsonAsync(await c.Bu.GetAsync($"/api/customers/{c.Customer}"))).GetProperty("version").GetString();
        Assert.Equal(HttpStatusCode.NoContent, (await c.Bu.PutAsync($"/api/customers/{c.Customer}", new { name = "Sample Press", isActive = false, version })).StatusCode);
        Assert.Equal("closed", await Browser.CodeAsync(await c.Pm.PutAsync(Query(c, NewArticle(), 10, due), Pdf(), "a.pdf")));
    }

    [Fact]
    public async Task Everybody_sees_only_the_jobs_that_are_theirs()
    {
        var c = await CaseAsync(1);
        await RuleAsync(c, "primary-secondary", [c.Vendors[0].VendorId]);
        var key = (await AddAsync(c, 1, NextWorkingDay())).GetProperty("key").GetString()!;
        var (colleague, _, _) = await app.StaffAsync("ProjectManager", c.Unit);
        var (leader, _, _) = await app.StaffAsync("TeamLeader", c.Unit);
        var (ceo, _, _) = await app.StaffAsync("CEO");
        var (elsewhere, _, _) = await app.StaffAsync("BuHead", await app.UnitAsync());
        foreach (var b in new[] { colleague, elsewhere })
        {
            Assert.Equal(HttpStatusCode.NotFound, (await b.GetAsync("/api/jobs/" + key)).StatusCode);
            Assert.Equal(0, (await Browser.JsonAsync(await b.PostAsync("/api/jobs/search", new { }))).GetProperty("total").GetInt32());
            Assert.Equal("not-found", await Browser.CodeAsync(await b.PutAsync(Query(c, NewArticle(), 1, NextWorkingDay()), Pdf(), "a.pdf")));
        }

        var seen = await DetailAsync(leader, key);
        var file = seen.GetProperty("files")[0].GetProperty("id").GetGuid();
        Assert.False(seen.GetProperty("mayManage").GetBoolean());
        Assert.Equal(0, seen.GetProperty("candidates").GetArrayLength());
        Assert.Equal(HttpStatusCode.OK, (await leader.GetAsync($"/api/jobs/{key}/files/{file}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await ceo.GetAsync($"/api/jobs/{key}/files/{file}")).StatusCode);
        Assert.Equal(0, (await DetailAsync(ceo, key)).GetProperty("files").GetArrayLength());
        Assert.Equal(HttpStatusCode.NotFound, (await colleague.GetAsync($"/api/jobs/{key}/files/{file}")).StatusCode);
        Assert.Equal(1, (await Browser.JsonAsync(await c.Pm.PostAsync("/api/jobs/search", new { text = key }))).GetProperty("total").GetInt32());

        // Another vendor reaches nothing of it.
        var other = await app.RosterVendorAsync(c.Bu, c.Unit);
        Assert.Equal(HttpStatusCode.NotFound, (await other.Vendor.GetAsync($"/api/assignments/{key}/files/{file}")).StatusCode);
        Assert.Equal("not-found", await Browser.CodeAsync(await other.Vendor.PostAsync("/api/assignments/zip", new { keys = new List<string> { key } })));
    }

    [Fact]
    public async Task The_vendor_downloads_and_the_work_begins()
    {
        var c = await CaseAsync(1);
        await RuleAsync(c, "primary-secondary", [c.Vendors[0].VendorId]);
        var first = (await AddAsync(c, 1, NextWorkingDay())).GetProperty("key").GetString()!;
        var second = (await AddAsync(c, 1, NextWorkingDay())).GetProperty("key").GetString()!;
        Assert.Equal(HttpStatusCode.NoContent, (await c.Pm.PutAsync($"/api/jobs/{first}/files", "<a/>"u8.ToArray(), "style.xml")).StatusCode);
        var vendor = c.Vendors[0].Vendor;
        var mine = (await MineAsync(vendor)).EnumerateArray().Single(j => j.GetProperty("key").GetString() == first);
        Assert.Equal(2, mine.GetProperty("files").GetArrayLength());
        var row = (await Browser.JsonAsync(await c.Pm.PostAsync("/api/roster/search", new { text = c.Vendors[0].Name }))).GetProperty("vendors")[0];
        Assert.Equal("working", row.GetProperty("status").GetString());
        Assert.Equal(HttpStatusCode.OK, (await vendor.GetAsync($"/api/assignments/{first}/files/{mine.GetProperty("files")[0].GetProperty("id").GetGuid()}")).StatusCode);
        Assert.Equal("InProgress", (await DetailAsync(c.Pm, first)).GetProperty("state").GetString());
        Assert.Equal("Assigned", (await DetailAsync(c.Pm, second)).GetProperty("state").GetString());
        var zip = await vendor.PostAsync("/api/assignments/zip", new { keys = new List<string> { first, second } });
        using var archive = new ZipArchive(new MemoryStream(await zip.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken)));
        Assert.Equal(3, archive.Entries.Count);
        Assert.All(archive.Entries, e => Assert.StartsWith("JOB-", e.FullName, StringComparison.Ordinal));
        Assert.Equal("InProgress", (await DetailAsync(c.Pm, second)).GetProperty("state").GetString());
        Assert.NotEmpty(await SqlFixture.QueryAsync(app.Sql.Data, "SELECT 1 FROM [audit].[Entry] WHERE ActionCode='document.open' AND PurposeCode='job-zip'"));
    }

    [Fact]
    public async Task Many_jobs_go_to_one_vendor_each_with_its_own_result()
    {
        var c = await CaseAsync(1);
        var due = NextWorkingDay();
        var size = WorkingDays(due) * 30;
        var fits = (await AddAsync(c, size, due)).GetProperty("key").GetString()!;
        var tooMuch = (await AddAsync(c, 1, due)).GetProperty("key").GetString()!;
        var keys = new List<string> { fits, tooMuch, "JOB-0" };
        var candidates = await Browser.JsonAsync(await c.Pm.PostAsync("/api/jobs/candidates", new { keys }));
        Assert.Equal(2, Assert.Single(candidates.EnumerateArray()).GetProperty("fits").GetInt32());
        var results = (await Browser.JsonAsync(await c.Pm.PostAsync("/api/jobs/bulk-assign", new { keys, vendorId = c.Vendors[0].VendorId }))).EnumerateArray().ToDictionary(r => r.GetProperty("key").GetString()!, r => r.GetProperty("problem").GetString());
        Assert.Null(results[fits]);
        Assert.Equal("over", results[tooMuch]);
        Assert.Equal("not-found", results["JOB-0"]);

        // The rules can try again after a vendor was added.
        var more = await app.RosterVendorAsync(c.Bu, c.Unit);
        await ScopeAsync(c, more.VendorId);
        await RuleAsync(c, "round-robin", [c.Vendors[0].VendorId, more.VendorId]);
        Assert.Equal(HttpStatusCode.NoContent, (await c.Pm.PostAsync($"/api/jobs/{tooMuch}/retry")).StatusCode);
        Assert.Equal("job-state", await Browser.CodeAsync(await c.Pm.PostAsync($"/api/jobs/{tooMuch}/retry")));
        Assert.EndsWith(more.Name, (await DetailAsync(c.Pm, tooMuch)).GetProperty("vendor").GetString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Ai_suggests_without_names_and_a_person_assigns()
    {
        var c = await CaseAsync(2);
        var due = NextWorkingDay();
        var busy = (await AddAsync(c, 20, due)).GetProperty("key").GetString()!;
        Assert.Null(await AssignAsync(c.Pm, busy, c.Vendors[0].VendorId));
        var key = (await AddAsync(c, 10, due)).GetProperty("key").GetString()!;
        Assert.Equal(HttpStatusCode.NoContent, (await c.Pm.PostAsync($"/api/jobs/{key}/ai")).StatusCode);
        JsonElement ai = default;
        for (var i = 0; i < 100; i++)
        {
            app.Clock.Advance(TimeSpan.FromMilliseconds(500));
            await Task.Delay(100, TestContext.Current.CancellationToken);
            ai = (await DetailAsync(c.Pm, key)).GetProperty("ai");
            if (ai.GetProperty("state").GetString() != "Requested")
            {
                break;
            }
        }

        Assert.Equal("Ready", ai.GetProperty("state").GetString());
        Assert.Equal(c.Vendors[1].VendorId, ai.GetProperty("vendorId").GetGuid());
        Assert.Equal("NeedsPerson", (await DetailAsync(c.Pm, key)).GetProperty("state").GetString());
        Assert.Null(await AssignAsync(c.Pm, key, c.Vendors[0].VendorId));
        var log = Assert.Single(await SqlFixture.QueryAsync(app.Sql.Data, $"SELECT s.State, r.FieldsSent FROM [assistant].[Suggestion] s JOIN [assistant].[AgentRun] r ON r.Id=s.AgentRunId JOIN [work].[Job] j ON j.Id=r.RecordId WHERE j.RecordKey='{key}'"));
        Assert.Equal("Rejected", log[0]);
        Assert.Equal("job,candidates", log[1]);
        Assert.Equal("not-found", await Browser.CodeAsync(await c.Pm.PostAsync($"/api/jobs/{key}/ai")));

        // Rules never ask AI.
        Assert.Empty(await SqlFixture.QueryAsync(app.Sql.Data, $"SELECT 1 FROM [assistant].[AgentRun] r JOIN [work].[Job] j ON j.Id=r.RecordId WHERE j.RecordKey='{busy}'"));
    }

    private static string NewArticle() => "ART-" + Interlocked.Increment(ref articles).ToString(CultureInfo.InvariantCulture);

    private static byte[] Pdf() => Encoding.ASCII.GetBytes("%PDF-1.7 sample");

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

    private static string Query(Case c, string article, decimal units, DateOnly due) =>
        string.Create(CultureInfo.InvariantCulture, $"/api/jobs?title={c.Title}&service=GR&article={article}&units={units}&unit=IMAGE&due={due:yyyy-MM-dd}&priority=Medium");

    private static string VendorOf(Case c, JsonElement job) => c.Vendors.Single(v => job.GetProperty("vendor").GetString()!.EndsWith(v.Name, StringComparison.Ordinal)).Name;

    private static async Task<JsonElement> AddAsync(Case c, decimal units, DateOnly due)
    {
        var answer = await c.Pm.PutAsync(Query(c, NewArticle(), units, due), Pdf(), "a.pdf");
        Assert.Equal(HttpStatusCode.OK, answer.StatusCode);
        return await Browser.JsonAsync(answer);
    }

    private static async Task<JsonElement> DetailAsync(Browser b, string key) => await Browser.JsonAsync(await b.GetAsync("/api/jobs/" + key));

    private static async Task<JsonElement> MineAsync(Browser b) => await Browser.JsonAsync(await b.GetAsync("/api/assignments"));

    private static async Task<string?> AssignAsync(Browser b, string key, Guid vendor, string? reason = null, bool over = false)
    {
        var answer = await b.PostAsync($"/api/jobs/{key}/assign", new { vendorId = vendor, reason, over, version = (await DetailAsync(b, key)).GetProperty("version").GetString() });
        return answer.StatusCode == HttpStatusCode.NoContent ? null : await Browser.CodeAsync(answer);
    }

    private static async Task ScopeAsync(Case c, Guid vendor) => Assert.Equal(HttpStatusCode.NoContent, (await c.Bu.PostAsync($"/api/customers/{c.Customer}/vendors", new { vendorId = vendor, service = "GR" })).StatusCode);

    private static async Task RuleAsync(Case c, string method, Guid[] vendors) =>
        Assert.Equal(HttpStatusCode.NoContent, (await c.Pm.PutAsync($"/api/titles/{c.Title}/rules/GR", new { mode = "auto", pool = "dedicated", method, qc = "none", vendors, version = 0 })).StatusCode);

    private DateOnly Today() => DateOnly.FromDateTime(app.Clock.GetUtcNow().UtcDateTime.AddHours(5.5));

    private DateOnly NextWorkingDay()
    {
        var day = Today().AddDays(1);
        while (day.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
        {
            day = day.AddDays(1);
        }

        return day;
    }

    /// <summary>Working days from today to this day.</summary>
    private int WorkingDays(DateOnly until) => Enumerable.Range(0, until.DayNumber - Today().DayNumber + 1).Select(Today().AddDays).Count(d => d.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday));

    /// <summary>A title with vendors that may be used. Each takes 30 images a day.</summary>
    private async Task<Case> CaseAsync(int vendors, bool manager = false)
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
        var title = (await Browser.JsonAsync(await bu.PostAsync($"/api/customers/{customer}/titles", new { activity = "JOURNAL", code = "T-1", name = "Sample Journal", complexity = 2, pm = pmId, accountManager = managerId, isActive = true, cycle = "MONTH", alertDays = 1 }))).GetProperty("id").GetGuid();
        var list = new List<(Guid VendorId, string Key, string Name, Browser Vendor, string Email)>();
        var c = new Case(unit, bu, buEmail, pm, pmEmail, managerEmail, customer, title, list);
        for (var i = 0; i < vendors; i++)
        {
            list.Add(await app.RosterVendorAsync(bu, unit));
            await ScopeAsync(c, list[i].VendorId);
        }

        return c;
    }

    private sealed record Case(Guid Unit, Browser Bu, string BuEmail, Browser Pm, string PmEmail, string? ManagerEmail, Guid Customer, Guid Title, List<(Guid VendorId, string Key, string Name, Browser Vendor, string Email)> Vendors);
}
