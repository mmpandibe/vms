using System.Text;
using System.Xml;

namespace Vms.Documents.Application;

/// <summary>Excel files: the texts of the cells, one row per line. Formulas are not run.</summary>
internal sealed class SheetText : ITextReader
{
    private const string S = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";

    public string ContentType => FileTypes.Xlsx;

    public string? Read(byte[] content, int maxLength)
    {
        if (FileTypes.Parts(content) is not { } parts)
        {
            return null;
        }

        try
        {
            var shared = parts.TryGetValue("xl/sharedStrings.xml", out var strings) ? Shared(strings) : [];
            var text = new StringBuilder();
            foreach (var name in parts.Keys.Where(k => k.StartsWith("xl/worksheets/sheet", StringComparison.OrdinalIgnoreCase)).Order(StringComparer.Ordinal))
            {
                Add(parts[name], shared, text, maxLength);
            }

            return text.Length > maxLength ? text.ToString(0, maxLength) : text.ToString();
        }
        catch (XmlException)
        {
            return null;
        }
    }

    private static XmlReader Open(byte[] part) =>
        XmlReader.Create(new MemoryStream(part), new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = 50_000_000 });

    private static List<string> Shared(byte[] part)
    {
        var result = new List<string>();
        var item = new StringBuilder();
        var inText = false;
        using var reader = Open(part);
        while (reader.Read())
        {
            if (reader.NodeType == XmlNodeType.Element && reader.NamespaceURI == S)
            {
                inText = reader.LocalName == "t" && !reader.IsEmptyElement;
            }
            else if (inText && reader.NodeType is XmlNodeType.Text or XmlNodeType.SignificantWhitespace)
            {
                item.Append(reader.Value);
            }
            else if (reader.NodeType == XmlNodeType.EndElement)
            {
                inText = false;
                if (reader.LocalName == "si")
                {
                    result.Add(item.ToString());
                    item.Clear();
                }
            }
        }

        return result;
    }

    private static void Add(byte[] part, List<string> shared, StringBuilder text, int maxLength)
    {
        var isShared = false;
        var inValue = false;
        using var reader = Open(part);
        while (text.Length <= maxLength && reader.Read())
        {
            if (reader.NodeType == XmlNodeType.Element && reader.NamespaceURI == S)
            {
                if (reader.LocalName == "c")
                {
                    isShared = reader.GetAttribute("t") == "s";
                }

                inValue = reader.LocalName is "v" or "t" && !reader.IsEmptyElement;
            }
            else if (inValue && reader.NodeType == XmlNodeType.Text)
            {
                text.Append(isShared && int.TryParse(reader.Value, out var i) && i >= 0 && i < shared.Count ? shared[i] : reader.Value).Append('\t');
            }
            else if (reader.NodeType == XmlNodeType.EndElement)
            {
                inValue = false;
                if (reader.LocalName == "row")
                {
                    text.Append('\n');
                }
            }
        }
    }
}
