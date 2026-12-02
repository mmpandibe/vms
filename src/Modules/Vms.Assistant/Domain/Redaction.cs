using System.Text;
using System.Text.RegularExpressions;

namespace Vms.Assistant.Domain;

/// <summary>
/// Removes values that must never go to an AI agent. Rules can miss something, so the person is asked
/// to leave such values out, and the notice says so (AIR-06).
/// </summary>
public static partial class Redaction
{
    public const string Mark = "[removed]";

    public static (string Text, IReadOnlyDictionary<string, int> Removed) Clean(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var removed = new SortedDictionary<string, int>(StringComparer.Ordinal);

        // Other digits, such as Devanagari or full-width ones, look the same to the rules.
        var clean = Plain(text);
        clean = Remove(clean, "gstin", Gstin());
        clean = Remove(clean, "pan", Pan());
        clean = Remove(clean, "iban", Iban());
        clean = Remove(clean, "passport", Passport());
        clean = Remove(clean, "account", Account());
        clean = Remove(clean, "ifsc", Ifsc());
        clean = Remove(clean, "ssn", Ssn());
        clean = Card().Replace(clean, m => Luhn(m.Value) ? Count("card") : m.Value);
        clean = Remove(clean, "aadhaar", Aadhaar());
        clean = Remove(clean, "birth", Birth());
        clean = Remove(clean, "gender", Gender());
        return (clean, removed);

        string Remove(string from, string kind, Regex rule) => rule.Replace(from, _ => Count(kind));

        string Count(string kind)
        {
            removed[kind] = removed.GetValueOrDefault(kind) + 1;
            return Mark;
        }
    }

    private static string Plain(string text)
    {
        var result = new StringBuilder(text.Length);
        foreach (var c in text)
        {
            if (char.IsDigit(c) && !char.IsAsciiDigit(c))
            {
                result.Append((int)char.GetNumericValue(c));
            }
            else if (char.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.Format)
            {
                // Invisible characters could split a number.
                result.Append(c is '\u00A0' or '\u202F' or '\u2009' ? ' ' : c is '\u2010' or '\u2011' or '\u2012' or '\u2013' ? '-' : c);
            }
        }

        return result.ToString();
    }

    private static bool Luhn(string value)
    {
        var sum = 0;
        var twice = false;
        foreach (var c in value.Where(char.IsAsciiDigit).Reverse())
        {
            var n = c - '0';
            if (twice)
            {
                n = n > 4 ? (n * 2) - 9 : n * 2;
            }

            sum += n;
            twice = !twice;
        }

        return sum % 10 == 0;
    }

    [GeneratedRegex(@"\b[0-9]{2}[A-Z]{5}[0-9]{4}[A-Z][0-9A-Z]Z[0-9A-Z]\b", RegexOptions.IgnoreCase)]
    private static partial Regex Gstin();

    [GeneratedRegex(@"\b[A-Z]{5}[ -]?[0-9]{4}[ -]?[A-Z]\b", RegexOptions.IgnoreCase)]
    private static partial Regex Pan();

    [GeneratedRegex(@"\b[A-Z]{2}[0-9]{2}(?: ?[A-Z0-9]{4}){3,7}(?: ?[A-Z0-9]{1,3})?\b")]
    private static partial Regex Iban();

    [GeneratedRegex(@"(?i)(?<=passport[^\n]{0,20}?)\b[A-Z]{1,2}[0-9]{6,8}\b")]
    private static partial Regex Passport();

    [GeneratedRegex(@"(?i)(?<=\b(?:account|a/c|acct)\b[^\n0-9]{0,25})[0-9][0-9 -]{5,20}[0-9]\b")]
    private static partial Regex Account();

    [GeneratedRegex(@"\b[A-Z]{4}0[A-Z0-9]{6}\b", RegexOptions.IgnoreCase)]
    private static partial Regex Ifsc();

    [GeneratedRegex(@"\b[0-9]{3}-[0-9]{2}-[0-9]{4}\b")]
    private static partial Regex Ssn();

    [GeneratedRegex(@"(?<![+0-9])\b[0-9](?:[ -]?[0-9]){12,18}\b")]
    private static partial Regex Card();

    [GeneratedRegex(@"(?<![+0-9-])\b[2-9][0-9]{3}[ -]?[0-9]{4}[ -]?[0-9]{4}\b")]
    private static partial Regex Aadhaar();

    [GeneratedRegex(@"(?im)^.*\b(?:date of birth|birth ?date|d\.?o\.?b\.?|born on|born)\b.*$")]
    private static partial Regex Birth();

    [GeneratedRegex(@"(?im)\b(?:gender|sex)\b[ \t]*[:\-][^\n]*$")]
    private static partial Regex Gender();
}
