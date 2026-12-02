using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Vms.Contracts;
using Vms.Identity.Data;
using Vms.Security;

namespace Vms.Identity.Application;

internal sealed class SignUpInfo(IdentityDbContext db, IPiiProtector pii) : ISignUpDetails
{
    public async Task<SignUpDetails?> FindAsync(Guid userId, CancellationToken ct)
    {
        var user = await db.Users.AsNoTracking().Where(u => u.Id == userId).Select(u => new { u.SubjectId, u.SignUpDetailsEnc }).SingleOrDefaultAsync(ct);
        return user?.SignUpDetailsEnc is null
            ? null
            : JsonSerializer.Deserialize<SignUpDetails>(await pii.UnprotectAsync(user.SignUpDetailsEnc, Places.UserDetails(userId, user.SubjectId), ct));
    }
}
