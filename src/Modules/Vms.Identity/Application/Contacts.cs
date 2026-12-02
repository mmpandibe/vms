using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Vms.Contracts;
using Vms.Identity.Data;
using Vms.Security;
using Vms.Security.Keys;

namespace Vms.Identity.Application;

internal sealed class Contacts(IdentityDbContext db, IPiiProtector pii, IFingerprints fingerprints, IOptions<IdentitySettings> settings) : IContacts
{
    public string WebAddress => settings.Value.WebAddress;

    public async Task<string?> EmailOfAsync(Guid userId, CancellationToken ct)
    {
        var u = await db.Users.AsNoTracking().Where(x => x.Id == userId).Select(x => new { x.SubjectId, x.EmailEnc, x.State }).SingleOrDefaultAsync(ct);

        // Nothing is sent to an account that was erased.
        return u is null || u.State == "Erased" ? null : await pii.UnprotectAsync(u.EmailEnc, Places.UserEmail(userId, u.SubjectId), ct);
    }

    public async Task<(Guid UserId, Guid SubjectId)?> VendorOfEmailAsync(string email, CancellationToken ct)
    {
        var fp = await fingerprints.ComputeAsync(FingerprintField.Email, email, ct);
        var u = await db.Users.AsNoTracking().Where(x => x.EmailFp == fp && x.UserType == "Vendor" && x.State == "Active").Select(x => new { x.Id, x.SubjectId }).SingleOrDefaultAsync(ct);
        return u is null ? null : (u.Id, u.SubjectId);
    }

    public async Task<IReadOnlyList<string>> EmailsOfRoleAsync(string role, CancellationToken ct)
    {
        var users = await (from r in db.UserRoles.AsNoTracking()
                           join u in db.Users.AsNoTracking() on r.UserId equals u.Id
                           where r.RoleCode == role && r.EndedAt == null && u.State == "Active"
                           select new { u.Id, u.SubjectId, u.EmailEnc }).ToListAsync(ct);
        var result = new List<string>();
        foreach (var u in users)
        {
            result.Add(await pii.UnprotectAsync(u.EmailEnc, Places.UserEmail(u.Id, u.SubjectId), ct));
        }

        return result;
    }
}
