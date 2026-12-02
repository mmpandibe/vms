namespace Vms.Security;

/// <summary>Retention groups. Each person has one key per group (decision A-03).</summary>
public enum DataGroup
{
    Profile = 1,
    IdentityDocuments = 2,
    Finance = 3,
    Contracts = 4,
    Communication = 5,
}
