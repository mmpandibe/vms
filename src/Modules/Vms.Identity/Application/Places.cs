using Vms.Identity.Data;
using Vms.Security;

namespace Vms.Identity.Application;

/// <summary>Where each encrypted value of this module belongs.</summary>
internal static class Places
{
    public static PiiLocation UserEmail(User u) => new("identity.User", "EmailEnc", u.Id, u.SubjectId, DataGroup.Profile);

    public static PiiLocation UserDetails(Guid id, Guid subject) => new("identity.User", "SignUpDetailsEnc", id, subject, DataGroup.Profile);

    public static PiiLocation UserEmail(Guid id, Guid subject) => new("identity.User", "EmailEnc", id, subject, DataGroup.Profile);

    public static PiiLocation StaffName(Guid userId, Guid subject) => new("identity.StaffProfile", "NameEnc", userId, subject, DataGroup.Profile);

    public static PiiLocation PendingEmail(Guid id, Guid subject) => new("identity.PendingSignUp", "EmailEnc", id, subject, DataGroup.Profile);

    public static PiiLocation PendingDetails(Guid id, Guid subject) => new("identity.PendingSignUp", "DetailsEnc", id, subject, DataGroup.Profile);

    public static PiiLocation PendingIp(Guid id, Guid subject) => new("identity.PendingSignUp", "IpEnc", id, subject, DataGroup.Communication);

    public static PiiLocation MfaSecret(Guid id, Guid subject) => new("identity.MfaMethod", "SecretEnc", id, subject, DataGroup.Communication);

    public static PiiLocation SessionIp(Guid id, Guid subject) => new("identity.Session", "IpEnc", id, subject, DataGroup.Communication);

    public static PiiLocation AttemptIp(Guid id, Guid subject) => new("identity.SignInAttempt", "IpEnc", id, subject, DataGroup.Communication);
}
