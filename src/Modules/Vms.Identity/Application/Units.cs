using Microsoft.EntityFrameworkCore;
using Vms.Contracts;
using Vms.Identity.Data;
using Vms.Security;

namespace Vms.Identity.Application;

internal sealed class Units(IdentityDbContext db, IPiiProtector pii) : IUnits
{
    public async Task<IReadOnlyList<Unit>> ListAsync(CancellationToken ct) =>
        await db.BusinessUnits.AsNoTracking().Where(b => b.IsActive).OrderBy(b => b.Name).Select(b => new Unit(b.Id, b.Name)).ToListAsync(ct);

    public async Task<IReadOnlyCollection<Guid>> OfAsync(Guid userId, string role, CancellationToken ct) =>
        (await db.UserRoles.AsNoTracking().Where(r => r.UserId == userId && r.RoleCode == role && r.EndedAt == null && r.BusinessUnitId != null).Select(r => r.BusinessUnitId!.Value).ToListAsync(ct)).ToHashSet();

    public async Task<IReadOnlyList<Guid>> PeopleAsync(Guid unitId, string role, CancellationToken ct) =>
        await (from r in db.UserRoles.AsNoTracking()
               join u in db.Users.AsNoTracking() on r.UserId equals u.Id
               where r.RoleCode == role && r.EndedAt == null && r.BusinessUnitId == unitId && u.State == "Active"
               select u.Id).Distinct().ToListAsync(ct);

    public async Task<IReadOnlyList<string>> EmailsAsync(Guid unitId, string role, CancellationToken ct)
    {
        var users = await (from r in db.UserRoles.AsNoTracking()
                           join u in db.Users.AsNoTracking() on r.UserId equals u.Id
                           where r.RoleCode == role && r.EndedAt == null && r.BusinessUnitId == unitId && u.State == "Active"
                           select new { u.Id, u.SubjectId, u.EmailEnc }).ToListAsync(ct);
        var result = new List<string>();
        foreach (var u in users)
        {
            result.Add(await pii.UnprotectAsync(u.EmailEnc, Places.UserEmail(u.Id, u.SubjectId), ct));
        }

        return result;
    }
}
