namespace Vms.Identity.Data;

/// <summary>Field, screen and action rules from Appendices A and B (GEN-05).</summary>
public sealed class PermissionRule
{
    public Guid Id { get; set; }

    public required string RuleKind { get; set; }

    /// <summary>VM-, UI- or action code.</summary>
    public required string ItemCode { get; set; }

    public required string RoleCode { get; set; }

    /// <summary>F, E, V, M, A, R or N.</summary>
    public required string AccessCode { get; set; }

    public string? ScopeCode { get; set; }

    public int VersionNo { get; set; }

    public Guid? ApprovedByUserId { get; set; }

    public DateTime EffectiveFrom { get; set; }

    public DateTime? EffectiveTo { get; set; }
}
