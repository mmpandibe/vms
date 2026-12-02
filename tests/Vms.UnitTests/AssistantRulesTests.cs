using Vms.Assistant.Domain;
using Vms.Contracts;
using Vms.Documents.Application;
using Xunit;

namespace Vms.UnitTests;

public sealed class AssistantRulesTests
{
    [Theory]
    [InlineData("PAN ABCDE1234F here", "pan")]
    [InlineData("abcde 1234 f", "pan")]
    [InlineData("GST 29ABCDE1234F1Z5", "gstin")]
    [InlineData("2345 6789 0123", "aadhaar")]
    [InlineData("234567890123", "aadhaar")]
    [InlineData("2345-6789-0123", "aadhaar")]
    [InlineData("२३४५ ६७८९ ०१२३", "aadhaar")]
    [InlineData("2345​6789​0123", "aadhaar")]
    [InlineData("2345 6789 0123", "aadhaar")]
    [InlineData("4111 1111 1111 1111", "card")]
    [InlineData("Account no: 001234567890", "account")]
    [InlineData("HDFC0001234", "ifsc")]
    [InlineData("GB29 NWBK 6016 1331 9268 19", "iban")]
    [InlineData("Passport: K1234567", "passport")]
    [InlineData("123-45-6789", "ssn")]
    [InlineData("DOB: 01/01/1990", "birth")]
    [InlineData("Date of Birth 1 January 1990", "birth")]
    [InlineData("Gender: Female", "gender")]
    [InlineData("Sex - M", "gender")]
    public void Restricted_values_are_removed(string text, string kind)
    {
        var (clean, removed) = Redaction.Clean("Before\n" + text + "\nAfter");
        Assert.True(removed.ContainsKey(kind), string.Join(",", removed.Keys) + " " + clean);
        Assert.Contains(Redaction.Mark, clean, StringComparison.Ordinal);
        Assert.StartsWith("Before", clean, StringComparison.Ordinal);
        Assert.EndsWith("After", clean, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Mobile +91 98765 43210")]
    [InlineData("Worked 2010-2015 and 2016 - 2020")]
    [InlineData("ISBN 978-0-306-40615-8 edited")]
    [InlineData("MA, English Literature, 1998")]
    [InlineData("Experience in gender studies journals")]
    [InlineData("600 pages a week, 12 books")]
    [InlineData("Copyediting of sextant manuals")]
    public void Ordinary_resume_text_stays(string text) => Assert.Equal(text, Redaction.Clean(text).Text);

    [Theory]
    [InlineData("not json")]
    [InlineData("[]")]
    [InlineData("{}")]
    [InlineData("""{"values":"x"}""")]
    [InlineData("""{"values":[{"field":1,"value":"x"}]}""")]
    [InlineData("""{"values":[{"field":"city"}]}""")]
    public void A_wrong_format_is_refused(string json) => Assert.Null(AnswerCheck.Read(Purposes.All[Purposes.Resume], json, Lists));

    [Fact]
    public void Only_known_fields_lists_and_lengths_come_through()
    {
        var json = """
            {"values":[
            {"field":"city","value":"  Chennai\u0000‮\n  South  ","evidence":"line 2","unsure":true},
            {"field":"city","value":"Second"},
            {"field":"role","value":"CEO"},
            {"field":"pan","value":"ABCDE1234F"},
            {"field":"services","value":"CE, XX, ce, IDX"},
            {"field":"experienceYears","value":"900"},
            {"field":"summary","value":"My PAN is ABCDE1234F"},
            {"field":"firstName","value":"NAME"}]}
            """.Replace("NAME", new string('x', 500), StringComparison.Ordinal);
        var values = AnswerCheck.Read(Purposes.All[Purposes.Resume], json, Lists)!.ToDictionary(v => v.Field);
        Assert.Equal(["city", "firstName", "services", "summary"], values.Keys.Order());
        Assert.Equal("Chennai", values["city"].Value.Split(' ')[0]);
        Assert.True(values["city"].IsUnsure);
        Assert.Equal("CE, IDX", values["services"].Value);
        Assert.Equal("My PAN is", values["summary"].Value);
        Assert.Equal(60, values["firstName"].Value.Length);
    }

    [Fact]
    public void Restricted_data_has_no_place_in_any_purpose()
    {
        string[] never = ["pan", "aadhaar", "gstin", "bank", "account", "gender", "birth", "password", "signature", "photo"];
        Assert.All(Purposes.All.Values.SelectMany(p => p.Input.Concat(p.Output.Select(o => o.Name))), name => Assert.DoesNotContain(never, n => name.StartsWith(n, StringComparison.OrdinalIgnoreCase)));
    }

    [Theory]
    [InlineData("resume.pdf", "%PDF-1.7", FileTypes.Pdf)]
    [InlineData("resume.docx", "%PDF-1.7", null)]
    [InlineData("resume.pdf", "hello", null)]
    [InlineData("resume", "%PDF-1.7", null)]
    [InlineData("resume.pdf.exe", "%PDF-1.7", null)]
    public void The_content_decides_the_type(string name, string content, string? type) => Assert.Equal(type, FileTypes.Find(name, System.Text.Encoding.ASCII.GetBytes(content)));

    [Fact]
    public void Text_comes_out_of_a_pdf_line_by_line()
    {
        var builder = new UglyToad.PdfPig.Writer.PdfDocumentBuilder();
        var page = builder.AddPage(UglyToad.PdfPig.Content.PageSize.A4);
        var font = builder.AddStandard14Font(UglyToad.PdfPig.Fonts.Standard14Fonts.Standard14Font.Helvetica);
        page.AddText("Asha Sample", 12, new UglyToad.PdfPig.Core.PdfPoint(50, 780), font);
        page.AddText("City: Chennai", 12, new UglyToad.PdfPig.Core.PdfPoint(50, 760), font);
        var content = builder.Build();
        Assert.Equal(FileTypes.Pdf, FileTypes.Find("resume.pdf", content));
        Assert.Equal(["Asha Sample", "City: Chennai"], new PdfText().Read(content, 1000)!.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
        Assert.True(new PdfText().Read(content, 5)!.Length <= 5);
        Assert.Null(new PdfText().Read("%PDF-1.7 broken"u8.ToArray(), 1000));
        Assert.Null(new PdfText().Read(content[..(content.Length / 3)], 1000) is { Length: > 2 } t ? t : null);
    }

    private static IReadOnlyList<CodeItem> Lists(string list) => list == "services" ? [new("CE", "Copyediting"), new("IDX", "Indexing")] : [];
}
