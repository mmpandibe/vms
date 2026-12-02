using Vms.Contracts;

namespace Vms.Catalog.Application;

/// <summary>Appendix 7 of the requirements document. Its table is uneven, so the list is marked for checking (O-03).</summary>
internal sealed class MicroParameters : IMicroParameters
{
    private static readonly Dictionary<string, IReadOnlyList<RatedProcess>> Processes = new()
    {
        ["CE"] =
        [
            Process("CE1", "Copyediting level 1", "Basic grammar", "Generic copyediting styles, references and citations", "Technical skill: XML conversion, Word, LaTeX", "Familiarity with standard reference styles"),
            Process("CE2", "Copyediting level 2", "Advanced grammar", "Rephrasing and reading for sense", "Familiarity with reference styles and generic styles"),
            Process("CE3", "Copyediting level 3", "Contextual and structural editing", "Clarity, flow and logical coherence", "Subject-matter adaptability", "Journal and style-specific editing with high accuracy", "Complex elements: figures, tables, equations, citations", "Ability to mentor and review level 1 and 2", "Style, references and citations", "Advanced grammar"),
        ],
        ["ATW"] = [Process("ATW", "Alt-text writing", "Basic accessibility and WCAG knowledge", "Subject-matter expertise", "Writing skills")],
        ["ATR"] = [Process("ATR", "Alt-text review", "Accessibility and WCAG knowledge", "Subject knowledge and alt-text guidelines")],
        ["XML"] =
        [
            Process("XMLT", "XML typesetting", "Tools and technology", "One-to-one reading for quality", "On-time delivery", "MathType", "LaTeX and MathML"),
            Process("XMLC", "PDF, TeX or Word to XML", "Text accuracy", "Tagging accuracy", "Structure mapping", "Schema validation", "Metadata accuracy", "Content completeness"),
        ],
        ["P2W"] = [Process("P2W", "PDF to Word", "Text accuracy", "Formatting", "Table handling")],
        ["ACC"] = [Process("ACC", "Digital accessibility", "WCAG compliance", "Tagging", "Screen reader support")],
    };

    public IReadOnlyList<RatedProcess> For(string service) => Processes.GetValueOrDefault(service, []);

    private static RatedProcess Process(string code, string name, params string[] parameters) =>
        new(code, name, [.. parameters.Select((p, i) => new CodeItem($"{code}.{i + 1}", p))]);
}
