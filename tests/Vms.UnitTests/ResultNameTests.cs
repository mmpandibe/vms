using Vms.Work.Domain;
using Xunit;

namespace Vms.UnitTests;

public sealed class ResultNameTests
{
    [Theory]
    [InlineData("A1_ed.docx", "{code}_ed", null)]
    [InlineData("a1_ED.DOCX", "{code}_ed", null)]
    [InlineData("A1_edit.docx", "{code}_ed", "result-name")]
    [InlineData("A1.final_x.docx", "{code}*", null)]
    [InlineData("XA1.docx", "{code}*", "result-name")]
    [InlineData("A1xed.docx", "{code}.ed", "result-name")]
    [InlineData("A1_ed.exe", "{code}_ed", "result-type")]
    [InlineData("A1_ed", "{code}_ed", "result-type")]
    [InlineData("A1.jpeg", "{code}", null)]
    [InlineData("", "{code}", "result-type")]
    public void Name_and_type_follow_the_rule(string name, string pattern, string? problem) => Assert.Equal(problem, ResultName.Problem(name, "A1", pattern, ["docx", "jpg"]));
}
