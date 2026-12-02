using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using Xunit;

namespace Vms.IntegrationTests;

/// <summary>Customers, titles, vendor scope and rules.</summary>
public sealed class SetupTests(ApiFixture app) : IClassFixture<ApiFixture>
{
    [Fact]
    public async Task A_BU_Head_sets_up_a_customer_of_the_own_unit()
    {
        var c = await CaseAsync();
        var otherUnit = await app.UnitAsync();
        Assert.Equal("unit-choose", await ErrorAsync(await c.Bu.PostAsync("/api/customers", new { code = NewCode(), name = "Sample Press", unitId = otherUnit }), "unit"));
        Assert.Equal("setup-code", await ErrorAsync(await c.Bu.PostAsync("/api/customers", new { code = "a b", name = "Sample Press", unitId = c.Unit }), "code"));
        Assert.Equal("setup-name", await ErrorAsync(await c.Bu.PostAsync("/api/customers", new { code = NewCode(), name = " ", unitId = c.Unit }), "name"));
        Assert.Equal("setup-code-used", await ErrorAsync(await c.Bu.PostAsync("/api/customers", new { code = c.Code.ToLowerInvariant(), name = "Sample Press", unitId = c.Unit }), "code"));
        var (other, _, _) = await app.StaffAsync("BuHead", otherUnit);
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync($"/api/customers/{c.Customer}")).StatusCode);
        Assert.Empty((await Browser.JsonAsync(await other.GetAsync("/api/customers"))).GetProperty("customers").EnumerateArray());
        Assert.Equal("not-found", await Browser.CodeAsync(await other.PutAsync($"/api/customers/{c.Customer}", new { name = "Taken", isActive = true })));
        Assert.Equal("not-found", await Browser.CodeAsync(await other.PostAsync($"/api/customers/{c.Customer}/titles", Body(c))));

        var detail = await CustomerAsync(c.Bu, c.Customer);
        Assert.Equal("changed-elsewhere", await Browser.CodeAsync(await c.Bu.PutAsync($"/api/customers/{c.Customer}", new { name = "New name", isActive = true, version = "old" })));
        Assert.Equal(HttpStatusCode.NoContent, (await c.Bu.PutAsync($"/api/customers/{c.Customer}", new { name = "New name", isActive = false, version = detail.GetProperty("version").GetString() })).StatusCode);
        detail = await CustomerAsync(c.Bu, c.Customer);
        Assert.Equal("New name", detail.GetProperty("name").GetString());
        Assert.False(detail.GetProperty("isActive").GetBoolean());
    }

    [Fact]
    public async Task Readers_see_and_do_not_change()
    {
        var c = await CaseAsync();
        var (ceo, _, _) = await app.StaffAsync("CEO");
        var (manager, _, _) = await app.StaffAsync("Manager", c.Unit);
        foreach (var b in new[] { ceo, manager })
        {
            Assert.False((await CustomerAsync(b, c.Customer)).GetProperty("mayManage").GetBoolean());
            var title = await TitleAsync(b, c.Title);
            Assert.False(title.GetProperty("mayManage").GetBoolean());
            Assert.Equal(JsonValueKind.Null, title.GetProperty("options").ValueKind);
            Assert.Equal(HttpStatusCode.Forbidden, (await b.PutAsync($"/api/titles/{c.Title}", Body(c))).StatusCode);
        }
    }

    [Fact]
    public async Task Every_title_field_is_checked()
    {
        var c = await CaseAsync();
        var (otherPm, otherPmId, _) = await app.StaffAsync("ProjectManager", await app.UnitAsync());
        Assert.NotNull(otherPm);
        foreach (var (field, value, code) in new (string, JsonNode?, string)[]
        {
            ("activity", "SONG", "choose"), ("code", "x y", "setup-code"), ("name", "", "setup-name"), ("complexity", 4, "choose"), ("pm", otherPmId.ToString(), "choose"), ("pm", null, "choose"),
            ("accountManager", c.PmId.ToString(), "choose"), ("thresholdValue", 0, "threshold"), ("thresholdUnit", null, "threshold"), ("cycle", "YEAR", "choose"), ("alertDays", 31, "alert-days"),
        })
        {
            var body = Body(c);
            body["code"] = NewCode();
            body[field] = value;
            var answer = await c.Bu.PostAsync($"/api/customers/{c.Customer}/titles", body);
            Assert.Equal(code, await ErrorAsync(answer, field.StartsWith("threshold", StringComparison.Ordinal) ? "threshold" : field));
        }

        var used = Body(c);
        used["code"] = c.TitleCode;
        Assert.Equal("setup-code-used", await ErrorAsync(await c.Bu.PostAsync($"/api/customers/{c.Customer}/titles", used), "code"));
    }

    [Fact]
    public async Task The_Project_Manager_changes_the_own_title_but_not_the_people()
    {
        var c = await CaseAsync();
        var (colleague, colleagueId, _) = await app.StaffAsync("ProjectManager", c.Unit);
        var body = Body(c);
        body["version"] = (await TitleAsync(c.Pm, c.Title)).GetProperty("version").GetString();
        body["complexity"] = 3;
        Assert.Equal("not-found", await Browser.CodeAsync(await colleague.PutAsync($"/api/titles/{c.Title}", body)));
        Assert.Equal(HttpStatusCode.NoContent, (await c.Pm.PutAsync($"/api/titles/{c.Title}", body)).StatusCode);
        Assert.Equal("changed-elsewhere", await Browser.CodeAsync(await c.Pm.PutAsync($"/api/titles/{c.Title}", body)));
        body["version"] = (await TitleAsync(c.Pm, c.Title)).GetProperty("version").GetString();
        body["pm"] = colleagueId.ToString();
        Assert.Equal("not-allowed", await Browser.CodeAsync(await c.Pm.PutAsync($"/api/titles/{c.Title}", body)));
        Assert.Equal(HttpStatusCode.NoContent, (await c.Bu.PutAsync($"/api/titles/{c.Title}", body)).StatusCode);
        Assert.Equal("not-found", await Browser.CodeAsync(await c.Pm.PutAsync($"/api/titles/{c.Title}/rules/GR", Rule("manual", "dedicated", "by-hand"))));
        Assert.Equal(HttpStatusCode.NoContent, (await colleague.PutAsync($"/api/titles/{c.Title}/rules/GR", Rule("manual", "dedicated", "by-hand"))).StatusCode);
        Assert.Equal(3, (await TitleAsync(c.Bu, c.Title)).GetProperty("complexity").GetInt32());
    }

    [Fact]
    public async Task A_vendor_works_for_a_customer_only_after_a_BU_Head_added_the_vendor()
    {
        var c = await CaseAsync();
        var mine = await app.RosterVendorAsync(c.Bu, c.Unit);
        var elsewhere = await app.UnitAsync();
        var (otherBu, _, _) = await app.StaffAsync("BuHead", elsewhere);
        var theirs = await app.RosterVendorAsync(otherBu, elsewhere);
        Assert.Equal("vendor-scope", await Browser.CodeAsync(await c.Bu.PutAsync($"/api/titles/{c.Title}/rules/GR", Rule("auto", "dedicated", "round-robin", vendors: [mine.VendorId]))));
        Assert.Equal("choose", await Browser.CodeAsync(await AddAsync(c, theirs.VendorId)));
        Assert.Equal("choose", await Browser.CodeAsync(await c.Bu.PostAsync($"/api/customers/{c.Customer}/vendors", new { vendorId = mine.VendorId, service = "CE" })));
        Assert.Contains(mine.Key, (await CustomerAsync(c.Bu, c.Customer)).GetProperty("candidates").GetRawText(), StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.Forbidden, (await c.Pm.PostAsync($"/api/customers/{c.Customer}/vendors", new { vendorId = mine.VendorId, service = "GR" })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await AddAsync(c, mine.VendorId)).StatusCode);
        Assert.Equal("already", await Browser.CodeAsync(await AddAsync(c, mine.VendorId)));
        var detail = await CustomerAsync(c.Bu, c.Customer);
        Assert.Empty(detail.GetProperty("candidates").EnumerateArray());
        var scope = Assert.Single(detail.GetProperty("vendors").EnumerateArray());
        Assert.EndsWith(mine.Name, scope.GetProperty("name").GetString(), StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.NoContent, (await c.Pm.PutAsync($"/api/titles/{c.Title}/rules/GR", Rule("auto", "dedicated", "round-robin", vendors: [mine.VendorId]))).StatusCode);

        // A vendor of a current rule stays. After a new rule without this vendor it can go.
        var path = $"/api/customers/{c.Customer}/vendors/{scope.GetProperty("id").GetGuid()}";
        Assert.Equal("vendor-used", await Browser.CodeAsync(await c.Bu.DeleteAsync(path)));
        Assert.Equal(HttpStatusCode.NoContent, (await c.Pm.PutAsync($"/api/titles/{c.Title}/rules/GR", Rule("auto", "open", "performance", version: 1))).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await c.Bu.DeleteAsync(path)).StatusCode);
        Assert.Equal("not-found", await Browser.CodeAsync(await c.Bu.DeleteAsync(path)));
    }

    [Fact]
    public async Task Rules_fit_together_and_every_save_is_a_new_version()
    {
        var c = await CaseAsync();
        var one = await app.RosterVendorAsync(c.Bu, c.Unit);
        var two = await app.RosterVendorAsync(c.Bu, c.Unit);
        await AddAsync(c, one.VendorId);
        await AddAsync(c, two.VendorId);
        var path = $"/api/titles/{c.Title}/rules/GR";
        foreach (var (rule, code) in new (object, string)[]
        {
            (Rule("manual", "open", "performance"), "rule"), (Rule("auto", "open", "round-robin"), "rule"), (Rule("auto", "open", "performance", vendors: [one.VendorId]), "rule"), (Rule("manual", "dedicated", "round-robin"), "rule"),
            (Rule("auto", "dedicated", "round-robin"), "rule-vendors"), (Rule("auto", "dedicated", "round-robin", vendors: [one.VendorId, one.VendorId]), "rule-vendors"),
            (Rule("auto", "open", "performance", qc: "every"), "qc"), (Rule("auto", "open", "performance", qc: "every", every: 1), "qc"), (Rule("auto", "open", "performance", qc: "all", every: 5), "qc"), (Rule("auto", "open", "performance", qc: "some"), "qc"),
        })
        {
            Assert.Equal(code, await Browser.CodeAsync(await c.Pm.PutAsync(path, rule)));
        }

        Assert.Equal("not-found", await Browser.CodeAsync(await c.Pm.PutAsync($"/api/titles/{c.Title}/rules/XX", Rule("auto", "open", "performance"))));
        Assert.Equal(HttpStatusCode.NoContent, (await c.Pm.PutAsync(path, Rule("auto", "dedicated", "primary-secondary", "every", 5, [two.VendorId, one.VendorId]))).StatusCode);
        Assert.Equal("changed-elsewhere", await Browser.CodeAsync(await c.Bu.PutAsync(path, Rule("auto", "open", "performance"))));
        Assert.Equal(HttpStatusCode.NoContent, (await c.Bu.PutAsync(path, Rule("auto", "dedicated", "round-robin", "random", 10, [one.VendorId], 1))).StatusCode);
        var service = (await TitleAsync(c.Pm, c.Title)).GetProperty("services").EnumerateArray().Single(s => s.GetProperty("code").GetString() == "GR");
        Assert.Equal(2, service.GetProperty("rule").GetProperty("version").GetInt32());
        var before = Assert.Single(service.GetProperty("history").EnumerateArray());
        Assert.Equal([two.VendorId, one.VendorId], before.GetProperty("vendors").EnumerateArray().Select(v => v.GetProperty("vendorId").GetGuid()));
        Assert.Equal(5, before.GetProperty("qcEvery").GetInt32());
        Assert.NotEqual(JsonValueKind.Null, before.GetProperty("effectiveTo").ValueKind);

        // Two people save at the same time: one wins.
        var answers = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => c.Pm.PutAsync(path, Rule("auto", "open", "performance", version: 2))));
        Assert.Single(answers, a => a.StatusCode == HttpStatusCode.NoContent);
        Assert.Equal(3, answers.Count(a => a.StatusCode == HttpStatusCode.Conflict));
    }

    [Fact]
    public async Task Upload_rules_come_from_the_document_until_somebody_saves_another()
    {
        var c = await CaseAsync();
        JsonElement Of(JsonElement view, string list) => view.GetProperty(list).EnumerateArray().Single(u => u.GetProperty("code").GetString() == "EP");
        var first = Of(await CustomerAsync(c.Bu, c.Customer), "uploadRules");
        Assert.Equal("{code}_pred", first.GetProperty("pattern").GetString());
        Assert.Equal("document", first.GetProperty("source").GetString());
        var own = $"/api/customers/{c.Customer}/upload-rules/EP";
        Assert.Equal("pattern", await Browser.CodeAsync(await c.Bu.PutAsync(own, Upload("no code", 5, "pdf"))));
        Assert.Equal("pattern", await Browser.CodeAsync(await c.Bu.PutAsync(own, Upload("{code}{code}", 5, "pdf"))));
        Assert.Equal("pattern", await Browser.CodeAsync(await c.Bu.PutAsync(own, Upload("../{code}", 5, "pdf"))));
        Assert.Equal("types", await Browser.CodeAsync(await c.Bu.PutAsync(own, Upload("{code}", 5, "exe"))));
        Assert.Equal("max-size", await Browser.CodeAsync(await c.Bu.PutAsync(own, Upload("{code}", 101, "pdf"))));
        Assert.Equal(HttpStatusCode.NoContent, (await c.Bu.PutAsync(own, Upload("{code}_final*", 5, "pdf", "docx"))).StatusCode);
        Assert.Equal("customer", Of(await CustomerAsync(c.Bu, c.Customer), "uploadRules").GetProperty("source").GetString());
        Assert.Equal(HttpStatusCode.NoContent, (await c.Bu.PutAsync("/api/upload-rules/EP", Upload("{code}_all", 50, "pdf"))).StatusCode);
        Assert.Equal("{code}_final*", Of(await CustomerAsync(c.Bu, c.Customer), "uploadRules").GetProperty("pattern").GetString());
        Assert.Equal("{code}_all", Of(await Browser.JsonAsync(await c.Pm.GetAsync("/api/upload-rules")), "rules").GetProperty("pattern").GetString());
        Assert.Equal(HttpStatusCode.NoContent, (await c.Bu.DeleteAsync(own)).StatusCode);
        Assert.Equal("{code}_all", Of(await CustomerAsync(c.Bu, c.Customer), "uploadRules").GetProperty("pattern").GetString());
        Assert.Equal(HttpStatusCode.Forbidden, (await c.Pm.PutAsync("/api/upload-rules/EP", Upload("{code}", 5, "pdf"))).StatusCode);
    }

    private static string NewCode() => "C-" + Guid.NewGuid().ToString("N")[..12].ToUpperInvariant();

    private static JsonObject Body(Case c) => new()
    {
        ["activity"] = "JOURNAL", ["code"] = c.TitleCode, ["name"] = "Sample Journal", ["complexity"] = 2, ["pm"] = c.PmId.ToString(), ["accountManager"] = null, ["thresholdUnit"] = "WORD", ["thresholdValue"] = 8000,
        ["isActive"] = true, ["cycle"] = "MONTH", ["alertDays"] = 1, ["version"] = null,
    };

    private static object Rule(string mode, string pool, string method, string qc = "none", int? every = null, Guid[]? vendors = null, int version = 0) => new { mode, pool, method, qc, qcEvery = every, vendors = vendors ?? [], version };

    private static object Upload(string pattern, int maxMegabytes, params string[] types) => new { pattern, types, maxMegabytes };

    private static async Task<JsonElement> CustomerAsync(Browser b, Guid id) => await Browser.JsonAsync(await b.GetAsync($"/api/customers/{id}"));

    private static async Task<JsonElement> TitleAsync(Browser b, Guid id) => await Browser.JsonAsync(await b.GetAsync($"/api/titles/{id}"));

    private static async Task<string?> ErrorAsync(HttpResponseMessage answer, string field) => (await Browser.JsonAsync(answer)).GetProperty("errors").GetProperty(field)[0].GetString();

    private static Task<HttpResponseMessage> AddAsync(Case c, Guid vendor) => c.Bu.PostAsync($"/api/customers/{c.Customer}/vendors", new { vendorId = vendor, service = "GR" });

    /// <summary>A customer with one title.</summary>
    private async Task<Case> CaseAsync()
    {
        var unit = await app.UnitAsync();
        var (bu, _, _) = await app.StaffAsync("BuHead", unit);
        var (pm, pmId, _) = await app.StaffAsync("ProjectManager", unit);
        var code = NewCode();
        var customer = (await Browser.JsonAsync(await bu.PostAsync("/api/customers", new { code, name = "Sample Press", unitId = unit }))).GetProperty("id").GetGuid();
        var c = new Case(unit, bu, pm, pmId, customer, code, Guid.Empty, NewCode());
        var title = (await Browser.JsonAsync(await bu.PostAsync($"/api/customers/{customer}/titles", Body(c)))).GetProperty("id").GetGuid();
        return c with { Title = title };
    }

    private sealed record Case(Guid Unit, Browser Bu, Browser Pm, Guid PmId, Guid Customer, string Code, Guid Title, string TitleCode);
}
