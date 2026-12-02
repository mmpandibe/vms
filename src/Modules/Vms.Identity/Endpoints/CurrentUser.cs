using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;
using Vms.Contracts;
using Vms.Identity.Application;

namespace Vms.Identity.Endpoints;

internal sealed class CurrentUser(IHttpContextAccessor http, IOptions<IdentitySettings> settings, TimeProvider clock) : ICurrentUser
{
    public Guid UserId => Session.UserId;

    public Guid SubjectId => Session.SubjectId;

    public bool IsRecent => Session.StrongAt >= clock.GetUtcNow().UtcDateTime.AddMinutes(-settings.Value.RecentMinutes);

    private ActiveSession Session => SessionAuthentication.Current(http.HttpContext ?? throw new InvalidOperationException("No request."));
}
