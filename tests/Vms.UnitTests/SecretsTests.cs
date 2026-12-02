using System.Text.RegularExpressions;
using Xunit;

namespace Vms.UnitTests;

/// <summary>ISO 27001 8.9 and 8.28: no secrets in the code or the settings that are shipped.</summary>
public sealed partial class SecretsTests
{
    private static readonly string[] Skipped = ["bin", "obj", "node_modules", "dist", "TestResults", "test-results", ".git", ".angular", "Migrations"];

    private static readonly string[] Types = [".cs", ".ts", ".json", ".ps1", ".md", ".html", ".csproj", ".props", ".config", ".mjs"];

    [Fact]
    public void No_keys_or_passwords_are_in_the_files()
    {
        var root = Root();
        var found = new List<string>();
        foreach (var file in Files(root))
        {
            var text = File.ReadAllText(file);
            foreach (var rule in Rules())
            {
                if (rule.IsMatch(text))
                {
                    found.Add($"{Path.GetRelativePath(root, file)}: {rule}");
                }
            }
        }

        Assert.Empty(found);
    }

    [Fact]
    public void Shipped_settings_hold_no_connection_strings()
    {
        var api = Path.Combine(Root(), "src", "Vms.Api");
        foreach (var file in Directory.GetFiles(api, "appsettings*.json").Where(f => !f.EndsWith("appsettings.Development.json", StringComparison.Ordinal)))
        {
            Assert.DoesNotContain("Server=", File.ReadAllText(file), StringComparison.OrdinalIgnoreCase);
        }
    }

    private static IEnumerable<Regex> Rules() => [PrivateKey(), Password(), AwsKey(), Bearer()];

    private static IEnumerable<string> Files(string folder)
    {
        foreach (var file in Directory.GetFiles(folder).Where(f => Types.Contains(Path.GetExtension(f)) && new FileInfo(f).Length < 2_000_000))
        {
            yield return file;
        }

        foreach (var sub in Directory.GetDirectories(folder).Where(d => !Skipped.Contains(Path.GetFileName(d))))
        {
            foreach (var file in Files(sub))
            {
                yield return file;
            }
        }
    }

    private static string Root()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Vms.slnx")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("The repository folder was not found.");
    }

    [GeneratedRegex("-----BEGIN (RSA |EC |OPENSSH )?PRIVATE KEY-----")]
    private static partial Regex PrivateKey();

    /// <summary>A password in a connection string, or a password value in settings. Integrated security needs none.</summary>
    [GeneratedRegex(@"(?i)((Server|Data Source)=[^""\n]*(Password|Pwd)=[^;""\n]{2,}|""(password|secret|apiKey)""\s*:\s*""[^""]{6,}"")")]
    private static partial Regex Password();

    [GeneratedRegex("AKIA[0-9A-Z]{16}")]
    private static partial Regex AwsKey();

    [GeneratedRegex(@"(?i)bearer\s+[A-Za-z0-9\-_]{30,}\.[A-Za-z0-9\-_]{10,}")]
    private static partial Regex Bearer();
}
