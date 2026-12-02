using System.Globalization;

namespace Vms.Onboarding.Application;

internal sealed record TermLine(string Label, string Value);

/// <summary>Placeholders until the approved MSA and SOW arrive (O-03).</summary>
internal static class ContractTexts
{
    public const string Version = "placeholder-1";

    private const string Notice = "This text is not approved. The legal text replaces it before real data is used.";

    public static string Msa(string name, string address, DateTimeOffset date) => string.Join(
        "\n",
        "PLACEHOLDER MASTER SERVICE AGREEMENT (MSA)",
        string.Empty,
        Notice,
        string.Empty,
        "Between: The company",
        "And: " + name,
        "Address: " + address,
        "Date: " + Day(date),
        string.Empty,
        "The vendor works for the company as an independent contractor. Each service, its rate and its payment terms are agreed in a statement of work (SOW). The signed NDA applies to all work.");

    public static string Sow(string name, string address, string service, IEnumerable<TermLine> terms, DateTimeOffset date) => string.Join(
        "\n",
        [
            "PLACEHOLDER STATEMENT OF WORK (SOW)",
            string.Empty,
            Notice,
            string.Empty,
            "Between: The company",
            "And: " + name,
            "Address: " + address,
            "Date: " + Day(date),
            string.Empty,
            "Service: " + service,
            .. terms.Select(t => t.Label + ": " + t.Value),
            string.Empty,
            "This statement of work is part of the master service agreement.",
        ]);

    private static string Day(DateTimeOffset date) => date.ToString("dd-MMM-yyyy", CultureInfo.InvariantCulture);
}
