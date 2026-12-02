using Vms.Contracts;

namespace Vms.Catalog.Application;

/// <summary>The questions of sections 11.1.2 and 11.1.4 of the requirements document.</summary>
internal sealed class Questionnaires : IQuestionnaires
{
    private static readonly IReadOnlyList<CodeItem> YesNo = [new("yes", "Yes"), new("no", "No")];
    private static readonly IReadOnlyList<CodeItem> Progress = [.. YesNo, new("progress", "Under development or in progress")];
    private static readonly IReadOnlyList<CodeItem> Partly = [.. YesNo, new("partly", "Partially")];

    private static readonly IReadOnlyList<Question> Individual = Security(
        "SI",
        "If you are onboarded, will you comply with our security policies and procedures?",
        "Do you use only original and licensed software for any file being worked on?",
        "Do you have antivirus installed in your systems, and do you take all reasonable measures to ensure the protection and confidentiality of data?",
        "Do you regularly update your antivirus and working software to the latest version?",
        "Will you inform us in case you experience a malware attack, virus attack, data breach or any other security incident at your end?");

    private static readonly IReadOnlyList<Question> Company =
    [
        .. Security(
            "SC",
            "If you are onboarded, will you comply with our security policies and procedures?",
            "Do you use only original and licensed software for any file being worked on?",
            "Do you have antivirus installed in your systems?",
            "Do you take all reasonable measures to ensure the protection and confidentiality of data?",
            "Do you regularly update your antivirus and working software to the latest version?",
            "Will you inform us in case you experience a malware attack, virus attack, data breach or any other security incident at your end?",
            "Do you have a business continuity plan (BCP) in place for reasonable eventualities?",
            "Do you have any risk assessment and mitigation measures in place for reasonable scenarios and eventualities?",
            "Do you conduct training for your staff on information security and related practices?"),
        Esg(1, "Are you a US military veteran-owned business?", YesNo),
        Esg(2, "Are you a woman-owned business?", YesNo),
        Esg(3, "Are you a minority-owned business based in the USA?", YesNo),
        Esg(4, "Does your company have an environmental policy or sustainability program in place?", Progress),
        Esg(5, "Does your company measure and report on its greenhouse gas emissions or carbon footprint?", Progress),
        Esg(6, "Does your company have initiatives to reduce waste, energy consumption or water use?", Progress),
        Esg(7, "Does your company have policies promoting diversity, equity, and inclusion (DEI)?", Progress),
        Esg(8, "Does your company have programs supporting employee well-being and community engagement?", Progress),
        Esg(9, "Does your company have a code of ethics or conduct that guides business practices?", Progress),
        Esg(10, "Does your company have policies to prevent corruption, bribery or unethical behaviour?", Progress),
        Esg(11, "Are ESG risks and opportunities regularly reviewed by senior management or the board?", Partly),
    ];

    public IReadOnlyList<Question> For(string kind) => kind == "company" ? Company : Individual;

    private static IReadOnlyList<Question> Security(string prefix, params string[] texts) =>
        [.. texts.Select((t, i) => new Question($"{prefix}{i + 1:00}", "security", i + 1, t, YesNo, true))];

    private static Question Esg(int number, string text, IReadOnlyList<CodeItem> answers) => new($"ES{number:00}", "esg", number, text, answers, false);
}
