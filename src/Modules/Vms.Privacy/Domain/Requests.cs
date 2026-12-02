using Vms.Security;

namespace Vms.Privacy.Domain;

public static class RequestType
{
    public const string Access = "access";
    public const string Correction = "correction";
    public const string Restriction = "restriction";
    public const string Deletion = "deletion";

    public static string Name(string type) => type switch
    {
        Access => "Copy of my data",
        Correction => "Correction",
        Restriction => "Restriction or objection",
        _ => "Deletion and exit",
    };
}

public static class RequestState
{
    public const string Open = "Open";
    public const string Verifying = "Verifying";
    public const string Closed = "Closed";
    public const string Refused = "Refused";
    public const string Withdrawn = "Withdrawn";

    public static string Label(string state) => state switch
    {
        Open => "In progress",
        Verifying => "Deleted, waits for the final check",
        Closed => "Done",
        Refused => "Refused",
        _ => "Withdrawn",
    };
}

public static class StepCode
{
    public const string Received = "received";
    public const string Identity = "identity";
    public const string Classified = "classified";
    public const string Finance = "finance";
    public const string Approved = "approved";
    public const string Deleted = "deleted";
    public const string Partners = "partners";
    public const string Verified = "verified";
    public const string Answered = "answered";
    public const string Refused = "refused";
    public const string Withdrawn = "withdrawn";

    public static string Label(string code) => code switch
    {
        Received => "Request received, tracking link sent",
        Identity => "Identity confirmed by a fresh sign-in",
        Classified => "Data listed by group",
        Finance => "Open jobs and invoices settled",
        Approved => "Deletion approved",
        Deleted => "Keys destroyed, data and files deleted, account closed",
        Partners => "Connected systems and partners told to delete",
        Verified => "Checked by a second person: nothing readable is left",
        Answered => "Answered",
        Refused => "Refused",
        _ => "Withdrawn by the requester",
    };
}

/// <summary>What a deletion request deletes at once, and what the law keeps (R-03, R-04, R-05).</summary>
public static class Groups
{
    public static readonly IReadOnlySet<DataGroup> Erased = new HashSet<DataGroup> { DataGroup.Profile, DataGroup.Communication };

    public static readonly IReadOnlySet<DataGroup> Kept = new HashSet<DataGroup> { DataGroup.IdentityDocuments, DataGroup.Finance, DataGroup.Contracts };

    public static string Name(string group) => group switch
    {
        nameof(DataGroup.Profile) => "Profile and contact details",
        nameof(DataGroup.IdentityDocuments) => "Identity and tax documents",
        nameof(DataGroup.Finance) => "Bank details and invoices",
        nameof(DataGroup.Contracts) => "Contracts and rates",
        _ => "Messages, notes and remarks",
    };
}
