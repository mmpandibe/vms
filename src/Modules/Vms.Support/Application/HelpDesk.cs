using System.Text;
using Microsoft.Extensions.DependencyInjection;
using Vms.Contracts;
using Vms.Security.Data;
using Vms.Shared;
using Vms.Support.Domain;

namespace Vms.Support.Application;

public sealed record ReportBody(DateOnly? From, DateOnly? To);

/// <summary>Help texts with AI-09, the start page and the default reports (HLP-02).</summary>
public sealed class HelpDesk(IServiceProvider services, DbSession session, IAuditLog audit, IPermissions permissions, IAssistant assistant, IWorkCalendar calendar, TimeProvider clock)
{
    private const string AiPurpose = "AI-09";
    private const string QuestionType = "support.Question";

    private DateOnly Today => calendar.DayOf(clock.GetUtcNow().UtcDateTime);

    public async Task<object> StartAsync(ICurrentUser me, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        var tiles = new List<StartTile>();

        // One after the other, because they share database connections.
        foreach (var part in services.GetServices<IStartPart>())
        {
            tiles.AddRange(await part.TilesAsync(me, ct));
        }

        return tiles.OrderBy(t => t.Order).ThenBy(t => t.Label, StringComparer.Ordinal).Select(t => new { t.Label, t.Count, t.Path, IsAlert = t.IsAlert && t.Count > 0 });
    }

    public async Task<object> HelpAsync(ICurrentUser me, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        var vendor = await IsVendorAsync(me, ct);
        return new { Topics = HelpTopics.For(vendor).Select(t => new { t.Code, t.Title, t.Text, t.Path }), IsVendor = vendor, Categories = vendor ? Tickets.CategoryItems : [], Ai = await AnswerAsync(me, vendor, ct), AiIsOn = assistant.IsOn(AiPurpose) };
    }

    /// <summary>The person's own question and the public texts. Problems: question, sensitive-ai, already, ai-off, ai-limit.</summary>
    public async Task<string?> AskAsync(ICurrentUser me, string? question, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        var text = question?.Trim() ?? string.Empty;
        if (text.Length is < 3 or > 500)
        {
            return "question";
        }

        if (SensitiveText.Find(text).Count > 0)
        {
            return "sensitive-ai";
        }

        if (await assistant.LatestAsync(QuestionType, me.UserId, AiPurpose, ct) is { Answer.State: "Requested" })
        {
            return "already";
        }

        var topics = HelpTopics.For(await IsVendorAsync(me, ct));
        var input = new Dictionary<string, string> { ["question"] = text, ["topics"] = string.Join('\n', topics.Select(t => $"{t.Code}: {t.Title}. {t.Text}")) };
        return (await assistant.StartAsync(new AssistRequest(AiPurpose, QuestionType, me.UserId, me.SubjectId, me.UserId, input), ct)).Problem;
    }

    public async Task<string?> JudgeAsync(ICurrentUser me, bool useful, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        if (await assistant.LatestAsync(QuestionType, me.UserId, AiPurpose, ct) is not { Answer.State: "Ready" } latest)
        {
            return "not-found";
        }

        await assistant.DecideAsync(latest.Id, me.SubjectId, me.UserId, useful ? "Accepted" : "Rejected", [], ct);
        return null;
    }

    public async Task<object> ReportsAsync(ICurrentUser me, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        var actions = await permissions.ActionsAsync(me.UserId, ct);
        return new { From = Today.AddDays(-29), To = Today, Reports = services.GetServices<IReport>().Where(r => actions.Contains(r.Action)).OrderBy(r => r.Name, StringComparer.Ordinal).Select(r => new CodeItem(r.Code, r.Name)) };
    }

    /// <summary>Null: there is no such report for this person. Problem: period.</summary>
    public async Task<(string Name, ReportTable? Table, string? Problem)?> RunAsync(ICurrentUser me, string code, ReportBody b, bool file, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        ArgumentNullException.ThrowIfNull(b);
        if (services.GetServices<IReport>().FirstOrDefault(r => r.Code == code) is not { } report || !await permissions.CanAsync(me.UserId, report.Action, ct))
        {
            return null;
        }

        var to = b.To ?? Today;
        var from = b.From ?? to.AddDays(-29);
        if (from > to || to.DayNumber - from.DayNumber > 1100)
        {
            return (report.Name, null, "period");
        }

        var table = await report.RunAsync(me, from, to, ct);
        await session.RunAsync(t => audit.WriteAsync(new AuditEvent(file ? "report.export" : "report.view", "support.Report", null) { ActorUserId = me.UserId, Purpose = code }, t), ct);
        return (report.Name, table, null);
    }

    /// <summary>A cell never starts a formula in a spreadsheet.</summary>
    public static byte[] Csv(ReportTable table)
    {
        ArgumentNullException.ThrowIfNull(table);
        static string Cell(string value) => "\"" + (value.Length > 0 && "=+-@\t\r".Contains(value[0], StringComparison.Ordinal) ? "'" + value : value).Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";
        var text = new StringBuilder();
        foreach (var row in table.Rows.Prepend(table.Columns))
        {
            text.Append(string.Join(',', row.Select(Cell))).Append("\r\n");
        }

        return [.. Encoding.UTF8.GetPreamble(), .. Encoding.UTF8.GetBytes(text.ToString())];
    }

    private Task<bool> IsVendorAsync(ICurrentUser me, CancellationToken ct) => permissions.CanAsync(me.UserId, "registration.self", ct);

    private async Task<object?> AnswerAsync(ICurrentUser me, bool vendor, CancellationToken ct)
    {
        if (await assistant.LatestAsync(QuestionType, me.UserId, AiPurpose, ct) is not { } latest)
        {
            return null;
        }

        string? Of(string field) => latest.Answer.Values.FirstOrDefault(v => v.Field == field)?.Value;

        // Only a link that the help texts know is shown.
        var topic = HelpTopics.For(vendor).FirstOrDefault(t => t.Code == Of("topic"));
        return new { latest.Answer.State, Answer = Of("answer"), Topic = topic?.Title, topic?.Path };
    }
}
