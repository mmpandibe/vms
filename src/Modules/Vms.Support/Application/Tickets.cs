using Microsoft.EntityFrameworkCore;
using Vms.Contracts;
using Vms.Security;
using Vms.Security.Data;
using Vms.Shared;
using Vms.Support.Data;

namespace Vms.Support.Application;

public sealed record NewTicket(string? Category, string? Text);

public sealed record TicketText(string? Text, bool Close, string? Version);

/// <summary>Help requests of vendors: HR queries, and technical or general ones (HLP-01).</summary>
public sealed class Tickets(SupportDbContext db, DbSession session, RecordKeys keys, IPiiProtector pii, IAuditLog audit, IPermissions permissions, IVendorProfiles profiles, IVendorDetails details, IPeople people, IContacts contacts, IEmails emails, TimeProvider clock) : IStartPart
{
    private const string RecordType = "support.Ticket";

    private static readonly IReadOnlyList<(string Code, string Name, string Action, string Role)> Categories =
    [
        ("HR", "HR query", "support.hr", "HrTeam"), ("TECH", "Technical query", "support.tech", "TechnologyAdmin"), ("GENERAL", "General query", "support.tech", "TechnologyAdmin"),
    ];

    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public static IReadOnlyList<CodeItem> CategoryItems => [.. Categories.Select(c => new CodeItem(c.Code, c.Name))];

    /// <summary>The vendor's own requests, or those that this person answers.</summary>
    public async Task<object> ListAsync(ICurrentUser me, bool own, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        var codes = await CodesAsync(me, ct);
        var rows = await db.Tickets.AsNoTracking().Where(t => own ? t.UserId == me.UserId : codes.Contains(t.CategoryCode)).OrderBy(t => t.State == "Closed").ThenByDescending(t => t.CreatedAt).ThenByDescending(t => t.Id).Take(500).ToListAsync(ct);
        var result = new List<object>();
        foreach (var t in rows)
        {
            result.Add(new { Key = t.RecordKey, Category = CategoryName(t.CategoryCode), t.State, Label = Label(t.State), t.CreatedAt, By = own ? null : await NameAsync(me, t, ct) });
        }

        if (!own)
        {
            await AuditReadAsync(me, "ticket.list", null, ct);
        }

        return result;
    }

    public async Task<object?> ReadAsync(ICurrentUser me, string key, bool own, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        if (await FindAsync(me, key, own, ct) is not { } t)
        {
            return null;
        }

        var by = own ? "You" : await NameAsync(me, t, ct);
        var rows = await db.Messages.AsNoTracking().Where(m => m.TicketId == t.Id).OrderBy(m => m.SentAt).ThenBy(m => m.Id).ToListAsync(ct);
        var names = await people.NamesAsync(me.UserId, [.. rows.Where(r => r.IsStaff).Select(r => r.ByUserId).Distinct()], ct);
        var messages = new List<object>();
        foreach (var m in rows)
        {
            messages.Add(new { m.IsStaff, By = m.IsStaff ? names.GetValueOrDefault(m.ByUserId) ?? "Staff" : by, m.SentAt, Text = await pii.UnprotectAsync(m.BodyEnc, Place(m), ct) });
        }

        if (!own)
        {
            await AuditReadAsync(me, "ticket.view", t.Id, ct);
        }

        return new { Key = t.RecordKey, Category = CategoryName(t.CategoryCode), t.State, Label = Label(t.State), t.CreatedAt, t.ClosedAt, MayWrite = t.State != "Closed", Messages = messages, Version = Convert.ToBase64String(t.RowVersion) };
    }

    /// <summary>Problems: not-found, choose, help-text.</summary>
    public async Task<(string? Key, string? Problem)> AddAsync(ICurrentUser me, NewTicket n, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        ArgumentNullException.ThrowIfNull(n);
        if (Categories.All(c => c.Code != n.Category))
        {
            return (null, "choose");
        }

        if (TextProblem(n.Text) is { } wrong)
        {
            return (null, wrong);
        }

        string? key = null;
        await session.RunAsync(
            async token =>
            {
                await session.JoinAsync(db, token);
                db.ChangeTracker.Clear();
                key = await keys.NextAsync("HLP", token);
                var t = new Ticket { Id = SequentialId.Create(clock.GetUtcNow()), RecordKey = key, SubjectId = me.SubjectId, UserId = me.UserId, CategoryCode = n.Category!, State = "Open", CreatedAt = Now };
                db.Tickets.Add(t);
                await MessageAsync(t, me.UserId, false, n.Text!, token);
                await db.SaveChangesAsync(token);
                await audit.WriteAsync(new AuditEvent("ticket.open", RecordType, t.Id) { ActorUserId = me.UserId, FieldGroups = nameof(DataGroup.Communication), Purpose = n.Category }, token);
            },
            ct);
        foreach (var address in await contacts.EmailsOfRoleAsync(Categories.First(c => c.Code == n.Category).Role, ct))
        {
            await emails.SendAsync(new EmailMessage(address, $"Help request {key}", $"A vendor wrote a help request ({CategoryName(n.Category!)}). Please sign in to read and answer it: {contacts.WebAddress}/help/requests/{key}\n\nVendor Management Team"), ct);
        }

        return (key, null);
    }

    /// <summary>Problems: not-found, help-text, changed-elsewhere.</summary>
    public async Task<string?> WriteAsync(ICurrentUser me, string key, TicketText b, bool own, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        ArgumentNullException.ThrowIfNull(b);
        if (await FindAsync(me, key, own, ct) is not { } seen)
        {
            return "not-found";
        }

        var hasText = !string.IsNullOrWhiteSpace(b.Text);
        if ((hasText || !b.Close) && TextProblem(b.Text) is { } wrong)
        {
            return wrong;
        }

        string? problem = null;
        await session.RunAsync(
            async token =>
            {
                await session.JoinAsync(db, token);
                db.ChangeTracker.Clear();
                var t = await db.Tickets.FromSql($"SELECT * FROM [support].[Ticket] WITH (UPDLOCK, ROWLOCK) WHERE [Id] = {seen.Id}").SingleAsync(token);
                if (t.State == "Closed" || b.Version != Convert.ToBase64String(t.RowVersion))
                {
                    problem = "changed-elsewhere";
                    return;
                }

                if (hasText)
                {
                    await MessageAsync(t, me.UserId, !own, b.Text!, token);
                }

                t.State = b.Close ? "Closed" : own ? "Open" : "Answered";
                t.ClosedAt = b.Close ? Now : null;
                db.Entry(t).Property(x => x.State).IsModified = true;
                await db.SaveChangesAsync(token);
                await audit.WriteAsync(new AuditEvent(b.Close ? "ticket.close" : "ticket.write", RecordType, t.Id) { ActorUserId = me.UserId, FieldGroups = nameof(DataGroup.Communication) }, token);
            },
            ct);
        if (problem is null && !own && await contacts.EmailOfAsync(seen.UserId, ct) is { } address)
        {
            await emails.SendAsync(new EmailMessage(address, $"Answer to your help request {key}", $"There is news about your help request. Please sign in to read it: {contacts.WebAddress}/my-help/{key}\n\nBest regards,\nVendor Management Team"), ct);
        }

        return problem;
    }

    public async Task<IReadOnlyList<StartTile>> TilesAsync(ICurrentUser me, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        if (await IsVendorAsync(me, ct))
        {
            return [new StartTile("Answered help requests", await db.Tickets.CountAsync(t => t.UserId == me.UserId && t.State == "Answered", ct), "/my-help", 60)];
        }

        var codes = await CodesAsync(me, ct);
        return codes.Count == 0 ? [] : [new StartTile("Help requests to answer", await db.Tickets.CountAsync(t => codes.Contains(t.CategoryCode) && t.State == "Open", ct), "/help/requests", 60)];
    }

    private static PiiLocation Place(TicketMessage m) => new("support.TicketMessage", "BodyEnc", m.Id, m.SubjectId, DataGroup.Communication);

    private static string CategoryName(string code) => Categories.FirstOrDefault(c => c.Code == code).Name ?? code;

    private static string Label(string state) => state switch { "Open" => "Waits for staff", "Answered" => "Answered", _ => "Closed" };

    private static string? TextProblem(string? text) => text?.Trim().Length is >= 3 and <= 4000 ? null : "help-text";

    private async Task MessageAsync(Ticket t, Guid by, bool isStaff, string text, CancellationToken ct)
    {
        var last = await db.Messages.Where(m => m.TicketId == t.Id).MaxAsync(m => (DateTime?)m.SentAt, ct);
        var now = new DateTime(Now.Ticks - (Now.Ticks % TimeSpan.TicksPerMillisecond), DateTimeKind.Utc);
        var message = new TicketMessage { Id = SequentialId.Create(clock.GetUtcNow()), TicketId = t.Id, SubjectId = t.SubjectId, ByUserId = by, IsStaff = isStaff, SentAt = last is { } l && l >= now ? l.AddMilliseconds(1) : now, BodyEnc = null! };
        message.BodyEnc = await pii.ProtectAsync(text.Trim(), Place(message), ct);
        db.Messages.Add(message);
    }

    private Task<bool> IsVendorAsync(ICurrentUser me, CancellationToken ct) => permissions.CanAsync(me.UserId, "registration.self", ct);

    private async Task<List<string>> CodesAsync(ICurrentUser me, CancellationToken ct)
    {
        var actions = await permissions.ActionsAsync(me.UserId, ct);
        return [.. Categories.Where(c => actions.Contains(c.Action)).Select(c => c.Code)];
    }

    private async Task<Ticket?> FindAsync(ICurrentUser me, string key, bool own, CancellationToken ct) =>
        await db.Tickets.AsNoTracking().SingleOrDefaultAsync(t => t.RecordKey == key, ct) is { } t && (own ? t.UserId == me.UserId : (await CodesAsync(me, ct)).Contains(t.CategoryCode)) ? t : null;

    /// <summary>Cut to what the reader may see.</summary>
    private async Task<string> NameAsync(ICurrentUser me, Ticket t, CancellationToken ct) =>
        await profiles.OfUserAsync(t.UserId, ct) is { } vendor ? (await details.LinesAsync(me.UserId, [vendor.VendorId], ct)).GetValueOrDefault(vendor.VendorId)?.Name ?? "Vendor" : "New account";

    private Task AuditReadAsync(ICurrentUser me, string action, Guid? id, CancellationToken ct) => session.RunAsync(t => audit.WriteAsync(new AuditEvent(action, RecordType, id) { ActorUserId = me.UserId, FieldGroups = nameof(DataGroup.Communication) }, t), ct);
}
