using System.Globalization;

namespace Vms.Onboarding.Application;

/// <summary>Placeholder until the approved NDA arrives (O-03).</summary>
internal static class NdaText
{
    public const string Version = "placeholder-1";

    public static string For(string name, string address, DateTimeOffset date) => string.Join(
        "\n",
        "PLACEHOLDER NON-DISCLOSURE AGREEMENT",
        string.Empty,
        "This text is not approved. The legal text replaces it before real data is used.",
        string.Empty,
        "Between: The company",
        "And: " + name,
        "Address: " + address,
        "Date: " + date.ToString("dd-MMM-yyyy", CultureInfo.InvariantCulture),
        string.Empty,
        "The vendor keeps confidential all files and information received from the company and its customers, uses them only for the agreed work, and returns or deletes them when asked.");
}
