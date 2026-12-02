using System.Globalization;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Vms.Assistant.Data;
using Vms.Assistant.Domain;
using Vms.Contracts;
using Vms.Security;
using Vms.Security.Data;
using Vms.Shared;

namespace Vms.Assistant.Application;

internal sealed class AssistantService(AssistantDbContext db, DbSession session, IPiiProtector pii, IAuditLog audit, AgentQueue queue, IEnumerable<IAgentClient> agents, ICodeLists lists, IOptions<AssistantSettings> settings, TimeProvider clock) : IAssistant
{
    private static readonly TimeSpan Keep = TimeSpan.FromDays(30);
    private static readonly TimeSpan Lost = TimeSpan.FromMinutes(10);

    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public bool IsOn(string purpose) => Agent(purpose) is not null;

    public async Task<AssistStart> StartAsync(AssistRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var purpose = Purposes.All[request.Purpose];
        if (request.Input.Keys.Except(purpose.Input).FirstOrDefault() is { } field)
        {
            throw new InvalidOperationException($"Field '{field}' is not allowed for {purpose.Code}.");
        }

        if (Agent(purpose.Code) is not { } agent)
        {
            return new AssistStart(null, "ai-off");
        }

        var day = Now.AddDays(-1);
        if (await db.Runs.CountAsync(r => r.SubjectId == request.SubjectId && r.PurposeCode == purpose.Code && r.StartedAt > day, ct) >= purpose.RunsPerDay)
        {
            return new AssistStart(null, "ai-limit");
        }

        var clean = new Dictionary<string, string>();
        var removed = new SortedDictionary<string, int>(StringComparer.Ordinal);
        foreach (var (name, value) in request.Input)
        {
            var (text, counts) = Redaction.Clean(value);
            clean[name] = text;
            foreach (var (kind, count) in counts)
            {
                removed[kind] = removed.GetValueOrDefault(kind) + count;
            }
        }

        var run = new AgentRun
        {
            Id = SequentialId.Create(clock.GetUtcNow()),
            PurposeCode = purpose.Code,
            ProviderCode = agent.ProviderCode,
            ModelVersion = agent.ModelVersion,
            PromptVersion = purpose.PromptVersion,
            RecordType = request.RecordType,
            RecordId = request.RecordId,
            SubjectId = request.SubjectId,
            FieldsSent = string.Join(",", clean.Keys),
            Removed = string.Join(",", removed.Select(r => r.Key + "=" + r.Value.ToString(CultureInfo.InvariantCulture))),
            StartedAt = Now,
            State = "Running",
        };
        var suggestion = new Suggestion { Id = SequentialId.Create(clock.GetUtcNow()), AgentRunId = run.Id, SubjectId = request.SubjectId, State = "Requested", ExpiresAt = Now + Keep };
        await session.RunAsync(
            async token =>
            {
                await session.JoinAsync(db, token);
                db.Runs.Add(run);
                db.Suggestions.Add(suggestion);
                await db.SaveChangesAsync(token);
                await audit.WriteAsync(new AuditEvent("ai.request", "assistant.AgentRun", run.Id) { ActorUserId = request.UserId, Purpose = purpose.Code }, token);
            },
            ct);
        if (!queue.TryAdd(new AgentWork(run.Id, suggestion.Id, request.SubjectId, request.UserId, purpose.Code, clean)))
        {
            await FinishAsync(run.Id, suggestion.Id, request.SubjectId, request.UserId, null, "busy", 0, null, ct);
        }

        return new AssistStart(suggestion.Id, null);
    }

    public async Task<AssistAnswer?> FindAsync(Guid id, Guid subjectId, CancellationToken ct)
    {
        var s = await (from x in db.Suggestions.AsNoTracking()
                       join r in db.Runs.AsNoTracking() on x.AgentRunId equals r.Id
                       where x.Id == id && x.SubjectId == subjectId
                       select new { x.State, x.ContentEnc, x.ExpiresAt, r.StartedAt }).SingleOrDefaultAsync(ct);
        if (s is null)
        {
            return null;
        }

        if (s.ExpiresAt <= Now && s.State == "Ready")
        {
            return new AssistAnswer("Expired", []);
        }

        // Work that was lost in a restart.
        var state = s.State == "Requested" && s.StartedAt < Now - Lost ? "Failed" : s.State;
        return new AssistAnswer(state, s.ContentEnc is null ? [] : JsonSerializer.Deserialize<List<SuggestedValue>>(await pii.UnprotectAsync(s.ContentEnc, Place(id, subjectId), ct)) ?? []);
    }

    public async Task<(Guid Id, AssistAnswer Answer)?> LatestAsync(string recordType, Guid recordId, string purpose, CancellationToken ct)
    {
        var row = await (from s in db.Suggestions.AsNoTracking()
                         join r in db.Runs.AsNoTracking() on s.AgentRunId equals r.Id
                         where r.RecordType == recordType && r.RecordId == recordId && r.PurposeCode == purpose
                         orderby r.StartedAt descending, r.Id descending
                         select new { s.Id, s.SubjectId }).FirstOrDefaultAsync(ct);
        return row is not null && await FindAsync(row.Id, row.SubjectId, ct) is { } answer ? (row.Id, answer) : null;
    }

    public async Task StopAsync(Guid id, Guid subjectId, Guid userId, CancellationToken ct)
    {
        var run = await db.Suggestions.AsNoTracking().Where(s => s.Id == id && s.SubjectId == subjectId && s.State == "Requested").Select(s => (Guid?)s.AgentRunId).SingleOrDefaultAsync(ct);
        if (run is not { } runId)
        {
            return;
        }

        await FinishAsync(runId, id, subjectId, userId, null, "stopped", 0, null, ct);
        if (queue.Running.TryGetValue(runId, out var running))
        {
            await running.CancelAsync();
        }
    }

    public Task DecideAsync(Guid id, Guid subjectId, Guid userId, string decision, IReadOnlyCollection<string> changedFields, CancellationToken ct) => session.RunAsync(
        async token =>
        {
            if (decision is not ("Accepted" or "Changed" or "Rejected"))
            {
                throw new ArgumentException("Unknown decision.", nameof(decision));
            }

            await session.JoinAsync(db, token);
            var changed = string.Join(",", changedFields.Order(StringComparer.Ordinal));
            var now = Now;
            var rows = await db.Suggestions.Where(s => s.Id == id && s.SubjectId == subjectId && s.State == "Ready")
                .ExecuteUpdateAsync(u => u.SetProperty(s => s.State, decision).SetProperty(s => s.ReviewerUserId, userId).SetProperty(s => s.DecidedAt, now).SetProperty(s => s.ChangedFields, changed), token);
            if (rows > 0)
            {
                await audit.WriteAsync(new AuditEvent("ai.decide", "assistant.Suggestion", id) { ActorUserId = userId, Purpose = decision }, token);
            }
        },
        ct);

    public Task ForgetAsync(Guid id, Guid subjectId, CancellationToken ct) =>
        db.Suggestions.Where(s => s.Id == id && s.SubjectId == subjectId).ExecuteUpdateAsync(u => u.SetProperty(s => s.ContentEnc, (EncryptedValue?)null), ct);

    /// <summary>Saves the answer, unless the person stopped it in the meantime.</summary>
    public Task FinishAsync(Guid runId, Guid suggestionId, Guid subjectId, Guid userId, IReadOnlyList<SuggestedValue>? values, string? problem, int attempts, decimal? cost, CancellationToken ct) => session.RunAsync(
        async token =>
        {
            await session.JoinAsync(db, token);
            var content = values is null ? null : await pii.ProtectAsync(JsonSerializer.Serialize(values), Place(suggestionId, subjectId), token);
            var state = values is null ? "Failed" : "Ready";
            var rows = await db.Suggestions.Where(s => s.Id == suggestionId && s.State == "Requested")
                .ExecuteUpdateAsync(u => u.SetProperty(s => s.State, state).SetProperty(s => s.ContentEnc, content), token);
            if (rows == 0)
            {
                return;
            }

            var now = Now;
            var runState = values is not null ? "Done" : problem == "stopped" ? "Stopped" : "Failed";
            await db.Runs.Where(r => r.Id == runId).ExecuteUpdateAsync(
                u => u.SetProperty(r => r.State, runState).SetProperty(r => r.EndedAt, now).SetProperty(r => r.ProblemCode, problem).SetProperty(r => r.Attempts, attempts).SetProperty(r => r.Cost, cost),
                token);
            await audit.WriteAsync(new AuditEvent(values is null ? "ai.failed" : "ai.ready", "assistant.AgentRun", runId) { ActorUserId = userId, Purpose = problem, Result = values is null ? "failed" : "ok" }, token);
        },
        ct);

    /// <summary>Removes the content after 30 days. The log of the call stays.</summary>
    public async Task<int> RemoveExpiredAsync(CancellationToken ct)
    {
        var now = Now;
        var count = await db.Suggestions.Where(s => s.ExpiresAt <= now && s.ContentEnc != null).ExecuteUpdateAsync(
            u => u.SetProperty(s => s.ContentEnc, (EncryptedValue?)null).SetProperty(s => s.State, s => s.State == "Ready" ? "Expired" : s.State), ct);
        return count;
    }

    public IAgentClient? Agent(string purpose)
    {
        if (!settings.Value.Agents.TryGetValue(purpose, out var code))
        {
            return null;
        }

        // Only the fake agent exists. A real provider also needs its recorded gate (ProviderGate).
        return agents.SingleOrDefault(a => a.ProviderCode == code && code == "fake");
    }

    public IReadOnlyList<CodeItem> List(string name) => lists.Get(name);

    private static PiiLocation Place(Guid id, Guid subject) => new("assistant.Suggestion", "ContentEnc", id, subject, DataGroup.Communication);
}
