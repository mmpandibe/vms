namespace Vms.Assistant.Domain;

/// <summary>One allowed use of AI. The lists are code, so a change is reviewed like any other change.</summary>
public sealed record Purpose(string Code, string PromptVersion, IReadOnlyList<string> Input, IReadOnlyList<OutputField> Output, int RunsPerDay);

/// <summary>A value the answer may contain. List: the code list its parts must come from.</summary>
public sealed record OutputField(string Name, int MaxLength, string? List = null, bool IsNumber = false);

public static class Purposes
{
    public const string Resume = "AI-01";
    public const string Summary = "AI-02";
    public const string Match = "AI-03";
    public const string Evaluation = "AI-04";
    public const string Allocation = "AI-05";
    public const string Feedback = "AI-06";
    public const string Performance = "AI-07";
    public const string Invoice = "AI-08";
    public const string Help = "AI-09";

    public static readonly IReadOnlyDictionary<string, Purpose> All = new Dictionary<string, Purpose>
    {
        [Resume] = new(
            Resume,
            "ai-01-v1",
            ["resumeText"],
            [
                new("firstName", 60), new("middleName", 60), new("lastName", 60), new("companyName", 100), new("website", 200), new("mobile", 30), new("city", 80),
                new("education", 500), new("experienceYears", 4, IsNumber: true), new("services", 300, "services"), new("platforms", 300, "platforms"),
                new("specializations", 400, "specializations"), new("languages", 200), new("summary", 1000),
            ],
            10),
        [Summary] = new(Summary, "ai-02-v1", ["professional"], [new("summary", 900), new("notFound", 400)], 20),
        [Match] = new(Match, "ai-03-v1", ["professional", "service"], [new("matching", 600), new("gaps", 600), new("otherServices", 300, "services")], 20),
        [Evaluation] = new(Evaluation, "ai-04-v1", ["testText", "resultText", "parameters"], [new("ratings", 400), new("errors", 1500), new("comment", 900)], 20),
        [Allocation] = new(Allocation, "ai-05-v1", ["job", "candidates"], [new("vendor", 20), new("reason", 600)], 100),
        [Feedback] = new(Feedback, "ai-06-v1", ["text", "service"], [new("type", 10, "feedbackTypes"), new("theme", 60, "feedbackThemes"), new("draft", 2000)], 50),
        [Performance] = new(Performance, "ai-07-v1", ["figures", "parameters", "service"], [new("summary", 1500), new("ratings", 400)], 50),
        [Invoice] = new(Invoice, "ai-08-v1", ["lines", "rate"], [new("items", 1500)], 100),
        [Help] = new(Help, "ai-09-v1", ["question", "topics"], [new("answer", 1500), new("topic", 40)], 20),
    };
}
