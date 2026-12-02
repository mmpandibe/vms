using System.Text.RegularExpressions;
using Xunit;

namespace Vms.IntegrationTests;

/// <summary>Longer ways that several tests need.</summary>
internal static partial class Flows
{
    /// <summary>A vendor on the active roster of this unit: invited directly, without questions, contract and bank details.</summary>
    public static async Task<(Guid VendorId, string Key, string Name, Browser Vendor, string Email)> RosterVendorAsync(this ApiFixture app, Browser bu, Guid unit, string service = "GR", decimal perDay = 30)
    {
        var email = $"roster-{Guid.NewGuid():N}@example.test";
        (await bu.PostAsync("/api/invitations", new { route = "direct", kind = "individual", name = "Asha Sample", email, service, unitId = unit, customerChecked = true, shortForm = true, needsContract = false, needsBank = false })).EnsureSuccessStatusCode();
        var m = Link().Match(app.Mails(email).Single());
        var open = app.NewBrowser();
        await open.StartAsync();
        (await open.PostAsync("/api/invitations/answer/accept", new { id = Guid.Parse(m.Groups[1].Value), key = m.Groups[2].Value })).EnsureSuccessStatusCode();
        var name = "Vendor" + Guid.NewGuid().ToString("N")[..12];
        var (_, password) = await app.NewAccountAsync(country: "GB", email: email);
        var b = await app.SignedInAsync(email, password);
        var fields = new Dictionary<string, string>
        {
            ["firstName"] = "Asha", ["lastName"] = name, ["adult"] = "yes", ["mobile"] = "+44 20 7946 0000", ["street"] = "1 Sample Street", ["pinCode"] = "N1", ["experienceYears"] = "8",
            ["platforms"] = "Word", ["specializations"] = "Science", ["workType"] = "PART", ["languages"] = "English",
        };
        (await b.PutAsync("/api/registration/fields", new { fields = fields.Select(f => new { name = f.Key, value = f.Value }) })).EnsureSuccessStatusCode();
        (await b.PostAsync("/api/registration/submit", new { declared = true })).EnsureSuccessStatusCode();
        var units = (await Browser.JsonAsync(await b.GetAsync("/api/capacity"))).GetProperty("services")[0].GetProperty("units")[0].GetProperty("code").GetString();
        (await b.PutAsync("/api/capacity/" + service, new { unit = units, perDay })).EnsureSuccessStatusCode();
        var row = Assert.Single(await SqlFixture.QueryAsync(app.Sql.Data, $"SELECT VendorId, RecordKey, State FROM [onboarding].[Application] WHERE UserId='{await app.UserIdAsync(email)}'"));
        Assert.Equal("Active", row[2]);
        return ((Guid)row[0]!, (string)row[1]!, name, b, email);
    }

    [GeneratedRegex("/invitation#id=([0-9a-f-]{36})&key=([0-9a-f]+)")]
    private static partial Regex Link();
}
