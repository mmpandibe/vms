using Microsoft.EntityFrameworkCore;
using Vms.Contracts;
using Vms.Identity.Data;
using Vms.Security;

namespace Vms.Identity.Application;

/// <summary>The rules of all roles, kept for a short time.</summary>
internal sealed class RuleCache(TimeProvider clock)
{
    private Loaded? last;

    public async Task<Dictionary<(string Kind, string Item, string Role), char>> GetAsync(IdentityDbContext db, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        if (last is { } known && known.Until > now)
        {
            return known.Rules;
        }

        var at = now.UtcDateTime;
        var loaded = await db.PermissionRules.AsNoTracking().Where(r => r.EffectiveFrom <= at && (r.EffectiveTo == null || r.EffectiveTo > at)).ToListAsync(ct);
        var rules = loaded.GroupBy(r => (r.RuleKind, r.ItemCode, r.RoleCode)).ToDictionary(g => g.Key, g => g.MaxBy(r => r.VersionNo)!.AccessCode[0]);
        last = new Loaded(rules, now.AddMinutes(1));
        return rules;
    }

    private sealed record Loaded(Dictionary<(string Kind, string Item, string Role), char> Rules, DateTimeOffset Until);
}

internal sealed class Permissions(IdentityDbContext db, RuleCache cache) : IPermissions
{
    private readonly Dictionary<Guid, IReadOnlyCollection<string>> known = [];

    public async Task<IReadOnlyCollection<string>> RolesAsync(Guid userId, CancellationToken ct)
    {
        if (known.TryGetValue(userId, out var roles))
        {
            return roles;
        }

        // Read on every request, so that a removed role stops working at once.
        var type = await db.Users.AsNoTracking().Where(u => u.Id == userId && u.State == "Active").Select(u => u.UserType).SingleOrDefaultAsync(ct);
        roles = type switch
        {
            null => [],
            "Vendor" => ["Vendor"],
            _ => await (from r in db.UserRoles.AsNoTracking() join d in db.Roles.AsNoTracking() on r.RoleCode equals d.RoleCode where r.UserId == userId && r.EndedAt == null && d.IsActive select r.RoleCode).Distinct().ToListAsync(ct),
        };
        known[userId] = roles;
        return roles;
    }

    public async Task<bool> CanAsync(Guid userId, string action, CancellationToken ct) => await WidestAsync(userId, "action", action, ct) == 'F';

    public async Task<IReadOnlyCollection<string>> ActionsAsync(Guid userId, CancellationToken ct)
    {
        var roles = await RolesAsync(userId, ct);
        return [.. (await cache.GetAsync(db, ct)).Where(r => r.Key.Kind == "action" && r.Value == 'F' && roles.Contains(r.Key.Role)).Select(r => r.Key.Item).Distinct().Order()];
    }

    public Task<char> FieldAsync(Guid userId, string item, CancellationToken ct) => WidestAsync(userId, "field", item, ct);

    public Task<char> ScreenAsync(Guid userId, string item, CancellationToken ct) => WidestAsync(userId, "screen", item, ct);

    private async Task<char> WidestAsync(Guid userId, string kind, string item, CancellationToken ct)
    {
        var rules = await cache.GetAsync(db, ct);
        var widest = FieldAccess.None;
        foreach (var role in await RolesAsync(userId, ct))
        {
            if (rules.TryGetValue((kind, item, role), out var letter) && Level(letter) > widest)
            {
                widest = Level(letter);
            }
        }

        return Letter(widest);
    }

    private static FieldAccess Level(char letter) => letter switch
    {
        'F' => FieldAccess.Full,
        'E' => FieldAccess.Edit,
        'V' => FieldAccess.View,
        'M' => FieldAccess.Masked,
        'A' => FieldAccess.Aggregate,
        'R' => FieldAccess.Reset,
        _ => FieldAccess.None,
    };

    private static char Letter(FieldAccess a) => a switch
    {
        FieldAccess.Full => 'F',
        FieldAccess.Edit => 'E',
        FieldAccess.View => 'V',
        FieldAccess.Masked => 'M',
        FieldAccess.Aggregate => 'A',
        FieldAccess.Reset => 'R',
        _ => 'N',
    };
}
