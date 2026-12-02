using System.Reflection;
using System.Text.RegularExpressions;
using Vms.Api;
using Vms.Security;
using Xunit;

namespace Vms.ArchitectureTests;

/// <summary>Keeps code and the draft schema to the PII rules: Enc is encrypted binary, Fp is a 32-byte fingerprint.</summary>
public partial class PiiNamingTests
{
    [Fact]
    public void Properties_ending_in_Enc_hold_encrypted_values_and_nothing_else_does()
    {
        var properties = Modules.All.SelectMany(m => m.GetType().Assembly.GetTypes())
            .Where(t => t.GetCustomAttribute<System.Runtime.CompilerServices.CompilerGeneratedAttribute>() is null)
            .SelectMany(t => t.GetProperties(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance));
        foreach (var p in properties)
        {
            Assert.Equal(p.PropertyType == typeof(EncryptedValue), p.GetCustomAttribute<PiiAttribute>() is not null);
            Assert.Equal(p.Name.EndsWith("Enc", StringComparison.Ordinal), p.PropertyType == typeof(EncryptedValue));
        }
    }

    [Fact]
    public void Draft_schema_keeps_Enc_and_Fp_columns_binary()
    {
        var sql = File.ReadAllText(Path.Combine(ModuleTests.Root(), "docs", "04-database", "schema-draft.sql"));
        var columns = Column().Matches(sql);
        Assert.NotEmpty(columns);
        foreach (Match c in columns)
        {
            var type = c.Groups["type"].Value;
            Assert.StartsWith(c.Groups["name"].Value.EndsWith("Enc", StringComparison.Ordinal) ? "varbinary" : "binary(32)", type, StringComparison.Ordinal);
        }
    }

    [GeneratedRegex(@"^\s+\[(?<name>\w+(?:Enc|Fp))\] (?<type>\S+)", RegexOptions.Multiline)]
    private static partial Regex Column();
}
