using Microsoft.EntityFrameworkCore;
using Vms.Audit.Data;
using Vms.Contracts;
using Vms.Security.Data;

namespace Vms.Audit.Application;

public sealed record AuditQuery(DateTime? From, DateTime? To, string? Action, Guid? ActorUserId, long? Before, int? Size);

/// <summary>Reads the log. Reading it is itself written to the log.</summary>
public sealed class AuditReader(AuditDbContext db, DbSession session, IAuditLog audit, IPeople people)
{
    public async Task<object> ReadAsync(Guid reader, AuditQuery q, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(q);
        var size = Math.Clamp(q.Size ?? 50, 1, 200);
        var query = db.Entries.AsNoTracking();
        if (q.From is { } from)
        {
            query = query.Where(e => e.EntryAt >= from);
        }

        if (q.To is { } to)
        {
            query = query.Where(e => e.EntryAt < to);
        }

        if (!string.IsNullOrWhiteSpace(q.Action))
        {
            var action = q.Action.Trim();
            query = query.Where(e => e.ActionCode.StartsWith(action));
        }

        if (q.ActorUserId is { } actor)
        {
            query = query.Where(e => e.ActorUserId == actor);
        }

        if (q.Before is { } before)
        {
            query = query.Where(e => e.EntryNo < before);
        }

        var rows = await query.OrderByDescending(e => e.EntryNo).Take(size + 1).ToListAsync(ct);
        var page = rows.Take(size).ToList();
        var ids = page.Select(e => e.ActorUserId).OfType<Guid>().Distinct().ToList();
        var names = await people.NamesAsync(reader, ids, ct);
        await session.RunAsync(t => audit.WriteAsync(new AuditEvent("audit.read", "audit.Entry", null) { ActorUserId = reader }, t), ct);
        return new
        {
            Entries = page.Select(e => new { e.EntryNo, At = e.EntryAt, e.ActorUserId, Actor = e.ActorUserId is { } a && names.TryGetValue(a, out var n) ? n : null, Action = e.ActionCode, e.RecordType, e.RecordId, e.FieldGroups, Purpose = e.PurposeCode, Result = e.ResultCode }),
            More = rows.Count > size,
        };
    }
}
