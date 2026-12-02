using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Vms.Contracts;
using Vms.Identity.Data;
using Vms.Security;
using Vms.Security.Data;
using Vms.Security.Keys;
using Vms.Shared;

namespace Vms.Identity.Application;

public sealed record NewStaff(string? Name, string? Email, string? Role, Guid? BusinessUnitId);

public sealed record UserSearch(string? Text, string? Type, string? State, int? Page);

/// <summary>Staff accounts and roles. A role works only after a second person approved it.</summary>
public sealed class UserAdmin : IPeople
{
    public const string AdminRole = "TechnologyAdmin";
    public const string ApproverRole = "HrTeam";
    private const int PageSize = 25;
    private static readonly TimeSpan InviteLife = TimeSpan.FromDays(7);
    private readonly IdentityDbContext db;
    private readonly DbSession session;
    private readonly IPiiProtector pii;
    private readonly IFingerprints fingerprints;
    private readonly ISubjects subjects;
    private readonly ISubjectKeys keys;
    private readonly IPermissions permissions;
    private readonly IAuditLog audit;
    private readonly IEmails emails;
    private readonly Passwords passwords;
    private readonly OneTimeCodes codes;
    private readonly Sessions sessions;
    private readonly IdentitySettings settings;
    private readonly TimeProvider clock;

    internal UserAdmin(IdentityDbContext db, DbSession session, IPiiProtector pii, IFingerprints fingerprints, ISubjects subjects, ISubjectKeys keys, IPermissions permissions, IAuditLog audit, IEmails emails, Passwords passwords, OneTimeCodes codes, Sessions sessions, IOptions<IdentitySettings> settings, TimeProvider clock)
    {
        (this.db, this.session, this.pii, this.fingerprints, this.subjects, this.keys, this.permissions, this.audit, this.emails, this.passwords, this.codes, this.sessions, this.settings, this.clock) =
            (db, session, pii, fingerprints, subjects, keys, permissions, audit, emails, passwords, codes, sessions, settings.Value, clock);
    }

    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    /// <summary>Names and emails are opened in memory, because SQL Server cannot search encrypted text.</summary>
    public async Task<object> SearchAsync(Guid reader, UserSearch q, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(q);
        var users = await db.Users.AsNoTracking()
            .Where(u => (q.Type == null || u.UserType == q.Type) && (q.State == null || u.State == q.State))
            .Select(u => new UserRow(u.Id, u.SubjectId, u.UserType, u.State, u.EmailEnc, u.LastSignInAt, u.IsMfaRequired)).ToListAsync(ct);
        var staffAccess = await permissions.FieldAsync(reader, "VM-037", ct);
        var vendorAccess = await permissions.FieldAsync(reader, "VM-002", ct);
        await keys.PreloadAsync([.. users.Select(u => u.SubjectId)], DataGroup.Profile, ct);
        var profiles = await db.StaffProfiles.AsNoTracking().ToDictionaryAsync(p => p.UserId, ct);
        var shown = new List<ShownUser>(users.Count);
        foreach (var u in users)
        {
            var access = u.UserType == "Staff" ? staffAccess : vendorAccess;
            var email = await ShowAsync(access, () => pii.UnprotectAsync(u.EmailEnc, Places.UserEmail(u.Id, u.SubjectId), ct), Masks.Email);
            var name = profiles.TryGetValue(u.Id, out var p) ? await ShowAsync(staffAccess, () => pii.UnprotectAsync(p.NameEnc, Places.StaffName(u.Id, u.SubjectId), ct), _ => "***") : null;
            shown.Add(new ShownUser(u, name, email));
        }

        // Searching uses only what the reader may see, so it cannot be used to guess the rest.
        var text = q.Text?.Trim();
        var found = shown.Where(s => string.IsNullOrEmpty(text) || Has(s.Name, text) || Has(s.Email, text))
            .OrderBy(s => s.Name ?? s.Email ?? string.Empty, StringComparer.OrdinalIgnoreCase).ThenBy(s => s.Row.Id).ToList();
        var page = Math.Max(0, q.Page ?? 0);
        var part = found.Skip(page * PageSize).Take(PageSize).ToList();
        var ids = part.Select(s => s.Row.Id).ToList();
        var roles = await (from r in db.UserRoles.AsNoTracking() join d in db.Roles.AsNoTracking() on r.RoleCode equals d.RoleCode where ids.Contains(r.UserId) && r.EndedAt == null select new { r.UserId, d.Name }).ToListAsync(ct);
        await session.RunAsync(t => audit.WriteAsync(new AuditEvent("user.list", "identity.User", null) { ActorUserId = reader, FieldGroups = "Profile" }, t), ct);
        return new
        {
            Total = found.Count,
            Page = page,
            Pages = Math.Max(1, (found.Count + PageSize - 1) / PageSize),
            Users = part.Select(s => new { s.Row.Id, s.Row.UserType, s.Row.State, s.Name, s.Email, s.Row.LastSignInAt, Roles = roles.Where(r => r.UserId == s.Row.Id).Select(r => r.Name) }),
        };
    }

    public async Task<object?> DetailAsync(Guid reader, Guid id, CancellationToken ct)
    {
        var u = await db.Users.AsNoTracking().Where(x => x.Id == id).Select(x => new UserRow(x.Id, x.SubjectId, x.UserType, x.State, x.EmailEnc, x.LastSignInAt, x.IsMfaRequired)).SingleOrDefaultAsync(ct);
        if (u is null)
        {
            return null;
        }

        var access = await permissions.FieldAsync(reader, u.UserType == "Staff" ? "VM-037" : "VM-002", ct);
        var profile = await db.StaffProfiles.AsNoTracking().SingleOrDefaultAsync(p => p.UserId == id, ct);
        var unit = profile?.BusinessUnitId is { } b ? await db.BusinessUnits.AsNoTracking().Where(x => x.Id == b).Select(x => x.Name).SingleOrDefaultAsync(ct) : null;
        var roles = await (from r in db.UserRoles.AsNoTracking() join d in db.Roles.AsNoTracking() on r.RoleCode equals d.RoleCode where r.UserId == id && r.EndedAt == null orderby d.Name select new { r.Id, r.RoleCode, Name = r.BusinessUnitId == null ? d.Name : d.Name + ", " + db.BusinessUnits.Where(b => b.Id == r.BusinessUnitId).Select(b => b.Name).First(), r.GrantedAt }).ToListAsync(ct);
        var open = await (from r in db.RoleRequests.AsNoTracking() join d in db.Roles.AsNoTracking() on r.RoleCode equals d.RoleCode where r.UserId == id && r.State == "Open" select new { r.Id, d.Name, r.RequestedAt }).ToListAsync(ct);
        var mfa = await db.MfaMethods.CountAsync(m => m.UserId == id && m.Kind != MfaKind.Pending, ct);
        await session.RunAsync(t => audit.WriteAsync(new AuditEvent("user.view", "identity.User", id) { ActorUserId = reader, FieldGroups = "Profile" }, t), ct);
        return new
        {
            u.Id,
            u.UserType,
            u.State,
            Name = profile is null ? null : await ShowAsync(access, () => pii.UnprotectAsync(profile.NameEnc, Places.StaffName(u.Id, u.SubjectId), ct), _ => "***"),
            Email = await ShowAsync(access, () => pii.UnprotectAsync(u.EmailEnc, Places.UserEmail(u.Id, u.SubjectId), ct), Masks.Email),
            BusinessUnit = unit,
            Roles = roles,
            OpenRequests = open,
            u.LastSignInAt,
            u.IsMfaRequired,
            HasSecondStep = mfa > 0,
        };
    }

    public async Task<IReadOnlyDictionary<Guid, string>> NamesAsync(Guid readerUserId, IReadOnlyCollection<Guid> userIds, CancellationToken ct)
    {
        var result = new Dictionary<Guid, string> { [WellKnown.SystemUser] = "VMS", [WellKnown.LocalOperator] = "Set-up tool" };
        if (await permissions.FieldAsync(readerUserId, "VM-037", ct) is not ('F' or 'E' or 'V'))
        {
            return result;
        }

        var rows = await db.StaffProfiles.AsNoTracking().Where(p => userIds.Contains(p.UserId)).ToListAsync(ct);
        await keys.PreloadAsync([.. rows.Select(r => r.SubjectId)], DataGroup.Profile, ct);
        foreach (var r in rows)
        {
            if (await TryAsync(() => pii.UnprotectAsync(r.NameEnc, Places.StaffName(r.UserId, r.SubjectId), ct)) is { } name)
            {
                result[r.UserId] = name;
            }
        }

        return result;
    }

    /// <summary>Creates a staff account and asks for its first role. The invitation goes out when the role is approved.</summary>
    public async Task<string?> CreateAsync(Guid actor, NewStaff n, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(n);
        if (string.IsNullOrWhiteSpace(n.Name) || n.Name.Trim().Length > 100)
        {
            return "name";
        }

        if (!Accounts.IsEmail(n.Email))
        {
            return "email";
        }

        if (!await IsStaffRoleAsync(n.Role, ct))
        {
            return "role";
        }

        if (n.BusinessUnitId is { } unit && !await db.BusinessUnits.AnyAsync(b => b.Id == unit && b.IsActive, ct))
        {
            return "unit";
        }

        var email = n.Email!.Trim();
        var fp = await fingerprints.ComputeAsync(FingerprintField.Email, email, ct);
        if (await db.Users.AnyAsync(u => u.EmailFp == fp, ct))
        {
            return "email-used";
        }

        // Nobody knows this password. Hashing is slow on purpose, so it happens before the transaction.
        var unusable = passwords.Hash(OneTimeCodes.NewToken());

        await session.RunAsync(
            async token =>
            {
                var id = await AddStaffAsync(n.Name.Trim(), email, fp, unusable, n.BusinessUnitId, token);
                db.RoleRequests.Add(NewRequest(id, n.Role!, n.BusinessUnitId, actor));
                await db.SaveChangesAsync(token);
                await audit.WriteAsync(new AuditEvent("user.create", "identity.User", id) { ActorUserId = actor, FieldGroups = "Profile" }, token);
                await audit.WriteAsync(new AuditEvent("role.request", "identity.User", id) { ActorUserId = actor, Purpose = n.Role }, token);
            },
            ct);
        return null;
    }

    public async Task<string?> RequestRoleAsync(Guid actor, Guid userId, string? role, Guid? unit, CancellationToken ct)
    {
        if (!await IsStaffRoleAsync(role, ct) || !await db.Users.AnyAsync(u => u.Id == userId && u.UserType == "Staff", ct))
        {
            return "role";
        }

        if (unit is { } u && !await db.BusinessUnits.AnyAsync(b => b.Id == u && b.IsActive, ct))
        {
            return "unit";
        }

        // The same role may be held for several units.
        if (await db.UserRoles.AnyAsync(r => r.UserId == userId && r.RoleCode == role && r.BusinessUnitId == unit && r.EndedAt == null, ct)
            || await db.RoleRequests.AnyAsync(r => r.UserId == userId && r.RoleCode == role && r.BusinessUnitId == unit && r.State == "Open", ct))
        {
            return "already";
        }

        await session.RunAsync(
            async token =>
            {
                await session.JoinAsync(db, token);
                db.RoleRequests.Add(NewRequest(userId, role!, unit, actor));
                await db.SaveChangesAsync(token);
                await audit.WriteAsync(new AuditEvent("role.request", "identity.User", userId) { ActorUserId = actor, Purpose = role }, token);
            },
            ct);
        return null;
    }

    public async Task<object> OpenRequestsAsync(Guid reader, CancellationToken ct)
    {
        var rows = await (from r in db.RoleRequests.AsNoTracking()
                          join d in db.Roles.AsNoTracking() on r.RoleCode equals d.RoleCode
                          where r.State == "Open"
                          orderby r.RequestedAt
                          select new { r.Id, r.UserId, Role = d.Name, Unit = db.BusinessUnits.Where(b => b.Id == r.BusinessUnitId).Select(b => b.Name).FirstOrDefault(), d.IsMfaRequired, r.RequestedByUserId, r.RequestedAt }).ToListAsync(ct);
        var names = await NamesAsync(reader, [.. rows.SelectMany(r => new[] { r.UserId, r.RequestedByUserId }).Distinct()], ct);
        return rows.Select(r => new { r.Id, Role = r.Unit is null ? r.Role : r.Role + ", " + r.Unit, r.IsMfaRequired, r.RequestedAt, Person = names.GetValueOrDefault(r.UserId), RequestedBy = names.GetValueOrDefault(r.RequestedByUserId), MayDecide = r.RequestedByUserId != reader && r.UserId != reader });
    }

    /// <summary>The second person decides. Never the one who asked, and never about oneself.</summary>
    public async Task<string?> DecideAsync(Guid actor, Guid requestId, bool approve, CancellationToken ct)
    {
        string? problem = "not-found";
        (string Email, Guid Id, string Secret)? invite = null;
        await session.RunAsync(
            async token =>
            {
                await session.JoinAsync(db, token);
                db.ChangeTracker.Clear();
                var r = await db.RoleRequests.FromSql($"SELECT * FROM [identity].[RoleRequest] WITH (UPDLOCK, ROWLOCK) WHERE [Id] = {requestId}").SingleOrDefaultAsync(token);
                if (r is null || r.State != "Open")
                {
                    return;
                }

                if (r.RequestedByUserId == actor || r.UserId == actor)
                {
                    problem = "second-person";
                    return;
                }

                problem = null;
                r.State = approve ? "Approved" : "Refused";
                r.DecidedByUserId = actor;
                r.DecidedAt = Now;
                var user = await db.Users.SingleAsync(u => u.Id == r.UserId, token);
                if (approve)
                {
                    db.UserRoles.Add(new UserRole { Id = SequentialId.Create(clock.GetUtcNow()), UserId = r.UserId, RoleCode = r.RoleCode, BusinessUnitId = r.BusinessUnitId, GrantedByUserId = r.RequestedByUserId, ApprovedByUserId = actor, GrantedAt = Now });
                    await db.SaveChangesAsync(token);
                    await UpdateMfaRuleAsync(user, token);

                    // A new right starts with a new sign-in.
                    await sessions.EndAsync(user.Id, null, null, "role-changed", token);
                    if (user.State == "Invited")
                    {
                        var (id, secret) = await InviteAsync(user, token);
                        invite = (await pii.UnprotectAsync(user.EmailEnc, Places.UserEmail(user), token), id, secret);
                    }
                }

                await db.SaveChangesAsync(token);
                await audit.WriteAsync(new AuditEvent(approve ? "role.approve" : "role.refuse", "identity.User", r.UserId) { ActorUserId = actor, Purpose = r.RoleCode }, token);
            },
            ct);
        if (invite is { } i)
        {
            await SendInviteAsync(i.Email, i.Id, i.Secret, ct);
        }

        return problem;
    }

    /// <summary>Sends a new invitation, for example when the first one ran out.</summary>
    public async Task<string?> InviteAgainAsync(Guid actor, Guid userId, CancellationToken ct)
    {
        string? problem = "not-found";
        (string Email, Guid Id, string Secret)? invite = null;
        await session.RunAsync(
            async token =>
            {
                await session.JoinAsync(db, token);
                var user = await db.Users.SingleOrDefaultAsync(u => u.Id == userId && u.State == "Invited", token);
                if (user is null || !await db.UserRoles.AnyAsync(r => r.UserId == userId && r.EndedAt == null, token))
                {
                    return;
                }

                problem = null;
                var (id, secret) = await InviteAsync(user, token);
                invite = (await pii.UnprotectAsync(user.EmailEnc, Places.UserEmail(user), token), id, secret);
                await audit.WriteAsync(new AuditEvent("user.invite", "identity.User", userId) { ActorUserId = actor }, token);
            },
            ct);
        if (invite is { } i)
        {
            await SendInviteAsync(i.Email, i.Id, i.Secret, ct);
        }

        return problem;
    }

    /// <summary>Taking a role away needs no second person, because it only reduces rights.</summary>
    public async Task<string?> EndRoleAsync(Guid actor, Guid userRoleId, CancellationToken ct)
    {
        string? problem = "not-found";
        await session.RunAsync(
            async token =>
            {
                await session.JoinAsync(db, token);
                await LockAdminAsync(token);
                var r = await db.UserRoles.SingleOrDefaultAsync(x => x.Id == userRoleId && x.EndedAt == null, token);
                if (r is null)
                {
                    return;
                }

                if (await IsLastAsync(r.RoleCode, r.UserId, token))
                {
                    problem = "last-person";
                    return;
                }

                problem = null;
                r.EndedAt = Now;
                await db.SaveChangesAsync(token);
                await UpdateMfaRuleAsync(await db.Users.SingleAsync(u => u.Id == r.UserId, token), token);
                await db.SaveChangesAsync(token);
                await sessions.EndAsync(r.UserId, null, null, "role-changed", token);
                await audit.WriteAsync(new AuditEvent("role.end", "identity.User", r.UserId) { ActorUserId = actor, Purpose = r.RoleCode }, token);
            },
            ct);
        return problem;
    }

    public async Task<string?> SetStateAsync(Guid actor, Guid userId, bool suspend, CancellationToken ct)
    {
        string? problem = "not-found";
        await session.RunAsync(
            async token =>
            {
                await session.JoinAsync(db, token);
                await LockAdminAsync(token);
                var u = await db.Users.SingleOrDefaultAsync(x => x.Id == userId, token);
                if (u is null || u.State != (suspend ? "Active" : "Suspended"))
                {
                    return;
                }

                if (userId == actor)
                {
                    problem = "not-yourself";
                    return;
                }

                if (suspend && (await IsLastAsync(AdminRole, userId, token) || await IsLastAsync(ApproverRole, userId, token)))
                {
                    problem = "last-person";
                    return;
                }

                problem = null;
                u.State = suspend ? "Suspended" : "Active";
                await db.SaveChangesAsync(token);
                if (suspend)
                {
                    await sessions.EndAsync(userId, null, null, "suspended", token);
                }

                await audit.WriteAsync(new AuditEvent(suspend ? "user.suspend" : "user.reactivate", "identity.User", userId) { ActorUserId = actor }, token);
            },
            ct);
        return problem;
    }

    public async Task<object> ListsAsync(CancellationToken ct) => new
    {
        Roles = await db.Roles.AsNoTracking().Where(r => r.IsActive && r.RoleCode != "Vendor").OrderBy(r => r.Name).Select(r => new { r.RoleCode, r.Name, r.IsMfaRequired }).ToListAsync(ct),
        Units = await db.BusinessUnits.AsNoTracking().Where(b => b.IsActive).OrderBy(b => b.Name).Select(b => new { b.Id, b.Name }).ToListAsync(ct),
    };

    public async Task<bool> AddUnitAsync(Guid actor, string? name, CancellationToken ct)
    {
        var clean = name?.Trim();
        if (string.IsNullOrEmpty(clean) || clean.Length > 100 || await db.BusinessUnits.AnyAsync(b => b.Name == clean, ct))
        {
            return false;
        }

        await session.RunAsync(
            async token =>
            {
                await session.JoinAsync(db, token);
                var id = SequentialId.Create(clock.GetUtcNow());
                db.BusinessUnits.Add(new BusinessUnit { Id = id, Code = "BU-" + id.ToString("N")[..8], Name = clean, IsActive = true });
                await db.SaveChangesAsync(token);
                await audit.WriteAsync(new AuditEvent("unit.create", "identity.BusinessUnit", id) { ActorUserId = actor }, token);
            },
            ct);
        return true;
    }

    /// <summary>Set-up tool: the very first administrator and approver. Gives a one-time link, or null when there already is one.</summary>
    public async Task<string?> CreateFirstAsync(string name, string email, string role, CancellationToken ct)
    {
        if (role is not (AdminRole or ApproverRole) || !Accounts.IsEmail(email) || string.IsNullOrWhiteSpace(name))
        {
            return null;
        }

        var fp = await fingerprints.ComputeAsync(FingerprintField.Email, email, ct);
        var unusable = passwords.Hash(OneTimeCodes.NewToken());
        string? link = null;
        await session.RunAsync(
            async token =>
            {
                await session.JoinAsync(db, token);
                await LockAdminAsync(token);

                // The same person may get a new link until they have chosen a password.
                var earlier = await (from r in db.UserRoles join u in db.Users on r.UserId equals u.Id where r.RoleCode == role && r.GrantedByUserId == WellKnown.LocalOperator orderby r.GrantedAt select u).FirstOrDefaultAsync(token);
                if (earlier is not null || await db.Users.AnyAsync(u => u.EmailFp == fp, token))
                {
                    if (earlier is { State: "Invited" } && earlier.EmailFp.SequenceEqual(fp))
                    {
                        var (again, key) = await InviteAsync(earlier, token);
                        link = Link(again, key);
                    }

                    return;
                }

                var id = await AddStaffAsync(name.Trim(), email, fp, unusable, null, token);
                db.UserRoles.Add(new UserRole { Id = SequentialId.Create(clock.GetUtcNow()), UserId = id, RoleCode = role, GrantedByUserId = WellKnown.LocalOperator, ApprovedByUserId = WellKnown.SystemUser, GrantedAt = Now });
                await db.SaveChangesAsync(token);
                var user = await db.Users.SingleAsync(u => u.Id == id, token);
                await UpdateMfaRuleAsync(user, token);
                var (codeId, secret) = await InviteAsync(user, token);
                await db.SaveChangesAsync(token);
                await audit.WriteAsync(new AuditEvent("user.create-first", "identity.User", id) { ActorUserId = WellKnown.LocalOperator, Purpose = role }, token);
                link = Link(codeId, secret);
            },
            ct);
        return link;
    }

    private static bool Has(string? value, string text) => value?.Contains(text, StringComparison.OrdinalIgnoreCase) == true;

    private static async Task<string?> ShowAsync(char access, Func<Task<string>> open, Func<string, string> mask)
    {
        if (access is not ('F' or 'E' or 'V' or 'M'))
        {
            return null;
        }

        var value = await TryAsync(open);
        return value is null ? null : access == 'M' ? mask(value) : value;
    }

    private static async Task<string?> TryAsync(Func<Task<string>> open)
    {
        try
        {
            return await open();
        }
        catch (PiiUnavailableException)
        {
            // Deleted, or damaged: the list must still work.
            return null;
        }
    }

    private Task SendInviteAsync(string email, Guid id, string secret, CancellationToken ct) => emails.SendAsync(
        new EmailMessage(email, "Your VMS account", $"You have an account for VMS. Open this link within 7 days to choose a password:\n\n{Link(id, secret)}\n\nAfterwards you will set up a second sign-in step if your role needs one."), ct);

    private string Link(Guid id, string secret) => $"{settings.WebAddress}/reset-password#id={id:D}&key={secret}&new=1";

    private async Task<(Guid Id, string Secret)> InviteAsync(User user, CancellationToken ct)
    {
        // Only the newest invitation works.
        await db.EmailCodes.Where(c => c.UserId == user.Id && c.Purpose == "invite" && c.UsedAt == null).ExecuteUpdateAsync(u => u.SetProperty(c => c.UsedAt, Now), ct);
        var id = SequentialId.Create(clock.GetUtcNow());
        var secret = OneTimeCodes.NewToken();
        db.EmailCodes.Add(new EmailCode { Id = id, EmailFp = user.EmailFp, UserId = user.Id, Purpose = "invite", CodeHash = await codes.HashAsync("invite", id, secret, ct), ExpiresAt = Now + InviteLife });
        await db.SaveChangesAsync(ct);
        return (id, secret);
    }

    private async Task<Guid> AddStaffAsync(string name, string email, byte[] fp, string passwordHash, Guid? unit, CancellationToken ct)
    {
        var subject = await subjects.CreateAsync(SubjectType.Staff, ct);
        await session.JoinAsync(db, ct);
        var id = SequentialId.Create(clock.GetUtcNow());
        db.Users.Add(new User
        {
            Id = id,
            SubjectId = subject,
            UserType = "Staff",
            State = "Invited",
            EmailEnc = await pii.ProtectAsync(email, Places.UserEmail(id, subject), ct),
            EmailFp = fp,
            PasswordHash = passwordHash,
            SecurityStamp = Guid.NewGuid().ToString("N"),
            CreatedAt = Now,
        });
        db.StaffProfiles.Add(new StaffProfile { UserId = id, SubjectId = subject, NameEnc = await pii.ProtectAsync(name, Places.StaffName(id, subject), ct), BusinessUnitId = unit });
        await db.SaveChangesAsync(ct);
        return id;
    }

    private RoleRequest NewRequest(Guid userId, string role, Guid? unit, Guid actor) =>
        new() { Id = SequentialId.Create(clock.GetUtcNow()), UserId = userId, RoleCode = role, BusinessUnitId = unit, RequestedByUserId = actor, RequestedAt = Now, State = "Open" };

    private async Task<bool> IsStaffRoleAsync(string? role, CancellationToken ct) => role is not null and not "Vendor" && await db.Roles.AnyAsync(r => r.RoleCode == role && r.IsActive, ct);

    private async Task UpdateMfaRuleAsync(User user, CancellationToken ct) =>
        user.IsMfaRequired = await (from r in db.UserRoles join d in db.Roles on r.RoleCode equals d.RoleCode where r.UserId == user.Id && r.EndedAt == null && d.IsMfaRequired select r.Id).AnyAsync(ct);

    /// <summary>Someone must always be able to administer and to approve.</summary>
    private async Task<bool> IsLastAsync(string role, Guid userId, CancellationToken ct)
    {
        if (role is not (AdminRole or ApproverRole) || !await db.UserRoles.AnyAsync(r => r.UserId == userId && r.RoleCode == role && r.EndedAt == null, ct))
        {
            return false;
        }

        return !await (from r in db.UserRoles join u in db.Users on r.UserId equals u.Id where r.RoleCode == role && r.EndedAt == null && r.UserId != userId && u.State == "Active" select r.Id).AnyAsync(ct);
    }

    private Task<int> LockAdminAsync(CancellationToken ct) => db.Database.ExecuteSqlRawAsync(
        "DECLARE @r int; EXEC @r = sp_getapplock @Resource='vms-admin', @LockMode='Exclusive', @LockOwner='Transaction', @LockTimeout=15000; IF @r < 0 THROW 50003, 'Administration is busy.', 1;", ct);

    private sealed record UserRow(Guid Id, Guid SubjectId, string UserType, string State, [property: Pii(DataGroup.Profile)] EncryptedValue EmailEnc, DateTime? LastSignInAt, bool IsMfaRequired);

    private sealed record ShownUser(UserRow Row, string? Name, string? Email);
}
