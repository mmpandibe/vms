namespace Vms.Work.Domain;

public static class JobState
{
    public const string Received = "Received";
    public const string NeedsPerson = "NeedsPerson";
    public const string Assigned = "Assigned";
    public const string InProgress = "InProgress";
    public const string Submitted = "Submitted";
    public const string InQc = "InQc";
    public const string Returned = "Returned";
    public const string ThresholdHold = "ThresholdHold";
    public const string Completed = "Completed";
    public const string Withdrawn = "Withdrawn";

    public static string Label(string state) => state switch
    {
        Received => "Received",
        NeedsPerson => "Needs a person",
        Assigned => "Assigned",
        InProgress => "In progress",
        Submitted => "Submitted",
        InQc => "Quality check",
        Returned => "Returned for correction",
        ThresholdHold => "Threshold decision",
        Completed => "Completed",
        Withdrawn => "Withdrawn",
        _ => state,
    };
}
