using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Vms.Contracts;
using Vms.Identity.Data;
using Vms.Shared;

namespace Vms.Identity.Application;

/// <summary>The approved roles and rules (requirements, Appendices A and B) and the rights of later stages.</summary>
public static class PermissionSeed
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    public static async Task ApplyAsync(IdentityDbContext db, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(db);
        var file = Load();
        foreach (var r in file.Roles)
        {
            if (!await db.Roles.AnyAsync(x => x.RoleCode == r.Code, ct))
            {
                db.Roles.Add(new Role { RoleCode = r.Code, Name = r.Name, IsMfaRequired = r.Mfa, IsActive = true });
            }
        }

        await db.SaveChangesAsync(ct);
        // Adds only what is new. Rules that exist are changed through an approved new version, never here.
        var known = (await db.PermissionRules.Select(x => new { x.RuleKind, x.ItemCode, x.RoleCode }).ToListAsync(ct)).Select(x => (x.RuleKind, x.ItemCode, x.RoleCode)).ToHashSet();
        var missing = file.Rules.Where(r => !known.Contains((r.Kind, r.Item, r.Role))).ToList();
        if (missing.Count > 0)
        {
            var now = DateTimeOffset.UtcNow;
            db.PermissionRules.AddRange(missing.Select(r => new PermissionRule
            {
                Id = SequentialId.Create(now),
                RuleKind = r.Kind,
                ItemCode = r.Item,
                RoleCode = r.Role,
                AccessCode = r.Access,
                VersionNo = file.Version,
                ApprovedByUserId = WellKnown.LocalOperator,
                EffectiveFrom = now.UtcDateTime.AddDays(-1),
            }));
            await db.SaveChangesAsync(ct);
        }
    }

    public static PermissionFile Load()
    {
        using var stream = typeof(PermissionSeed).Assembly.GetManifestResourceStream("Vms.Identity.Data.permissions.json")!;
        return JsonSerializer.Deserialize<PermissionFile>(stream, Options)!;
    }

    public sealed record PermissionFile(int Version, IReadOnlyList<RoleRow> Roles, IReadOnlyList<RuleRow> Rules);

    public sealed record RoleRow(string Code, string Name, bool Mfa);

    public sealed record RuleRow(string Kind, string Item, string Role, string Access);
}
