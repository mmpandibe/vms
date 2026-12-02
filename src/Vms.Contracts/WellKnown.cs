namespace Vms.Contracts;

public static class WellKnown
{
    /// <summary>The organization itself, for encrypted rows that belong to no person.</summary>
    public static readonly Guid OrganizationSubject = new("00000000-0000-0000-0000-000000000001");

    /// <summary>The person who runs the set-up tool on the server, for the very first accounts.</summary>
    public static readonly Guid LocalOperator = new("00000000-0000-0000-0000-000000000003");

    /// <summary>The application acting by itself, for example when it removes expired data.</summary>
    public static readonly Guid SystemUser = new("00000000-0000-0000-0000-000000000002");
}
