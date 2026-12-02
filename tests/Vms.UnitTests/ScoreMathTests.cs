using Vms.Performance.Domain;
using Xunit;

namespace Vms.UnitTests;

public sealed class ScoreMathTests
{
    private static readonly Guid Vendor = Guid.NewGuid();

    [Fact]
    public void Too_few_files_give_parts_but_no_total()
    {
        var line = Assert.Single(ScoreMath.Lines(Files(4), ScoreRuleView.Standard));
        Assert.Equal(100, line.Tat);
        Assert.Null(line.Total);
        Assert.Equal(100, Assert.Single(ScoreMath.Lines(Files(5), ScoreRuleView.Standard)).Total);
    }

    [Theory]
    [InlineData(false, "POS", 200, 100)]
    [InlineData(true, "NEG", -100, 0)]
    [InlineData(true, "POS", 100, 100)]
    [InlineData(false, "SUBJ", 100, 100)]
    public void The_total_stays_between_0_and_100(bool late, string type, int raw, int total)
    {
        var line = Assert.Single(ScoreMath.Lines(Files(5, late, type), ScoreRuleView.Standard));
        Assert.Equal(raw, line.Raw);
        Assert.Equal(total, line.Total);
        Assert.Equal(5, line.Sampled);
    }

    [Fact]
    public void Levels_are_kept_apart_and_weights_count()
    {
        var files = Files(5).Concat(Files(5, true, "CUST", 3)).ToList();
        var lines = ScoreMath.Lines(files, ScoreRuleView.Standard with { Tat = 0.5m, CustomerNegative = 2 });
        Assert.Equal([(byte)1, (byte)3], lines.Select(l => l.Level));
        Assert.Equal(50, lines[0].Total);
        Assert.Equal(-200, lines[1].Raw);
    }

    private static List<CountedFile> Files(int count, bool late = false, string? type = null, byte level = 1) =>
        [.. Enumerable.Range(0, count).Select(_ => new CountedFile(Guid.NewGuid(), Vendor, "CE", level, late, false, type is null ? [] : [type]))];
}
