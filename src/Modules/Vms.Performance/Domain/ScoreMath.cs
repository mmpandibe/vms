namespace Vms.Performance.Domain;

/// <summary>CustomerId is empty for the standard rule.</summary>
public sealed record ScoreRuleView(Guid? Id, Guid? CustomerId, int Version, int PeriodDays, int MinFiles, bool OwnFilesOnly, decimal Tat, decimal Positive, decimal Negative, decimal CustomerNegative)
{
    public static readonly ScoreRuleView Standard = new(null, null, 0, 365, 5, false, 1, 1, 1, 1);
}

/// <summary>Types: the kinds of feedback that the file got.</summary>
public sealed record CountedFile(Guid JobId, Guid VendorId, string Service, byte Level, bool IsLate, bool IsChecked, IReadOnlyCollection<string> Types);

/// <summary>Total is empty when there are too few files. Raw is the total before it was limited.</summary>
public sealed record ScoreLine(Guid VendorId, string Service, byte Level, int Files, int Sampled, decimal SampledPct, decimal Tat, decimal Positive, decimal Negative, decimal CustomerNegative, decimal Raw, decimal? Total);

/// <summary>The fixed formula (KPI-02). No AI takes part.</summary>
public static class ScoreMath
{
    public static IReadOnlyList<ScoreLine> Lines(IEnumerable<CountedFile> files, ScoreRuleView rule)
    {
        ArgumentNullException.ThrowIfNull(files);
        ArgumentNullException.ThrowIfNull(rule);
        return [.. files.GroupBy(f => (f.VendorId, f.Service, f.Level)).Select(g =>
        {
            var all = g.ToList();
            decimal Share(Func<CountedFile, bool> has) => Math.Round(all.Count(has) * 100m / all.Count, 2);
            var sampled = all.Count(f => f.IsChecked || f.Types.Count > 0);
            var (tat, positive, negative, customer) = (Share(f => !f.IsLate), Share(f => f.Types.Contains("POS")), Share(f => f.Types.Contains("NEG")), Share(f => f.Types.Contains("CUST")));
            var raw = Math.Round((rule.Tat * tat) + (rule.Positive * positive) - (rule.Negative * negative) - (rule.CustomerNegative * customer), 2);
            return new ScoreLine(g.Key.VendorId, g.Key.Service, g.Key.Level, all.Count, sampled, Math.Round(sampled * 100m / all.Count, 2), tat, positive, negative, customer, raw, all.Count < rule.MinFiles ? null : Math.Clamp(raw, 0, 100));
        }).OrderBy(l => l.Service, StringComparer.Ordinal).ThenBy(l => l.Level)];
    }
}
