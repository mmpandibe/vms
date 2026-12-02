using Vms.Contracts;
using Vms.Privacy.Data;
using Vms.Security.Data;
using Vms.Shared;

namespace Vms.Privacy.Application;

internal sealed class Subjects(PrivacyDbContext db, DbSession session, TimeProvider clock) : ISubjects
{
    public async Task<Guid> CreateAsync(SubjectType type, CancellationToken ct)
    {
        await session.JoinAsync(db, ct);
        var subject = new Subject
        {
            Id = SequentialId.Create(clock.GetUtcNow()),
            SubjectType = type.ToString(),
            CreatedAt = clock.GetUtcNow().UtcDateTime,
        };
        db.Subjects.Add(subject);
        await db.SaveChangesAsync(ct);
        return subject.Id;
    }
}
