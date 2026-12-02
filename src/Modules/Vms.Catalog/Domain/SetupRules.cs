using System.Text.RegularExpressions;

namespace Vms.Catalog.Domain;

/// <summary>What fits together in an allocation rule and in an upload rule.</summary>
public static partial class SetupRules
{
    /// <summary>File types that jobs may use. Others are added on request.</summary>
    public static readonly IReadOnlyList<string> FileTypes = ["docx", "pdf", "xlsx", "pptx", "xml", "tex", "epub", "zip", "png", "jpg"];

    public const long Megabyte = 1024 * 1024;
    public const int MaxMegabytes = 100;

    /// <summary>The problem code, or null.</summary>
    public static string? RuleProblem(string? mode, string? pool, string? method, string? qc, int? qcEvery, int vendors, int differentVendors)
    {
        var fits = (mode, pool, method) switch
        {
            ("auto", "open", "performance") => vendors == 0,
            ("auto", "dedicated", "round-robin" or "primary-secondary") => true,
            ("manual", "dedicated", "by-hand") => true,
            _ => false,
        };
        if (!fits)
        {
            return "rule";
        }

        if ((mode == "auto" && pool == "dedicated" && vendors == 0) || vendors > 50 || vendors != differentVendors)
        {
            return "rule-vendors";
        }

        return qc switch
        {
            "none" or "all" => qcEvery is null ? null : "qc",
            "random" or "every" => qcEvery is >= 2 and <= 100 ? null : "qc",
            _ => "qc",
        };
    }

    /// <summary>A pattern holds {code} once and may hold * for any text.</summary>
    public static bool IsPattern(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return value.Length <= 100 && Pattern().IsMatch(value) && value.Split("{code}").Length == 2;
    }

    public static bool IsCode(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return Code().IsMatch(value);
    }

    [GeneratedRegex(@"^(?:[A-Za-z0-9 _.*-]|\{code\})+$")]
    private static partial Regex Pattern();

    [GeneratedRegex("^[A-Z0-9][A-Z0-9_-]{1,39}$")]
    private static partial Regex Code();
}
