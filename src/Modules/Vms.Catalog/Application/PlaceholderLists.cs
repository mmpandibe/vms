using Vms.Contracts;

namespace Vms.Catalog.Application;

/// <summary>Lists from the tables inside the requirements document. The real Excel lists replace them (O-03).</summary>
internal static class PlaceholderLists
{
    private static readonly Dictionary<string, string> Units = new()
    {
        ["MSPAGE"] = "Manuscript pages", ["WORD"] = "Words", ["PDFPAGE"] = "PDF pages", ["PROOFPAGE"] = "Proof pages", ["PAGE"] = "Pages", ["IMAGE"] = "Images", ["HOUR"] = "Hours",
    };

    private static readonly Dictionary<string, IReadOnlyList<CodeItem>> Lists = new()
    {
        ["services"] =
        [
            new("CE", "Copyediting"), new("EP", "Editorial proofreading"), new("ATW", "Alt-text writing"), new("ATR", "Alt-text review"), new("GR", "Graphics"),
            new("P2W", "Conversion from PDF to Word"), new("XML", "Conversion from PDF, TeX or Word to XML"), new("MATH", "Math equation re-keying and conversion"),
            new("ACC", "Digital accessibility"), new("IDX", "Indexing"), new("IDXP", "Page number filling for index entries"), new("OTHER", "Other"),
        ],
        ["platforms"] = Names("Word", "TeX", "PDF", "Excel", "PowerPoint", "Illustrator", "Photoshop", "Adobe Acrobat or equivalent", "LaTeX editor", "MathType", "MathJax", "ePub", "HTML", "XML", "OTHER"),
        ["specializations"] = Names("Humanities", "Science", "Technology", "Engineering (civil, mechanical)", "Maths", "Statistics", "Calculus", "Chemistry", "Physics", "Philosophy", "Medicine", "Anatomy and Physiology", "Sociology", "Zoology", "Botany", "Computer Science", "Marketing and Advertising", "OTHER"),
        ["styleManuals"] = Names("APA", "Chicago", "AMA", "OTHER"),
        ["workTypes"] = [new("PART", "Part time"), new("FULL", "Full time")],
        ["activities"] = [new("JOURNAL", "Journal"), new("BOOK", "Book"), new("PROCEEDINGS", "Conference proceedings"), new("PPT", "Presentations"), new("OTHER", "Other")],
        ["invoiceCycles"] = [new("MONTH", "Every month"), new("HALFMONTH", "Twice a month")],
        ["currencies"] = [new("INR", "Indian rupee"), new("USD", "US dollar"), new("EUR", "Euro"), new("GBP", "Pound sterling")],
        ["paymentTerms"] = [new("NET15", "15 days after the invoice"), new("NET30", "30 days after the invoice"), new("NET45", "45 days after the invoice"), new("NET60", "60 days after the invoice")],
        ["absenceReasons"] = [new("HOLIDAY", "Holiday"), new("WORK", "Other work"), new("PERSONAL", "Personal"), new("OTHER", "Other")],
        ["feedbackTypes"] = [new("POS", "Positive"), new("NEG", "Negative"), new("CUST", "Customer negative"), new("SUBJ", "Subjective (not scored)")],
        ["feedbackThemes"] = Names("Accuracy", "Completeness", "Style", "Technical", "Delivery", "Communication", "OTHER"),
        ["workUnits"] = [.. Units.Select(u => new CodeItem(u.Key, u.Value))],
        ["capacityUnits:CE"] = Of("MSPAGE", "WORD"),
        ["capacityUnits:EP"] = Of("PDFPAGE"),
        ["capacityUnits:ATW"] = Of("IMAGE"),
        ["capacityUnits:ATR"] = Of("IMAGE"),
        ["capacityUnits:P2W"] = Of("PDFPAGE"),
        ["capacityUnits:XML"] = Of("PDFPAGE"),
        ["capacityUnits:MATH"] = Of("MSPAGE"),
        ["capacityUnits:ACC"] = Of("PDFPAGE"),
        ["capacityUnits:IDX"] = Of("PROOFPAGE"),
        ["capacityUnits:IDXP"] = Of("PROOFPAGE"),
        ["capacityUnits:GR"] = Of("IMAGE", "HOUR"),
        ["capacityUnits:OTHER"] = Of("PAGE", "IMAGE", "HOUR"),
        ["billingUnits:CE"] = Of("MSPAGE", "WORD"),
        ["billingUnits:EP"] = Of("PDFPAGE", "WORD"),
        ["billingUnits:ATW"] = Of("IMAGE"),
        ["billingUnits:ATR"] = Of("IMAGE"),
        ["billingUnits:P2W"] = Of("PDFPAGE"),
        ["billingUnits:XML"] = Of("PDFPAGE"),
        ["billingUnits:MATH"] = Of("PAGE"),
        ["billingUnits:ACC"] = Of("PDFPAGE"),
        ["billingUnits:IDX"] = Of("PROOFPAGE"),
        ["billingUnits:IDXP"] = Of("PROOFPAGE"),
        ["billingUnits:GR"] = Of("IMAGE", "HOUR"),
        ["billingUnits:OTHER"] = Of("PAGE", "IMAGE", "HOUR"),
        ["genders"] = [new("F", "Female"), new("M", "Male"), new("NB", "Non-binary or third gender"), new("SELF", "Prefer to self-describe"), new("NO", "Prefer not to say")],
    };

    public static IReadOnlyCollection<string> All => Lists.Keys;

    public static IReadOnlyList<CodeItem> Get(string list) => Lists.GetValueOrDefault(list, []);

    private static IReadOnlyList<CodeItem> Of(params string[] units) => [.. units.Select(u => new CodeItem(u, Units[u]))];

    private static IReadOnlyList<CodeItem> Names(params string[] names) => [.. names.Select(n => new CodeItem(n, n == "OTHER" ? "Other" : n))];
}
