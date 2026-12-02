using System.Text;
using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;

namespace Vms.Documents.Application;

/// <summary>PDF files: the text of the first pages. Scripts, links and attachments are ignored. Pictures of text give nothing.</summary>
internal sealed class PdfText : ITextReader
{
    private const int MaxPages = 50;

    public string ContentType => FileTypes.Pdf;

    public string? Read(byte[] content, int maxLength)
    {
        try
        {
            using var document = PdfDocument.Open(content, new ParsingOptions { UseLenientParsing = true, SkipMissingFonts = true });
            var text = new StringBuilder();
            for (var page = 1; page <= Math.Min(document.NumberOfPages, MaxPages) && text.Length < maxLength; page++)
            {
                text.Append(ContentOrderTextExtractor.GetText(document.GetPage(page))).Append('\n');
            }

            return text.Length > maxLength ? text.ToString(0, maxLength) : text.ToString();
        }
#pragma warning disable CA1031 // A file that cannot be read is an ordinary answer, whatever is wrong with it
        catch (Exception)
#pragma warning restore CA1031
        {
            return null;
        }
    }
}
