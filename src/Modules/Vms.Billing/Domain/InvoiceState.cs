namespace Vms.Billing.Domain;

public static class InvoiceState
{
    public const string PmReview = "PmReview";
    public const string VendorReview = "VendorReview";
    public const string FinanceReview = "FinanceReview";
    public const string Approved = "Approved";
    public const string Paid = "Paid";

    public static readonly IReadOnlyList<string> All = [PmReview, VendorReview, FinanceReview, Approved, Paid];

    public static bool IsDone(string state) => state == Paid;

    public static string Label(string state) => state switch
    {
        PmReview => "Waits for the Project Manager",
        VendorReview => "Waits for the vendor",
        FinanceReview => "Waits for Finance",
        Approved => "Approved, to be paid",
        _ => "Paid",
    };
}
