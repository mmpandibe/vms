namespace Vms.Security;

/// <summary>Access codes of the field matrix (requirements, Appendix A). No rule means None.</summary>
public enum FieldAccess
{
    None = 0,
    Reset = 1,
    Aggregate = 2,
    Masked = 3,
    View = 4,
    Edit = 5,
    Full = 6,
}
