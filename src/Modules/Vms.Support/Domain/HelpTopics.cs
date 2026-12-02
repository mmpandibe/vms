namespace Vms.Support.Domain;

/// <summary>For: vendor, staff or all.</summary>
public sealed record HelpTopic(string Code, string For, string Title, string Text, string? Path);

/// <summary>The public help texts. Only these and the question go to the help assistant (AI-09).</summary>
public static class HelpTopics
{
    public static readonly IReadOnlyList<HelpTopic> All =
    [
        new("sign-in", "all", "Sign in and passkeys", "Use your email and password, or a passkey. Staff also confirm with a one-time code. If you forget your password, choose Reset my password on the sign-in page.", "/account"),
        new("privacy", "all", "Your data and permissions", "On the page My privacy you see the policies you accepted and can give or take back every optional permission, such as help by AI.", "/my-privacy"),
        new("ai", "all", "What AI does here", "AI only suggests. People decide. Names, contact details and bank data are removed before anything is sent, and you can always continue without AI.", null),
        new("registration", "vendor", "Register with your resume", "Upload your resume as PDF or Word, check the suggested answers, and send the form. You can stop and finish later.", "/registration"),
        new("onboarding", "vendor", "How the onboarding goes on", "After the registration come the NDA, the HR review, the BU review, a test for some services, the contract, the bank details and your capacity. The status page shows where you are.", "/onboarding"),
        new("tests", "vendor", "Do a test", "Download the test file, do the work, and upload the result before the due date. You see the result status, and a reviewer may ask for corrections.", "/assessments"),
        new("contracts", "vendor", "Sign your contracts", "Read the MSA first, then the SOW with your rate. If the rate is not right, send the SOW back with a reason.", "/contracts"),
        new("bank", "vendor", "Give your bank details", "Enter the account that pays you. Screens show the last four digits only, and Finance checks every change.", "/bank"),
        new("capacity", "vendor", "Set your capacity and absences", "Tell how much you can take each day, and enter days away. You are not asked for a health reason.", "/capacity"),
        new("work", "vendor", "Work on a job", "Download the files on My work, upload the result with the file name that the page shows, then send it with the real amount. You can reject a new job with a reason.", "/assignments"),
        new("feedback", "vendor", "Answer feedback", "The Project Manager gives feedback after you sent a result. Reply until it is closed.", "/my-feedback"),
        new("performance", "vendor", "Your score and how to contest it", "My performance shows every part of your score and your ratings. If something is wrong, contest it with a reason, and a BU Head decides.", "/my-performance"),
        new("invoices", "vendor", "Check your invoice", "VMS prepares the invoice from your completed jobs. When the Project Manager approved it, accept it or reject it with a reason. Finance pays outside VMS and marks it as paid.", "/my-invoices"),
        new("review", "staff", "Review an application", "Open Applications, choose one that waits for you, and save your decision with a reason where it is asked.", "/applications"),
        new("jobs", "staff", "Add files and allocate jobs", "Add files under Jobs and allocation. The rule of the title gives them to a vendor. Jobs that no rule can give away wait for a person.", "/jobs"),
        new("quality", "staff", "Check results", "Open a job in quality check, download the result, and pass it or send it back with remarks.", "/jobs"),
        new("staff-feedback", "staff", "Give feedback", "Open a job with a sent result and write feedback. Choose the type, because positive and negative types count for the score.", "/feedback"),
        new("scores", "staff", "Scores and ratings", "The score is calculated by a fixed formula. Ratings are confirmed by a person, and vendors can contest both.", "/performance"),
        new("staff-invoices", "staff", "Approve invoices", "Check the amounts, correct them with a reason, and approve. The vendor and Finance approve after you. Nothing is approved by time.", "/invoices"),
        new("reports", "staff", "Reports", "Choose a report and a period. Reports hold counts and no names, and can be saved as CSV.", "/reports"),
    ];

    public static IReadOnlyList<HelpTopic> For(bool vendor) => [.. All.Where(t => t.For == "all" || t.For == (vendor ? "vendor" : "staff"))];
}
