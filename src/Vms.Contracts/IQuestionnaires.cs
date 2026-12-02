namespace Vms.Contracts;

/// <summary>A question with a fixed list of answers. HoldsOnNo: "no" holds the registration for HR.</summary>
public sealed record Question(string Code, string Questionnaire, int Number, string Text, IReadOnlyList<CodeItem> Answers, bool HoldsOnNo);

public interface IQuestionnaires
{
    /// <summary>The questions for "individual" or "company".</summary>
    IReadOnlyList<Question> For(string kind);
}
