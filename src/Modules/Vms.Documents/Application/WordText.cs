using System.Text;
using System.Xml;

namespace Vms.Documents.Application;

/// <summary>Word files: the text of the body and of the page headers. Nothing in the file is run or followed.</summary>
internal sealed class WordText : ITextReader
{
    private const string W = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";

    public string ContentType => FileTypes.Docx;

    public string? Read(byte[] content, int maxLength)
    {
        var parts = FileTypes.Parts(content);
        if (parts is null)
        {
            return null;
        }

        var text = new StringBuilder();
        try
        {
            foreach (var name in parts.Keys.Where(k => k.StartsWith("word/header", StringComparison.OrdinalIgnoreCase)).Order(StringComparer.Ordinal).Append("word/document.xml"))
            {
                if (parts.TryGetValue(name, out var part))
                {
                    Add(part, text, maxLength);
                }
            }
        }
        catch (XmlException)
        {
            return null;
        }

        return text.Length > maxLength ? text.ToString(0, maxLength) : text.ToString();
    }

    private static void Add(byte[] part, StringBuilder text, int maxLength)
    {
        var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = 50_000_000 };
        using var reader = XmlReader.Create(new MemoryStream(part), settings);
        while (text.Length <= maxLength && reader.Read())
        {
            if (reader.NamespaceURI != W)
            {
                continue;
            }

            if (reader.NodeType == XmlNodeType.Element && reader.LocalName == "t" && !reader.IsEmptyElement)
            {
                // Stays on the element's text, so the loop sees what follows it.
                reader.Read();
                if (reader.NodeType is XmlNodeType.Text or XmlNodeType.SignificantWhitespace or XmlNodeType.Whitespace)
                {
                    text.Append(reader.Value);
                }
            }
            else if (reader.NodeType == XmlNodeType.Element && reader.LocalName is "br" or "cr")
            {
                text.Append('\n');
            }
            else if (reader.NodeType == XmlNodeType.Element && reader.LocalName == "tab")
            {
                text.Append('\t');
            }
            else if ((reader.NodeType == XmlNodeType.EndElement && reader.LocalName == "p") || (reader.NodeType == XmlNodeType.Element && reader.LocalName == "p" && reader.IsEmptyElement))
            {
                text.Append('\n');
            }
        }
    }
}
