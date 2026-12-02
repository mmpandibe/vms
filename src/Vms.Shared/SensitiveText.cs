using System.Text.RegularExpressions;

namespace Vms.Shared;

/// <summary>Local rules that find words about special categories of data (AI-10). They only warn. No text leaves the server.</summary>
public static partial class SensitiveText
{
    private static readonly IReadOnlyList<(string Code, Regex Words)> Rules =
    [
        ("health", Health()), ("belief", Belief()), ("origin", Origin()), ("politics", Politics()), ("intimate", Intimate()), ("number", Number()),
    ];

    /// <summary>The kinds that were found.</summary>
    public static IReadOnlyList<string> Find(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return [.. Rules.Where(r => r.Words.IsMatch(text)).Select(r => r.Code)];
    }

    [GeneratedRegex(@"\b(ill|illness|sick|sickness|disease|diagnos\w*|cancer|diabet\w*|depress\w*|anxiety|disab\w*|pregnan\w*|surgery|hospital\w*|medic(al|ation|ine)|therap(y|ist)|covid\w*|mental health|handicap\w*)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Health();

    [GeneratedRegex(@"\b(religio\w*|hindu\w*|muslim\w*|islam\w*|christian\w*|catholic\w*|jewish|buddhis\w*|sikh\w*|atheis\w*|church|mosque|temple)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Belief();

    [GeneratedRegex(@"\b(caste|ethnic\w*|racial|race|tribe|tribal|skin colou?r)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Origin();

    [GeneratedRegex(@"\b(political party|politics|trade union|union member\w*)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Politics();

    [GeneratedRegex(@"\b(gay|lesbian|bisexual|transgender|sexual\w*|divorc\w*)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Intimate();

    /// <summary>PAN, Aadhaar and long account numbers.</summary>
    [GeneratedRegex(@"\b([A-Z]{5}[0-9]{4}[A-Z]|[2-9][0-9]{3}[ -]?[0-9]{4}[ -]?[0-9]{4}|[0-9]{11,18})\b")]
    private static partial Regex Number();
}
