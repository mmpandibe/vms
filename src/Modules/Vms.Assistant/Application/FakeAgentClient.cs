using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using Vms.Contracts;

namespace Vms.Assistant.Application;

/// <summary>
/// Stands in for a real AI agent. It uses simple rules, makes no network call and follows nothing the
/// text says. A line "VMS-TEST: slow" (or failed, empty, unsure, bad-format) shows the other screen states.
/// </summary>
internal sealed partial class FakeAgentClient(ICodeLists lists, TimeProvider clock) : IAgentClient
{
    public string ProviderCode => "fake";

    public string ModelVersion => "fake-1";

    public async Task<AgentResult> RunAsync(AgentRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        string Get(string name) => request.Input.RootElement.TryGetProperty(name, out var p) ? p.GetString() ?? string.Empty : string.Empty;
        var text = Get("resumeText") + Get("professional") + Get("resultText") + Get("text") + Get("figures") + Get("question");
        var mode = TestMode().Match(text) is { Success: true } m ? m.Groups[1].Value.ToUpperInvariant() : string.Empty;
        await Task.Delay(TimeSpan.FromSeconds(mode == "SLOW" ? 600 : 0.4), clock, ct);
        return mode switch
        {
            "FAILED" => throw new HttpRequestException("The fake agent was asked to fail."),
            "BAD-FORMAT" => new AgentResult("This is not the agreed format.", null),
            "EMPTY" => new AgentResult("""{"values":[]}""", null),
            _ => new AgentResult(JsonSerializer.Serialize(new { values = Answer(request.Purpose, Get, mode == "UNSURE") }), 0),
        };
    }

    private List<object> Answer(string purpose, Func<string, string> get, bool unsure) => purpose switch
    {
        "AI-02" => Summary(get("professional"), unsure),
        "AI-03" => Match(get("professional"), get("service"), unsure),
        "AI-04" => Evaluate(get("testText"), get("resultText"), get("parameters"), unsure),
        "AI-09" => Help(get("question"), get("topics"), unsure),
        "AI-08" => Invoice(get("lines"), unsure),
        "AI-07" => Perform(get("figures"), get("parameters"), unsure),
        "AI-06" => Feedback(get("text"), unsure),
        "AI-05" => Suggest(get("candidates"), unsure),
        _ => Read(get("resumeText"), unsure),
    };

    /// <summary>Candidates come as lines like "V-1A2B3C free=30 jobs=2".</summary>
    private static List<object> Suggest(string candidates, bool unsure)
    {
        var best = candidates.Split('\n').Select(l => Candidate().Match(l)).Where(m => m.Success)
            .Select(m => (Code: m.Groups[1].Value, Free: decimal.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture), Jobs: int.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture)))
            .OrderByDescending(c => c.Free).ThenBy(c => c.Jobs).ThenBy(c => c.Code, StringComparer.Ordinal).FirstOrDefault();
        return best.Code is null ? [] :
        [
            Value("vendor", best.Code, unsure, "candidate list"),
            Value("reason", string.Create(CultureInfo.InvariantCulture, $"The most free capacity until the due date ({best.Free:0.##}) and {best.Jobs} open jobs."), unsure, "candidate list"),
        ];
    }

    private static List<object> Feedback(string text, bool unsure)
    {
        bool Has(params string[] words) => words.Any(w => text.Contains(w, StringComparison.OrdinalIgnoreCase));
        var bad = Has("missing", "wrong", "error", "late", "incorrect", "not ");
        var type = Has("customer", "author") && bad ? "CUST" : bad ? "NEG" : Has("good", "great", "thank", "excellent", "well done") ? "POS" : "SUBJ";
        var theme = Has("missing", "incomplete") ? "Completeness" : Has("late", "deadline") ? "Delivery" : Has("style", "reference") ? "Style" : Has("wrong", "error", "incorrect") ? "Accuracy" : "OTHER";
        var tidy = string.Join(' ', text.Split([' ', '\n', '\r', '\t'], StringSplitOptions.RemoveEmptyEntries));
        return [Value("type", type, unsure, "your text"), Value("theme", theme, unsure, "your text"), Value("draft", "Thank you for your work. " + tidy + (bad ? " Please let us know how you will avoid this next time." : string.Empty), unsure, "your text")];
    }

    [GeneratedRegex(@"^(V-[0-9A-F]{6}) free=([0-9.]+) jobs=([0-9]+)$")]
    private static partial Regex Candidate();

    private static object Value(string field, string value, bool unsure, string evidence) => new { field, value, evidence, unsure };

    private static string Line(string text, string label) =>
        text.Split('\n').FirstOrDefault(l => l.StartsWith(label + ":", StringComparison.Ordinal))?[(label.Length + 1)..].Trim() ?? string.Empty;

    private static List<object> Summary(string text, bool unsure)
    {
        string[] labels = ["Experience", "Services", "Platforms", "Specialization", "Style manuals", "Languages", "Education"];
        var found = labels.Where(l => Line(text, l).Length > 0).ToList();
        var result = new List<object> { Value("summary", string.Join(". ", found.Select(l => $"{l}: {Line(text, l)}")) + ".", unsure, "submitted form") };
        if (labels.Except(found).ToList() is { Count: > 0 } missing)
        {
            result.Add(Value("notFound", string.Join(", ", missing), unsure, "submitted form"));
        }

        return result;
    }

    private List<object> Match(string text, string service, bool unsure)
    {
        var result = new List<object> { Value("matching", $"For {service}: {Line(text, "Experience")} of experience, works with {Line(text, "Platforms")}.", unsure, "submitted form") };
        if (Line(text, "Style manuals").Length == 0)
        {
            result.Add(Value("gaps", "No style manuals are named.", unsure, "submitted form"));
        }

        if (Codes("services", Line(text, "Services")) is { Length: > 0 } codes)
        {
            result.Add(Value("otherServices", codes, unsure, "submitted form"));
        }

        return result;
    }

    /// <summary>Lines like "Line 1: agreed=10 sent=12 billed=12".</summary>
    private static List<object> Invoice(string lines, bool unsure)
    {
        decimal Of(string line, string name) => decimal.TryParse(line.Split(' ').FirstOrDefault(p => p.StartsWith(name + "=", StringComparison.Ordinal))?.Split('=')[1], System.Globalization.CultureInfo.InvariantCulture, out var v) ? v : 0;
        var found = lines.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(l => (Name: l.Split(':')[0], Agreed: Of(l, "agreed"), Sent: Of(l, "sent"), Billed: Of(l, "billed")))
            .Where(l => l.Billed > l.Agreed * 1.2m || l.Billed != l.Sent || l.Billed == 0).Select(l => $"{l.Name} bills {l.Billed:0.##}, agreed were {l.Agreed:0.##} and sent were {l.Sent:0.##}.").ToList();
        return [Value("items", found.Count == 0 ? "Nothing stands out." : string.Join(' ', found), unsure, "the lines")];
    }

    /// <summary>Topics are lines like "sign-in: Title. Text". The one with most words of the question wins.</summary>
    private static List<object> Help(string question, string topics, bool unsure)
    {
        var words = question.ToLowerInvariant().Split([' ', '?', '.', ',', '!', '\n'], StringSplitOptions.RemoveEmptyEntries).Where(w => w.Length > 3).Distinct().ToList();
        var best = topics.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(t => (Text: t, Hits: words.Count(w => t.Contains(w, StringComparison.OrdinalIgnoreCase)))).OrderByDescending(t => t.Hits).FirstOrDefault();
        return best.Hits == 0
            ? [Value("answer", "The help texts do not answer this. Please write to the team.", unsure, "help texts")]
            : [Value("answer", best.Text[(best.Text.IndexOf(':', StringComparison.Ordinal) + 1)..].Trim(), unsure, "help texts"), Value("topic", best.Text.Split(':')[0], unsure, "help texts")];
    }

    /// <summary>Figures come as lines like "Level 2: files=40 sampled=16 onTime=90 negative=5 ...".</summary>
    private static List<object> Perform(string figures, string parameters, bool unsure)
    {
        var lines = figures.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        decimal Of(string line, string name) => decimal.TryParse(line.Split(' ').FirstOrDefault(p => p.StartsWith(name + "=", StringComparison.Ordinal))?.Split('=')[1], System.Globalization.CultureInfo.InvariantCulture, out var v) ? v : 0;
        var worst = lines.Length == 0 ? 0 : lines.Min(l => Of(l, "onTime") - Of(l, "negative") - Of(l, "customerNegative"));
        var rating = worst >= 95 ? 5 : worst >= 80 ? 4 : worst >= 60 ? 3 : 2;
        var summary = string.Join(' ', lines.Select(l => $"{l.Split(':')[0]}: {Of(l, "files"):0} files, {Of(l, "onTime"):0.#}% on time, {Of(l, "negative"):0.#}% with negative feedback."));
        var codes = parameters.Split(';', StringSplitOptions.RemoveEmptyEntries).Select(p => p.Split('=')[0].Trim());
        return [Value("summary", summary, unsure, "the figures"), Value("ratings", string.Join("; ", codes.Select(c => $"{c}={rating}")), unsure, "the figures")];
    }

    private static List<object> Evaluate(string test, string result, string parameters, bool unsure)
    {
        var before = test.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        var after = result.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).ToHashSet();
        var changed = before.Count(l => !after.Contains(l));
        var rating = changed == 0 ? 1 : changed * 2 >= before.Length ? 4 : 3;
        var codes = parameters.Split(';', StringSplitOptions.RemoveEmptyEntries).Select(p => p.Split('=')[0].Trim());
        return
        [
            Value("ratings", string.Join("; ", codes.Select(c => $"{c}={rating}")), unsure, "compared line by line"),
            Value("errors", changed == 0 ? "The result is the same as the test file." : $"{before.Length - changed} of {before.Length} lines are unchanged.", unsure, "compared line by line"),
            Value("comment", "Suggested by simple rules of the fake agent. Please check the file yourself.", unsure, "fake agent"),
        ];
    }

    private List<object> Read(string text, bool unsure)
    {
        var lines = text.Split('\n').Select((l, i) => (Text: l.Trim(), No: i + 1)).Where(l => l.Text.Length > 0).ToList();
        var found = new List<object>();
        if (lines.Count > 0 && NameLine().IsMatch(lines[0].Text))
        {
            var names = lines[0].Text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            Add("firstName", names[0], 1);
            Add("lastName", names[^1], 1);
            if (names.Length == 3)
            {
                Add("middleName", names[1], 1);
            }
        }

        foreach (var (line, no) in lines)
        {
            if (Labelled().Match(line) is not { Success: true } m)
            {
                continue;
            }

            var value = m.Groups[2].Value.Trim();
            switch (m.Groups[1].Value.ToUpperInvariant())
            {
                case "COMPANY": Add("companyName", value, no); break;
                case "WEBSITE": Add("website", value, no); break;
                case "MOBILE" or "PHONE": Add("mobile", value, no); break;
                case "CITY": Add("city", value, no); break;
                case "EDUCATION": Add("education", value, no); break;
                case "LANGUAGES": Add("languages", value, no); break;
                case "SUMMARY" or "PROFILE": Add("summary", value, no); break;
                case "SERVICES": Add("services", Codes("services", value), no); break;
                case "SOFTWARE" or "PLATFORMS": Add("platforms", Codes("platforms", value), no); break;
                case "SUBJECTS" or "SPECIALIZATION": Add("specializations", Codes("specializations", value), no); break;
                case "EXPERIENCE" when Years().Match(value) is { Success: true } y: Add("experienceYears", y.Value, no); break;
            }
        }

        return found;

        void Add(string field, string value, int no)
        {
            if (value.Length > 0)
            {
                found.Add(new { field, value, evidence = "line " + no.ToString(CultureInfo.InvariantCulture), unsure });
            }
        }
    }

    private string Codes(string list, string value) =>
        string.Join(", ", lists.Get(list).Where(i => value.Split(',', StringSplitOptions.TrimEntries).Contains(i.Name, StringComparer.OrdinalIgnoreCase)).Select(i => i.Code));

    [GeneratedRegex(@"(?im)^\s*VMS-TEST:\s*([A-Z-]+)")]
    private static partial Regex TestMode();

    [GeneratedRegex(@"^\p{L}[\p{L}\p{M}'.-]*(?: \p{L}[\p{L}\p{M}'.-]*){1,2}$")]
    private static partial Regex NameLine();

    [GeneratedRegex(@"^([A-Za-z]+)\s*:\s*(.+)$")]
    private static partial Regex Labelled();

    [GeneratedRegex(@"[0-9]{1,2}(?:\.[0-9])?")]
    private static partial Regex Years();
}
