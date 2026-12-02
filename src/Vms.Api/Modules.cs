using Vms.Shared;

namespace Vms.Api;

public static class Modules
{
    /// <summary>Every module, listed by hand so that nothing is loaded by accident.</summary>
    public static IReadOnlyList<IVmsModule> All { get; } =
    [
        new Vms.Identity.IdentityModule(),
        new Vms.Privacy.PrivacyModule(),
        new Vms.Audit.AuditModule(),
        new Vms.Documents.DocumentsModule(),
        new Vms.Vendors.VendorsModule(),
        new Vms.Onboarding.OnboardingModule(),
        new Vms.Catalog.CatalogModule(),
        new Vms.Work.WorkModule(),
        new Vms.Feedback.FeedbackModule(),
        new Vms.Performance.PerformanceModule(),
        new Vms.Billing.BillingModule(),
        new Vms.Assistant.AssistantModule(),
        new Vms.Integration.IntegrationModule(),
        new Vms.Notifications.NotificationsModule(),
        new Vms.Support.SupportModule(),
    ];
}
