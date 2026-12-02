namespace Vms.Security;

/// <summary>Partial values for people who may not see the whole value.</summary>
public static class Masks
{
    public static string Email(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        var at = value.LastIndexOf('@');
        return at < 1 ? "***" : value[..1] + "***" + value[at..];
    }

    public static string LastFour(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        var plain = string.Concat(value.Where(char.IsLetterOrDigit));
        return plain.Length <= 4 ? "****" : "****" + plain[^4..];
    }

    public static string Pan(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return value.Length == 10 ? "XXXXX" + value[5..9] + "X" : "XXXXXXXXXX";
    }

    public static string Aadhaar(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        var digits = string.Concat(value.Where(char.IsAsciiDigit));
        return digits.Length == 12 ? "XXXX-XXXX-" + digits[8..] : "XXXX-XXXX-XXXX";
    }
}
