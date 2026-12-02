using System.Text.RegularExpressions;

namespace Vms.Work.Domain;

/// <summary>Checks the name and type of a result by the upload rule (ALC-11).</summary>
public static class ResultName
{
    /// <summary>The problem code, or null.</summary>
    public static string? Problem(string? fileName, string article, string pattern, IReadOnlyCollection<string> types)
    {
        ArgumentNullException.ThrowIfNull(article);
        ArgumentNullException.ThrowIfNull(pattern);
        ArgumentNullException.ThrowIfNull(types);
        var type = Path.GetExtension(fileName ?? string.Empty).TrimStart('.').ToLowerInvariant();
        if (!types.Contains(type == "jpeg" ? "jpg" : type))
        {
            return "result-type";
        }

        var expression = "^" + string.Concat(pattern.Split("{code}").Select((part, i) => (i > 0 ? Regex.Escape(article) : string.Empty) + Regex.Escape(part).Replace("\\*", ".*", StringComparison.Ordinal))) + "$";
        return Regex.IsMatch(Path.GetFileNameWithoutExtension(fileName!), expression, RegexOptions.IgnoreCase | RegexOptions.NonBacktracking) ? null : "result-name";
    }
}
