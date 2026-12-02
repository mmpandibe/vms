namespace Vms.Onboarding.Domain;

public static class AppState
{
    public const string Start = "None";
    public const string HeldForHr = "HeldForHr";
    public const string NdaPending = "NdaPending";
    public const string HrReview = "HrReview";
    public const string BuReview = "BuReview";
    public const string AssessmentAssigned = "AssessmentAssigned";
    public const string AssessmentReview = "AssessmentReview";
    public const string Contracting = "Contracting";
    public const string Onboarding = "Onboarding";
    public const string Active = "Active";
    public const string NotAccepted = "NotAccepted";
    public const string NotPassed = "NotPassed";
    public const string Withdrawn = "Withdrawn";
}

/// <summary>An allowed step from one state to another. Who: vendor, HrTeam, BuHead or system.</summary>
public sealed record Step(string From, string Action, string To, string Who);

/// <summary>The onboarding workflow. It is the only place that says which steps exist (A-07).</summary>
public static class Flow
{
    private static readonly string[] Running =
    [
        AppState.HeldForHr, AppState.NdaPending, AppState.HrReview, AppState.BuReview, AppState.AssessmentAssigned, AppState.AssessmentReview, AppState.Contracting, AppState.Onboarding,
    ];

    public static readonly IReadOnlyList<Step> Steps =
    [
        new(AppState.Start, "submit", AppState.NdaPending, "vendor"),
        new(AppState.Start, "hold", AppState.HeldForHr, "system"),
        new(AppState.Start, "start-short", AppState.Onboarding, "vendor"),
        new(AppState.NdaPending, "sign-nda", AppState.HrReview, "vendor"),
        new(AppState.NdaPending, "sign-nda-direct", AppState.BuReview, "vendor"),
        new(AppState.NdaPending, "sign-nda-short", AppState.Onboarding, "vendor"),
        new(AppState.NdaPending, "sign-nda-contract", AppState.Contracting, "vendor"),
        new(AppState.HeldForHr, "hr-continue", AppState.NdaPending, "HrTeam"),
        new(AppState.HeldForHr, "hr-decline", AppState.NotAccepted, "HrTeam"),
        new(AppState.HrReview, "hr-pass", AppState.BuReview, "HrTeam"),
        new(AppState.HrReview, "hr-reject", AppState.NotAccepted, "HrTeam"),
        new(AppState.BuReview, "bu-assess", AppState.AssessmentAssigned, "BuHead"),
        new(AppState.BuReview, "bu-accept", AppState.Contracting, "BuHead"),
        new(AppState.BuReview, "bu-accept-direct", AppState.Onboarding, "flow"),
        new(AppState.BuReview, "bu-reject", AppState.NotAccepted, "BuHead"),
        new(AppState.AssessmentAssigned, "submit-test", AppState.AssessmentReview, "vendor"),
        new(AppState.AssessmentAssigned, "bu-close", AppState.NotPassed, "BuHead"),
        new(AppState.AssessmentReview, "bu-pass", AppState.Contracting, "BuHead"),
        new(AppState.AssessmentReview, "bu-fail", AppState.NotPassed, "BuHead"),
        new(AppState.Contracting, "agree", AppState.Onboarding, "vendor"),
        new(AppState.Onboarding, "join", AppState.Active, "flow"),
        new(AppState.NotAccepted, "reopen", AppState.HrReview, "TechnologyAdmin"),
        new(AppState.NotPassed, "reopen", AppState.HrReview, "TechnologyAdmin"),
        .. Running.Select(s => new Step(s, "withdraw", AppState.Withdrawn, "vendor")),
    ];

    /// <summary>The ten steps of the diagram, with the states each covers.</summary>
    public static readonly IReadOnlyList<(string Name, string Who, string[] States)> Diagram =
    [
        ("Sign-up", "You", []),
        ("Registration", "You", [AppState.HeldForHr]),
        ("NDA signed", "You", [AppState.NdaPending]),
        ("HR review", "HR Team", [AppState.HrReview]),
        ("BU review", "BU Head", [AppState.BuReview]),
        ("Assessment", "You", [AppState.AssessmentAssigned]),
        ("Assessment review", "BU Head", [AppState.AssessmentReview]),
        ("Contract and rates", "HR Team", [AppState.Contracting]),
        ("Bank and capacity", "You", [AppState.Onboarding]),
        ("Active roster", "VMS", [AppState.Active]),
    ];

    /// <summary>The steps of a role from a state on this route. A directly registered vendor can only be accepted (REG-17).</summary>
    public static IEnumerable<string> Actions(string state, string route, string who) => Steps.Where(s => s.From == state && s.Who == who).Select(s => s.Action).Where(a => a switch
    {
        "bu-assess" or "bu-reject" => route != "direct",
        "bu-accept" => route is "invited" or "direct",
        _ => true,
    });

    /// <summary>Signing leads to HR, or past HR on the direct route.</summary>
    public static string SignAction(string route, bool shortForm, bool needsContract) => shortForm ? needsContract ? "sign-nda-contract" : "sign-nda-short" : route == "direct" ? "sign-nda-direct" : "sign-nda";

    public static Step? Find(string from, string action) => Steps.SingleOrDefault(s => s.From == from && s.Action == action);

    /// <summary>The place in the diagram, from 0. Ended applications stay where they ended.</summary>
    public static int Position(string state) => Enumerable.Range(0, Diagram.Count).FirstOrDefault(i => Diagram[i].States.Contains(state), -1);

    public static string Label(string state) => state switch
    {
        AppState.HeldForHr => "With HR",
        AppState.NdaPending => "Sign the NDA",
        AppState.HrReview => "HR review",
        AppState.BuReview => "BU review",
        AppState.AssessmentAssigned => "Assessment",
        AppState.AssessmentReview => "Assessment review",
        AppState.Contracting => "Contract and rates",
        AppState.Onboarding => "Bank and capacity",
        AppState.Active => "On the active roster",
        AppState.NotAccepted => "Not accepted",
        AppState.NotPassed => "Assessment not passed",
        AppState.Withdrawn => "Withdrawn",
        _ => state,
    };
}
