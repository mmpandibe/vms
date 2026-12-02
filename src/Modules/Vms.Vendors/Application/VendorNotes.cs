using Microsoft.EntityFrameworkCore;
using Vms.Contracts;
using Vms.Security;
using Vms.Security.Data;
using Vms.Shared;
using Vms.Vendors.Data;

namespace Vms.Vendors.Application;

internal sealed class VendorNotes(VendorsDbContext db, DbSession session, IPiiProtector pii, IPermissions permissions, IPeople people, IAuditLog audit, TimeProvider clock) : IVendorNotes
{
    public async Task<IReadOnlyList<StaffNoteView>?> ListAsync(Guid reader, Guid vendorId, CancellationToken ct)
    {
        if (await permissions.FieldAsync(reader, "VM-022", ct) is not ('F' or 'E' or 'V'))
        {
            return null;
        }

        var rows = await db.Notes.AsNoTracking().Where(n => n.VendorId == vendorId).OrderByDescending(n => n.CreatedAt).ToListAsync(ct);
        var names = await people.NamesAsync(reader, [.. rows.Select(r => r.AuthorUserId).Distinct()], ct);
        var result = new List<StaffNoteView>();
        foreach (var n in rows)
        {
            result.Add(new StaffNoteView(n.CreatedAt, names.GetValueOrDefault(n.AuthorUserId), await pii.UnprotectAsync(n.NoteEnc, Place(n.Id, n.SubjectId), ct)));
        }

        return result;
    }

    public async Task AddAsync(Guid author, Guid vendorId, string text, CancellationToken ct)
    {
        var subject = await db.Vendors.AsNoTracking().Where(v => v.Id == vendorId).Select(v => v.SubjectId).SingleAsync(ct);
        var id = SequentialId.Create(clock.GetUtcNow());
        var content = await pii.ProtectAsync(text, Place(id, subject), ct);
        await session.RunAsync(
            async token =>
            {
                await session.JoinAsync(db, token);
                db.Notes.Add(new StaffNote { Id = id, VendorId = vendorId, SubjectId = subject, NoteEnc = content, AuthorUserId = author, CreatedAt = clock.GetUtcNow().UtcDateTime });
                await db.SaveChangesAsync(token);
                await audit.WriteAsync(new AuditEvent("vendor.note", "vendors.StaffNote", id) { ActorUserId = author, FieldGroups = nameof(DataGroup.Communication) }, token);
            },
            ct);
    }

    private static PiiLocation Place(Guid id, Guid subject) => new("vendors.StaffNote", "NoteEnc", id, subject, DataGroup.Communication);
}
