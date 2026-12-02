using System.Text.RegularExpressions;

namespace Vms.Vendors.Domain;

/// <summary>Checks of bank details by country. Values come in without spaces and in capitals.</summary>
public static partial class BankRules
{
    /// <summary>Which fields a vendor of this country fills in.</summary>
    public static IReadOnlyList<string> Fields(string country) => country switch
    {
        "IN" => ["account", "ifsc"],
        "US" => ["account", "aba"],
        "GB" => ["account", "sortCode"],
        _ => ["iban", "account", "swift", "routing"],
    };

    public static string Clean(string? value) => string.Concat((value ?? string.Empty).Where(c => !char.IsWhiteSpace(c) && c != '-')).ToUpperInvariant();

    /// <summary>Field and problem code.</summary>
    public static IReadOnlyDictionary<string, string> Problems(string country, IReadOnlyDictionary<string, string> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        string Of(string field) => values.GetValueOrDefault(field, string.Empty);
        var problems = new Dictionary<string, string>();
        void Check(string field, bool good)
        {
            if (!good)
            {
                problems[field] = field;
            }
        }

        switch (country)
        {
            case "IN":
                Check("account", Account(9, 18, Of("account")));
                Check("ifsc", Ifsc().IsMatch(Of("ifsc")));
                break;
            case "US":
                Check("account", Account(4, 17, Of("account")));
                Check("aba", IsAba(Of("aba")));
                break;
            case "GB":
                Check("account", Account(8, 8, Of("account")));
                Check("sortCode", Digits(6, 6, Of("sortCode")));
                break;
            default:
                if (Of("iban").Length > 0)
                {
                    Check("iban", IsIban(Of("iban")));
                }
                else
                {
                    Check("account", Other().IsMatch(Of("account")));
                }

                Check("swift", Swift().IsMatch(Of("swift")));
                Check("routing", Of("routing").Length == 0 || Digits(3, 12, Of("routing")));
                break;
        }

        return problems;
    }

    /// <summary>The check digits of an IBAN: modulo 97 is 1.</summary>
    public static bool IsIban(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        if (!Iban().IsMatch(value))
        {
            return false;
        }

        var rest = 0;
        foreach (var c in value[4..] + value[..4])
        {
            rest = char.IsAsciiDigit(c) ? ((rest * 10) + (c - '0')) % 97 : ((rest * 100) + (c - 'A' + 10)) % 97;
        }

        return rest == 1;
    }

    /// <summary>The check digit of an ABA number.</summary>
    public static bool IsAba(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return Digits(9, 9, value) && value.Select((c, i) => (c - '0') * (i % 3) switch { 0 => 3, 1 => 7, _ => 1 }).Sum() is var sum && sum > 0 && sum % 10 == 0;
    }

    private static bool Account(int min, int max, string value) => Digits(min, max, value) && value.Any(c => c != '0');

    private static bool Digits(int min, int max, string value) => value.Length >= min && value.Length <= max && value.All(char.IsAsciiDigit);

    [GeneratedRegex("^[A-Z]{4}0[A-Z0-9]{6}$")]
    private static partial Regex Ifsc();

    [GeneratedRegex("^[A-Z]{2}[0-9]{2}[A-Z0-9]{11,30}$")]
    private static partial Regex Iban();

    [GeneratedRegex("^[A-Z]{6}[A-Z0-9]{2}([A-Z0-9]{3})?$")]
    private static partial Regex Swift();

    [GeneratedRegex("^[A-Z0-9]{4,34}$")]
    private static partial Regex Other();
}
