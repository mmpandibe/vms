using System.Net;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Vms.Contracts;
using Xunit;

namespace Vms.IntegrationTests;

/// <summary>Lists and holidays that the Technology Admin edits.</summary>
public sealed class ListTests(ApiFixture app) : IClassFixture<ApiFixture>
{
    [Fact]
    public async Task Items_are_added_renamed_and_retired_but_keep_their_name()
    {
        var (admin, _, _) = await app.StaffAsync("TechnologyAdmin");
        var lists = app.Services.GetRequiredService<ICodeLists>();
        Assert.Equal(HttpStatusCode.NoContent, (await admin.PostAsync("/api/lists/currencies", new { code = "jpy", name = "Japanese yen" })).StatusCode);
        Assert.Contains(lists.Get("currencies"), c => c is { Code: "JPY", Name: "Japanese yen" });
        Assert.Equal("item-used", await Browser.CodeAsync(await admin.PostAsync("/api/lists/currencies", new { code = "JPY", name = "Yen" })));
        Assert.Equal("item-used", await Browser.CodeAsync(await admin.PostAsync("/api/lists/currencies", new { code = "JP2", name = "japanese YEN" })));
        Assert.Equal("item-code", await Browser.CodeAsync(await admin.PostAsync("/api/lists/currencies", new { code = "a b", name = "Other money" })));
        Assert.Equal("setup-name", await Browser.CodeAsync(await admin.PostAsync("/api/lists/currencies", new { code = "AB", name = "One, two" })));
        Assert.Equal("not-found", await Browser.CodeAsync(await admin.PostAsync("/api/lists/absenceReasons", new { code = "SICK", name = "Sick" })));
        Assert.Equal(HttpStatusCode.NoContent, (await admin.PutAsync("/api/lists/currencies", new { code = "GBP", name = "British pound", isActive = false })).StatusCode);
        Assert.DoesNotContain(lists.Get("currencies"), c => c.Code == "GBP");
        Assert.Equal("British pound", lists.Name("currencies", "GBP"));
        Assert.Equal(HttpStatusCode.NoContent, (await admin.PutAsync("/api/lists/currencies", new { code = "GBP", name = "Pound sterling", isActive = true })).StatusCode);
        Assert.Contains(lists.Get("currencies"), c => c.Code == "GBP");

        // Platforms are named by their text, and "Other" stays as it is and where it is.
        Assert.Equal(HttpStatusCode.NoContent, (await admin.PostAsync("/api/lists/platforms", new { name = "InDesign" })).StatusCode);
        Assert.Contains(lists.Get("platforms"), p => p.Code == "InDesign");
        Assert.Equal("OTHER", lists.Get("platforms")[^1].Code);
        Assert.Equal("item-fixed", await Browser.CodeAsync(await admin.PutAsync("/api/lists/platforms", new { code = "OTHER", name = "Something", isActive = true })));
        Assert.Equal("not-found", await Browser.CodeAsync(await admin.PutAsync("/api/lists/platforms", new { code = "None", name = "Something", isActive = true })));
        Assert.NotEmpty(await SqlFixture.QueryAsync(app.Sql.Data, "SELECT 1 FROM [audit].[Entry] WHERE ActionCode='list.change' AND PurposeCode='currencies'"));
    }

    [Fact]
    public async Task A_new_service_can_be_used_everywhere_and_has_its_own_units()
    {
        var (admin, _, _) = await app.StaffAsync("TechnologyAdmin");
        var unit = await app.UnitAsync();
        var (bu, _, _) = await app.StaffAsync("BuHead", unit);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.PostAsync("/api/lists/services", new { code = "TRANS", name = "Translation" })).StatusCode);
        Assert.Equal("units-choose", await Browser.CodeAsync(await admin.PutAsync("/api/lists/TRANS/units", new { capacity = Array.Empty<string>(), billing = new List<string> { "WORD" } })));
        Assert.Equal("units-choose", await Browser.CodeAsync(await admin.PutAsync("/api/lists/TRANS/units", new { capacity = new List<string> { "MILE" }, billing = new List<string> { "WORD" } })));
        Assert.Equal("not-found", await Browser.CodeAsync(await admin.PutAsync("/api/lists/NONE/units", new { capacity = new List<string> { "WORD" }, billing = new List<string> { "WORD" } })));
        Assert.Equal(HttpStatusCode.NoContent, (await admin.PutAsync("/api/lists/TRANS/units", new { capacity = new List<string> { "WORD" }, billing = new List<string> { "WORD", "HOUR" } })).StatusCode);
        var vendor = await app.RosterVendorAsync(bu, unit, "TRANS", 2500);
        var row = (await Browser.JsonAsync(await bu.PostAsync("/api/roster/search", new { text = vendor.Name }))).GetProperty("vendors")[0];
        Assert.Equal("Translation", row.GetProperty("service").GetString());
        Assert.Equal("Words", row.GetProperty("capacity").GetProperty("unitName").GetString());

        // Retired: no longer offered, but known by its name.
        Assert.Equal(HttpStatusCode.NoContent, (await admin.PutAsync("/api/lists/services", new { code = "TRANS", name = "Translation", isActive = false })).StatusCode);
        row = (await Browser.JsonAsync(await bu.PostAsync("/api/roster/search", new { text = vendor.Name }))).GetProperty("vendors")[0];
        Assert.Equal("Translation", row.GetProperty("service").GetString());
        var services = (await Browser.JsonAsync(await bu.GetAsync("/api/jobs/options"))).GetProperty("services").EnumerateArray().Select(s => s.GetProperty("code").GetString());
        Assert.DoesNotContain("TRANS", services);
    }

    [Fact]
    public async Task Holidays_move_the_working_days()
    {
        var (admin, _, _) = await app.StaffAsync("TechnologyAdmin");
        var calendar = app.Services.GetRequiredService<IWorkCalendar>();
        var day = calendar.DayOf(app.Clock.GetUtcNow().UtcDateTime).AddDays(30);
        while (day.DayOfWeek != DayOfWeek.Wednesday)
        {
            day = day.AddDays(1);
        }

        Assert.True(calendar.IsWorkingDay(day));
        Assert.Equal(HttpStatusCode.NoContent, (await admin.PostAsync("/api/holidays", new { date = day, name = "Sample day" })).StatusCode);
        Assert.False(calendar.IsWorkingDay(day));
        Assert.Equal(day.AddDays(1), calendar.DayOf(calendar.AddWorkingDays(calendar.EndOf(day.AddDays(-1)), 1)));
        Assert.Equal("holiday-used", await Browser.CodeAsync(await admin.PostAsync("/api/holidays", new { date = day, name = "Again" })));
        Assert.Equal("date", await Browser.CodeAsync(await admin.PostAsync("/api/holidays", new { date = day.AddYears(4), name = "Far away" })));
        var found = (await Browser.JsonAsync(await admin.GetAsync("/api/lists"))).GetProperty("holidays").EnumerateArray().Single(h => h.GetProperty("date").GetString() == day.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture));
        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync($"/api/holidays/{found.GetProperty("id").GetGuid()}")).StatusCode);
        Assert.True(calendar.IsWorkingDay(day));
        Assert.Equal(JsonValueKind.Array, (await Browser.JsonAsync(await admin.GetAsync("/api/lists"))).GetProperty("lists").ValueKind);
    }
}
