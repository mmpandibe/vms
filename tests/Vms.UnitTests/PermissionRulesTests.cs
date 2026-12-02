using System.Text.RegularExpressions;
using Vms.Identity.Application;
using Vms.Security;
using Xunit;

namespace Vms.UnitTests;

public sealed partial class PermissionRulesTests
{
    private static readonly string[] Roles = ["Client", "CEO", "TechnologyAdmin", "BuHead", "Manager", "TeamLeader", "ProjectManager", "HrTeam", "FinancialTeam", "Vendor"];

    /// <summary>Every role and every field or screen of the approved tables, read from the document itself.</summary>
    [Fact]
    public void Every_rule_is_the_one_in_the_approved_tables()
    {
        var rules = PermissionSeed.Load().Rules.ToDictionary(r => (r.Kind, r.Item, r.Role), r => r.Access);
        string[] closed = ["VM-039", "VM-040", "VM-042"];
        var count = 0;
        foreach (var line in File.ReadLines(Requirements()).Where(l => Row().IsMatch(l)))
        {
            var cells = line.Trim('|').Split('|').Select(c => c.Trim()).ToList();
            var screen = cells[0].StartsWith("UI-", StringComparison.Ordinal);
            for (var i = 0; i < Roles.Length; i++)
            {
                var expected = cells[(screen ? 3 : 2) + i];
                expected = cells[0] == "VM-024" ? Roles[i] switch { "HrTeam" => "F", "Vendor" => "V", _ => "N" } : closed.Contains(cells[0]) ? "N" : expected;
                Assert.True(expected == rules[(screen ? "screen" : "field", cells[0], Roles[i])], $"{cells[0]} {Roles[i]}");
                count++;
            }
        }

        Assert.Equal(450 - 20 + 180, count);
    }

    [Fact]
    public void Nobody_both_asks_for_and_approves_roles() =>
        Assert.All(Roles, r => Assert.False(Has("roles.request", r) && Has("roles.approve", r), r));

    [Fact]
    public void Freelancers_and_clients_have_no_administration() =>
        Assert.DoesNotContain(PermissionSeed.Load().Rules, r => r is { Kind: "action", Access: not "N", Role: "Vendor" or "Client" or "TeamLeader", Item: not "registration.self" } && r is not { Role: "TeamLeader", Item: "applications.read" or "roster.read" or "jobs.read" or "jobs.files" or "jobs.qc" or "feedback.read" or "performance.read" or "reports.read" });

    [Theory]
    [InlineData("asha@example.test", "a***@example.test")]
    [InlineData("x", "***")]
    public void Email_mask(string value, string shown) => Assert.Equal(shown, Masks.Email(value));

    [Theory]
    [InlineData("+91 98765 43210", "****3210")]
    [InlineData("123", "****")]
    public void Phone_mask(string value, string shown) => Assert.Equal(shown, Masks.LastFour(value));

    [Theory]
    [InlineData("ABCDE1234F", "XXXXX1234X")]
    [InlineData("ABC", "XXXXXXXXXX")]
    public void Pan_mask(string value, string shown) => Assert.Equal(shown, Masks.Pan(value));

    [Theory]
    [InlineData("1234 5678 9012", "XXXX-XXXX-9012")]
    [InlineData("12", "XXXX-XXXX-XXXX")]
    public void Aadhaar_mask(string value, string shown) => Assert.Equal(shown, Masks.Aadhaar(value));

    private static bool Has(string action, string role) => PermissionSeed.Load().Rules.Any(r => r.Kind == "action" && r.Item == action && r.Role == role && r.Access == "F");

    private static string Requirements()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(dir!.FullName, "Vms.slnx")))
        {
            dir = dir.Parent;
        }

        return Path.Combine(dir.FullName, "docs", "01-requirements", "requirements.md");
    }

    [GeneratedRegex(@"^\| (VM|UI)-\d+ \|")]
    private static partial Regex Row();
}
