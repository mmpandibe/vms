using System.Text.RegularExpressions;

namespace Vms.Vendors.Domain;

/// <summary>Formats of Indian tax details. Nothing is checked with an outside service (O-09).</summary>
public static partial class TaxRules
{
    public static string Clean(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return string.Concat(value.Where(c => !char.IsWhiteSpace(c) && c != '-')).ToUpperInvariant();
    }

    /// <summary>The fourth character says who holds the PAN: P is a person.</summary>
    public static string? PanProblem(string pan, string kind) =>
        !Pan().IsMatch(pan) ? "pan" : kind == "company" ? pan[3] == 'P' ? "pan-company" : null : pan[3] == 'P' ? null : "pan-person";

    public static string? AadhaarProblem(string value) => Aadhaar().IsMatch(value) ? null : "aadhaar";

    public static string? GstinProblem(string value, string? pan) => !Gstin().IsMatch(value) ? "gstin" : pan is { Length: > 0 } && value[2..12] != pan ? "gstin-pan" : null;

    [GeneratedRegex("^[A-Z]{3}[PCHFATBLJG][A-Z][0-9]{4}[A-Z]$")]
    private static partial Regex Pan();

    [GeneratedRegex("^[2-9][0-9]{11}$")]
    private static partial Regex Aadhaar();

    [GeneratedRegex("^[0-9]{2}[A-Z]{5}[0-9]{4}[A-Z][0-9A-Z]Z[0-9A-Z]$")]
    private static partial Regex Gstin();
}
