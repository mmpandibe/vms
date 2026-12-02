using Vms.Security;

namespace Vms.Onboarding.Data;

/// <summary>The rate of one SOW. A new proposal replaces the one before.</summary>
public sealed class CommercialTerm
{
    public Guid Id { get; set; }

    public Guid ContractId { get; set; }

    public Guid SubjectId { get; set; }

    public required string UnitCode { get; set; }

    [Pii(DataGroup.Contracts)]
    public required EncryptedValue RateEnc { get; set; }

    public required string CurrencyCode { get; set; }

    [Pii(DataGroup.Contracts)]
    public EncryptedValue? BudgetHoursEnc { get; set; }

    [Pii(DataGroup.Contracts)]
    public required EncryptedValue PaymentTermEnc { get; set; }

    public Guid ProposedByUserId { get; set; }

    public DateTime ProposedAt { get; set; }

    public Guid? ApprovedByUserId { get; set; }

    public DateOnly? EffectiveFrom { get; set; }

    public DateOnly? EffectiveTo { get; set; }

    public bool IsReplaced { get; set; }
}
