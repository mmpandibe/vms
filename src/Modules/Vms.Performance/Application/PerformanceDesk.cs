using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Vms.Contracts;
using Vms.Performance.Data;
using Vms.Performance.Domain;
using Vms.Security;
using Vms.Security.Data;
using Vms.Shared;

namespace Vms.Performance.Application;

public sealed record ScoreSearch(string? Text, string? Service, byte? Level, Guid? Customer, int? Page);

public sealed record RatingBody(string? Process, IReadOnlyDictionary<string, int>? Ratings, string? Remark, bool Sure);

/// <summary>Kind: score or rating. Set is the confirmed rating that is contested.</summary>
public sealed record NewContest(string? Kind, string? Service, byte? Level, Guid? Customer, Guid? Set, string? Reason);

/// <summary>Jobs: the files that no longer count, when a score is contested and the BU Head agrees.</summary>
public sealed record ContestDecision(bool? Accept, string? Answer, IReadOnlyList<string>? Jobs, string? Version);

public sealed record RuleBody(int? PeriodDays, int? MinFiles, bool OwnFilesOnly, decimal? Tat, decimal? Positive, decimal? Negative, decimal? CustomerNegative, int Version);

public sealed record MeasureSearch(DateOnly? From, DateOnly? To, Guid? Unit);

/// <summary>Scores, confirmed ratings, contests and measures (KPI-01 to KPI-06).</summary>
public sealed class PerformanceDesk(PerformanceDbContext db, DbSession session, RecordKeys keys, IPiiProtector pii, IAuditLog audit, Scores scores, IRoster roster, IUnits units, IPermissions permissions, IPeople people, IVendorDetails details, IVendorProfiles profiles, IVendorSetup setup, IJobSetup customers, IJobAccess jobs, IOnboardingFacts onboarding, IFeedbackFacts feedback, IMicroParameters parameters, IAssistant assistant, IConsents consents, IContacts contacts, IEmails emails, IWorkCalendar calendar, ICodeLists lists, TimeProvider clock) : IStartPart
{
    private const string VendorType = "performance.Vendor";
    private const string ContestType = "performance.Contest";
    private const string AiPurpose = "AI-07";
    private const string Consent = "ai-work";
    private const int PageSize = 25;

    private static readonly string[] Readers = ["BuHead", "Manager", "TeamLeader", "ProjectManager"];

    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    private DateOnly Today => calendar.DayOf(Now);

    public async Task<IReadOnlyList<StartTile>> TilesAsync(ICurrentUser me, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        if (!await permissions.CanAsync(me.UserId, "performance.decide", ct))
        {
            return [];
        }

        var mine = (await roster.MembersAsync(await HeadUnitsAsync(me, ct), ct)).Select(m => (m.VendorId, m.Service)).ToHashSet();
        var open = await db.Contests.AsNoTracking().Where(c => c.State == "Open").Select(c => new { c.VendorId, c.ServiceCode }).ToListAsync(ct);
        return [new StartTile("Contested results", open.Count(c => mine.Contains((c.VendorId, c.ServiceCode))), "/performance/contests", 40)];
    }

    public async Task<object> SearchAsync(ICurrentUser me, ScoreSearch q, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        ArgumentNullException.ThrowIfNull(q);
        var mine = await UnitsAsync(me, Readers, ct);
        var members = await roster.MembersAsync(mine, ct);
        var ofUnits = (await customers.CustomerUnitsAsync(ct)).Where(c => mine is null || mine.Contains(c.UnitId)).ToList();
        var rule = q.Customer is { } customer && ofUnits.Exists(c => c.Id == customer) ? await scores.RuleAsync(customer, ct) : ScoreRuleView.Standard;
        var chosen = members.Where(m => string.IsNullOrEmpty(q.Service) || m.Service == q.Service).ToList();
        if (rule.CustomerId is { } id)
        {
            var inScope = new HashSet<(Guid, string)>();
            foreach (var service in chosen.Select(m => m.Service).Distinct().ToList())
            {
                inScope.UnionWith((await customers.ScopeAsync(id, service, ct)).Select(v => (v, service)));
            }

            chosen = [.. chosen.Where(m => inScope.Contains((m.VendorId, m.Service)))];
        }

        var lines = await scores.LinesAsync([.. chosen.Select(m => m.VendorId).Distinct()], rule, ct);
        var names = await details.LinesAsync(me.UserId, [.. chosen.Select(m => m.VendorId).Distinct()], ct);
        var text = q.Text?.Trim();
        var found = (from m in chosen
                     join l in lines on (m.VendorId, m.Service) equals (l.VendorId, l.Service)
                     let name = names.GetValueOrDefault(m.VendorId)?.Name ?? "Vendor"
                     where (q.Level is null || l.Level == q.Level) && (string.IsNullOrEmpty(text) || name.Contains(text, StringComparison.OrdinalIgnoreCase) || m.Key.Contains(text, StringComparison.OrdinalIgnoreCase))
                     orderby m.Service, l.Level, l.Total is null, l.Total descending, name
                     select new { m.Key, Name = name, Service = lists.Name("services", m.Service), l.Level, Line = View(l, rule, null) }).ToList();
        var page = Math.Max(0, q.Page ?? 0);
        await AuditReadAsync(me, "performance.list", VendorType, null, ct);
        return new
        {
            Total = found.Count,
            Pages = Math.Max(1, (found.Count + PageSize - 1) / PageSize),
            From = scores.From(rule),
            To = Today,
            Services = members.Select(m => m.Service).Distinct().Select(s => new CodeItem(s, lists.Name("services", s))).OrderBy(s => s.Name, StringComparer.Ordinal),
            Customers = ofUnits.Select(c => new { c.Id, c.Name }),
            MayMeasure = await permissions.CanAsync(me.UserId, "measures.read", ct),
            MayRule = await permissions.CanAsync(me.UserId, "performance.rules", ct),
            MayDecide = await permissions.CanAsync(me.UserId, "performance.decide", ct),
            Vendors = found.Skip(page * PageSize).Take(PageSize),
        };
    }

    public async Task<object?> ReadAsync(ICurrentUser me, string key, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        if (await MemberAsync(me, key, ct) is not { } m)
        {
            return null;
        }

        var mine = await UnitsAsync(me, Readers, ct);
        var ofUnits = (await customers.CustomerUnitsAsync(ct)).Where(c => mine is null || mine.Contains(c.UnitId)).Select(c => c.Id).ToHashSet();
        var mayRate = await permissions.CanAsync(me.UserId, "performance.rate", ct);
        var name = (await details.LinesAsync(me.UserId, [m.VendorId], ct)).GetValueOrDefault(m.VendorId)?.Name ?? "Vendor";
        var seesDates = await permissions.FieldAsync(me.UserId, "VM-019", ct) is 'F' or 'E' or 'V';
        var processes = parameters.For(m.Service);
        await AuditReadAsync(me, "performance.view", VendorType, m.ApplicationId, ct);
        return new
        {
            m.Key,
            Name = name,
            ServiceName = lists.Name("services", m.Service),
            Card = await CardAsync(me.UserId, m.VendorId, m.Service, seesDates, ofUnits, ct),
            MayRate = mayRate && processes.Count > 0,
            Processes = processes,
            Ai = mayRate && processes.Count > 0 ? await AiAsync(m, ct) : null,
        };
    }

    /// <summary>A person confirms ratings. Problems: not-found, ratings, feedback-text, sensitive.</summary>
    public async Task<string?> RateAsync(ICurrentUser me, string key, RatingBody b, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        ArgumentNullException.ThrowIfNull(b);
        if (await MemberAsync(me, key, ct) is not { } m)
        {
            return "not-found";
        }

        var ratings = b.Ratings ?? new Dictionary<string, int>();
        if (parameters.For(m.Service).FirstOrDefault(p => p.Code == b.Process) is not { } process || ratings.Count != process.Parameters.Count || process.Parameters.Any(p => !ratings.TryGetValue(p.Code, out var r) || r is < 1 or > 5))
        {
            return "ratings";
        }

        var remark = b.Remark?.Trim() ?? string.Empty;
        if (remark.Length > 2000)
        {
            return "remark-long";
        }

        if (!b.Sure && SensitiveText.Find(remark).Count > 0)
        {
            return "sensitive";
        }

        var subject = await details.SubjectAsync(m.VendorId, ct);
        var ai = await assistant.LatestAsync(VendorType, m.ApplicationId, AiPurpose, ct) is { Answer.State: "Ready" } latest ? latest : ((Guid Id, AssistAnswer Answer)?)null;
        await session.RunAsync(
            async token =>
            {
                await session.JoinAsync(db, token);
                db.ChangeTracker.Clear();
                var set = new RatingSet { Id = SequentialId.Create(clock.GetUtcNow()), VendorId = m.VendorId, SubjectId = subject, ServiceCode = m.Service, ProcessCode = process.Code, SuggestionId = ai?.Id, ConfirmedByUserId = me.UserId, ConfirmedAt = Now };
                set.RemarkEnc = remark.Length == 0 ? null : await pii.ProtectAsync(remark, Place(set), token);
                db.RatingSets.Add(set);
                db.MicroRatings.AddRange(ratings.Select(r => new MicroRating { Id = SequentialId.Create(clock.GetUtcNow()), RatingSetId = set.Id, ParameterCode = r.Key, Rating = (byte)r.Value }));
                await db.SaveChangesAsync(token);
                await audit.WriteAsync(new AuditEvent("performance.rate", VendorType, m.ApplicationId) { ActorUserId = me.UserId, FieldGroups = nameof(DataGroup.Communication), Purpose = process.Code }, token);
            },
            ct);
        if (ai is { } used)
        {
            var suggested = Ratings(used.Answer);
            var changed = ratings.Where(r => suggested.GetValueOrDefault(r.Key) != r.Value).Select(r => r.Key).ToList();
            await assistant.DecideAsync(used.Id, subject, me.UserId, changed.Count == 0 ? "Accepted" : "Changed", changed, ct);
        }

        await TellAsync(m.VendorId, "Your performance was rated", "Your ratings are available. Please sign in to read them. You can contest them there: {web}/my-performance", ct);
        return null;
    }

    /// <summary>Problems: not-found, ai-not-allowed, already, no-files, choose, ai-off, ai-limit.</summary>
    public async Task<string?> AskAiAsync(ICurrentUser me, string key, string? processCode, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        if (await MemberAsync(me, key, ct) is not { } m)
        {
            return "not-found";
        }

        if (parameters.For(m.Service).FirstOrDefault(p => p.Code == processCode) is not { } process)
        {
            return "choose";
        }

        var subject = await details.SubjectAsync(m.VendorId, ct);
        if (!await consents.HasAsync(subject, Consent, ct))
        {
            return "ai-not-allowed";
        }

        if (await assistant.LatestAsync(VendorType, m.ApplicationId, AiPurpose, ct) is { Answer.State: "Requested" })
        {
            return "already";
        }

        var lines = (await scores.LinesAsync([m.VendorId], ScoreRuleView.Standard, ct)).Where(l => l.Service == m.Service).ToList();
        if (lines.Count == 0)
        {
            return "no-files";
        }

        // Figures only. No name, no customer and no text of people is sent.
        var input = new Dictionary<string, string>
        {
            ["figures"] = string.Join('\n', lines.Select(l => string.Create(CultureInfo.InvariantCulture, $"Level {l.Level}: files={l.Files} sampled={l.Sampled} onTime={l.Tat:0.##} positive={l.Positive:0.##} negative={l.Negative:0.##} customerNegative={l.CustomerNegative:0.##}"))),
            ["parameters"] = string.Join("; ", process.Parameters.Select(p => p.Code + "=" + p.Name)),
            ["service"] = lists.Name("services", m.Service),
        };
        return (await assistant.StartAsync(new AssistRequest(AiPurpose, VendorType, m.ApplicationId, subject, me.UserId, input), ct)).Problem;
    }

    public async Task<string?> RejectAiAsync(ICurrentUser me, string key, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        if (await MemberAsync(me, key, ct) is not { } m || await assistant.LatestAsync(VendorType, m.ApplicationId, AiPurpose, ct) is not { Answer.State: "Ready" } latest)
        {
            return "not-found";
        }

        await assistant.DecideAsync(latest.Id, await details.SubjectAsync(m.VendorId, ct), me.UserId, "Rejected", [], ct);
        return null;
    }

    public async Task<object> MineAsync(ICurrentUser me, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        var result = new List<object>();
        if (await profiles.OfUserAsync(me.UserId, ct) is { } vendor)
        {
            foreach (var m in (await roster.MembersAsync(null, ct)).Where(m => m.VendorId == vendor.VendorId).OrderBy(m => m.Service, StringComparer.Ordinal))
            {
                result.Add(new { m.Service, ServiceName = lists.Name("services", m.Service), Card = await CardAsync(me.UserId, m.VendorId, m.Service, true, null, ct) });
            }
        }

        return result;
    }

    /// <summary>Problems: not-found, reason, sensitive-none, contest-open.</summary>
    public async Task<string?> ContestAsync(ICurrentUser me, NewContest n, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        ArgumentNullException.ThrowIfNull(n);
        if (await profiles.OfUserAsync(me.UserId, ct) is not { } vendor || (await roster.MembersAsync(null, ct)).FirstOrDefault(m => m.VendorId == vendor.VendorId && m.Service == n.Service) is not { } member)
        {
            return "not-found";
        }

        var reason = n.Reason?.Trim() ?? string.Empty;
        if (reason.Length is < 3 or > 1000)
        {
            return "reason";
        }

        var contest = new Contest { Id = SequentialId.Create(clock.GetUtcNow()), RecordKey = string.Empty, VendorId = vendor.VendorId, SubjectId = vendor.SubjectId, ServiceCode = member.Service, KindCode = n.Kind ?? string.Empty, ComplexityLevel = 0, State = "Open", CreatedAt = Now, ReasonEnc = null! };
        VendorScore? copy = null;
        if (n.Kind == "score")
        {
            var rule = ScoreRuleView.Standard;
            if (n.Customer is { } customer)
            {
                rule = await scores.RuleAsync(customer, ct);
                if (rule.CustomerId is null || !(await customers.ScopeAsync(customer, member.Service, ct)).Contains(vendor.VendorId))
                {
                    return "not-found";
                }
            }

            if ((await scores.LinesAsync([vendor.VendorId], rule, ct)).FirstOrDefault(l => l.Service == member.Service && l.Level == n.Level) is not { } line)
            {
                return "not-found";
            }

            copy = new VendorScore
            {
                Id = SequentialId.Create(clock.GetUtcNow()),
                VendorId = vendor.VendorId,
                SubjectId = vendor.SubjectId,
                ServiceCode = member.Service,
                ComplexityLevel = line.Level,
                PeriodFrom = scores.From(rule),
                PeriodTo = Today,
                Files = line.Files,
                FilesSampled = line.Sampled,
                AvailabilityPct = await AvailabilityAsync(vendor.VendorId, ct),
                TatPct = line.Tat,
                PositivePct = line.Positive,
                NegativePct = line.Negative,
                CustomerNegativePct = line.CustomerNegative,
                TotalScore = line.Total,
                ScoreRuleId = rule.Id,
                CalculatedAt = Now,
            };
            contest.VendorScoreId = copy.Id;
            contest.ComplexityLevel = line.Level;
            contest.CustomerId = rule.CustomerId;
        }
        else if (n.Kind == "rating" && n.Set is { } set && await db.RatingSets.AsNoTracking().AnyAsync(s => s.Id == set && s.VendorId == vendor.VendorId && s.ServiceCode == member.Service && s.RemovedAt == null, ct))
        {
            contest.RatingSetId = set;
        }
        else
        {
            return "not-found";
        }

        var ok = await session.TryUniqueAsync(
            db,
            async token =>
            {
                contest.RecordKey = await keys.NextAsync("CON", token);
                contest.ReasonEnc = await pii.ProtectAsync(reason, ReasonPlace(contest), token);
                if (copy is not null)
                {
                    db.VendorScores.Add(copy);
                }

                db.Contests.Add(contest);
                await db.SaveChangesAsync(token);
                await audit.WriteAsync(new AuditEvent("performance.contest", ContestType, contest.Id) { ActorUserId = me.UserId, FieldGroups = nameof(DataGroup.Communication), Purpose = contest.KindCode }, token);
            },
            ct);
        if (!ok)
        {
            return "contest-open";
        }

        foreach (var to in await units.EmailsAsync(member.UnitId, "BuHead", ct))
        {
            await emails.SendAsync(new EmailMessage(to, "A vendor contests a performance result", $"A vendor contests a result ({contest.RecordKey}). Please sign in and decide: {contacts.WebAddress}/performance/contests/{contest.RecordKey}\n\nVendor Management Team"), ct);
        }

        return null;
    }

    public async Task<object> ContestsAsync(ICurrentUser me, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        var members = await roster.MembersAsync(await HeadUnitsAsync(me, ct), ct);
        var mine = members.Select(m => (m.VendorId, m.Service)).ToHashSet();
        var rows = (await db.Contests.AsNoTracking().OrderBy(c => c.State != "Open").ThenByDescending(c => c.CreatedAt).ThenByDescending(c => c.RecordKey).ToListAsync(ct)).Where(c => mine.Contains((c.VendorId, c.ServiceCode))).Take(200).ToList();
        var names = await details.LinesAsync(me.UserId, [.. rows.Select(r => r.VendorId).Distinct()], ct);
        await AuditReadAsync(me, "performance.contests", ContestType, null, ct);
        return rows.Select(c => new { Key = c.RecordKey, Vendor = names.GetValueOrDefault(c.VendorId)?.Name ?? "Vendor", Service = lists.Name("services", c.ServiceCode), Kind = c.KindCode, Level = c.KindCode == "score" ? c.ComplexityLevel : (byte?)null, c.State, c.CreatedAt });
    }

    public async Task<object?> ReadContestAsync(ICurrentUser me, string key, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        if (await HeadContestAsync(me, key, ct) is not { } c)
        {
            return null;
        }

        var name = (await details.LinesAsync(me.UserId, [c.VendorId], ct)).GetValueOrDefault(c.VendorId)?.Name ?? "Vendor";
        var copy = c.VendorScoreId is { } s ? await db.VendorScores.AsNoTracking().SingleAsync(x => x.Id == s, ct) : null;
        object? files = null;
        if (c is { State: "Open", KindCode: "score" })
        {
            var rule = await RuleOfAsync(c, ct);
            var counted = (await scores.FilesAsync([c.VendorId], rule, ct)).Where(f => f.Service == c.ServiceCode && f.Level == c.ComplexityLevel).ToList();
            var seen = await jobs.OfAsync(me.UserId, [.. counted.Select(f => f.JobId)], ct);
            files = counted.Where(f => seen.ContainsKey(f.JobId)).OrderBy(f => seen[f.JobId].Key, StringComparer.Ordinal).Select(f => new { seen[f.JobId].Key, seen[f.JobId].Article, f.IsLate, Types = f.Types.Select(t => lists.Name("feedbackTypes", t)) });
        }

        var set = c.RatingSetId is { } r ? await db.RatingSets.AsNoTracking().SingleAsync(x => x.Id == r, ct) : null;
        await AuditReadAsync(me, "performance.contest-view", ContestType, c.Id, ct);
        return new
        {
            Key = c.RecordKey,
            Vendor = name,
            Service = lists.Name("services", c.ServiceCode),
            Kind = c.KindCode,
            c.State,
            c.CreatedAt,
            c.DecidedAt,
            Reason = await pii.UnprotectAsync(c.ReasonEnc, ReasonPlace(c), ct),
            Answer = c.AnswerEnc is { } a ? await pii.UnprotectAsync(a, AnswerPlace(c), ct) : null,
            Score = copy is null ? null : new { copy.ComplexityLevel, copy.PeriodFrom, copy.PeriodTo, copy.Files, copy.FilesSampled, copy.TatPct, copy.PositivePct, copy.NegativePct, copy.CustomerNegativePct, copy.TotalScore },
            Rating = set is null ? null : await SetAsync(me.UserId, set, ct),
            IsOwnRating = set?.ConfirmedByUserId == me.UserId,
            Files = files,
            Version = Convert.ToBase64String(c.RowVersion),
        };
    }

    /// <summary>Problems: not-found, choose, reason, contest-files, changed-elsewhere.</summary>
    public async Task<string?> DecideAsync(ICurrentUser me, string key, ContestDecision d, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        ArgumentNullException.ThrowIfNull(d);
        if (await HeadContestAsync(me, key, ct) is not { } seen)
        {
            return "not-found";
        }

        if (d.Accept is not { } accept)
        {
            return "choose";
        }

        var answer = d.Answer?.Trim() ?? string.Empty;
        if (answer.Length is < 3 or > 1000)
        {
            return "reason";
        }

        var leftOut = new List<Guid>();
        if (accept && seen.KindCode == "score")
        {
            var counted = (await scores.FilesAsync([seen.VendorId], await RuleOfAsync(seen, ct), ct)).Where(f => f.Service == seen.ServiceCode && f.Level == seen.ComplexityLevel).Select(f => f.JobId).ToList();
            var known = (await jobs.OfAsync(me.UserId, counted, ct)).Values.ToDictionary(j => j.Key, j => j.JobId);
            var wanted = (d.Jobs ?? []).Distinct().ToList();
            if (wanted.Count == 0 || wanted.Exists(w => !known.ContainsKey(w)))
            {
                return "contest-files";
            }

            leftOut = [.. wanted.Select(w => known[w])];
        }

        string? problem = null;
        await session.RunAsync(
            async token =>
            {
                await session.JoinAsync(db, token);
                db.ChangeTracker.Clear();
                var c = await db.Contests.FromSql($"SELECT * FROM [performance].[Contest] WITH (UPDLOCK, ROWLOCK) WHERE [Id] = {seen.Id}").SingleAsync(token);
                if (c.State != "Open" || d.Version != Convert.ToBase64String(c.RowVersion))
                {
                    problem = "changed-elsewhere";
                    return;
                }

                c.State = accept ? "Accepted" : "Kept";
                c.DecidedAt = Now;
                c.DecidedByUserId = me.UserId;
                c.AnswerEnc = await pii.ProtectAsync(answer, AnswerPlace(c), token);
                var already = await db.LeftOut.Where(x => x.VendorId == c.VendorId && leftOut.Contains(x.JobId)).Select(x => x.JobId).ToListAsync(token);
                db.LeftOut.AddRange(leftOut.Except(already).Select(j => new LeftOutFile { Id = SequentialId.Create(clock.GetUtcNow()), JobId = j, VendorId = c.VendorId, ContestId = c.Id, ByUserId = me.UserId, LeftOutAt = Now }));
                if (accept && c.RatingSetId is { } set)
                {
                    var row = await db.RatingSets.SingleAsync(s => s.Id == set, token);
                    row.RemovedAt ??= Now;
                    row.RemovedByUserId ??= me.UserId;
                }

                await db.SaveChangesAsync(token);
                await audit.WriteAsync(new AuditEvent("performance.decide", ContestType, c.Id) { ActorUserId = me.UserId, FieldGroups = nameof(DataGroup.Communication), Purpose = c.State }, token);
            },
            ct);
        if (problem is null)
        {
            await TellAsync(seen.VendorId, "Your objection was decided", $"The objection {seen.RecordKey} was decided. Please sign in to read the answer: {{web}}/my-performance", ct);
        }

        return problem;
    }

    public async Task<object> RulesAsync(ICurrentUser me, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        var mine = await HeadUnitsAsync(me, ct);
        var result = new List<object>();
        foreach (var c in (await customers.CustomerUnitsAsync(ct)).Where(c => mine.Contains(c.UnitId)))
        {
            var r = await scores.RuleAsync(c.Id, ct);
            result.Add(new { c.Id, c.Name, IsOwn = r.CustomerId is not null, r.Version, r.PeriodDays, r.MinFiles, r.OwnFilesOnly, r.Tat, r.Positive, r.Negative, r.CustomerNegative });
        }

        return result;
    }

    /// <summary>A new version of the rule. Problems: not-found, rule-values, changed-elsewhere.</summary>
    public async Task<string?> SetRuleAsync(ICurrentUser me, Guid customer, RuleBody b, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        ArgumentNullException.ThrowIfNull(b);
        var mine = await HeadUnitsAsync(me, ct);
        if (!(await customers.CustomerUnitsAsync(ct)).Any(c => c.Id == customer && mine.Contains(c.UnitId)))
        {
            return "not-found";
        }

        static bool IsWeight(decimal? w) => w is >= 0 and <= 2 && decimal.Round(w.Value, 2) == w;
        if (b.PeriodDays is not (>= 30 and <= 365) || b.MinFiles is not (>= 1 and <= 1000) || !IsWeight(b.Tat) || !IsWeight(b.Positive) || !IsWeight(b.Negative) || !IsWeight(b.CustomerNegative))
        {
            return "rule-values";
        }

        if ((await scores.RuleAsync(customer, ct)).Version != b.Version)
        {
            return "changed-elsewhere";
        }

        var ok = await session.TryUniqueAsync(
            db,
            async token =>
            {
                var rule = new ScoreRule { Id = SequentialId.Create(clock.GetUtcNow()), CustomerId = customer, VersionNo = b.Version + 1, PeriodDays = b.PeriodDays.Value, MinFiles = b.MinFiles.Value, OwnFilesOnly = b.OwnFilesOnly, WeightTat = b.Tat!.Value, WeightPositive = b.Positive!.Value, WeightNegative = b.Negative!.Value, WeightCustomerNegative = b.CustomerNegative!.Value, EffectiveFrom = Now, ByUserId = me.UserId };
                db.ScoreRules.Add(rule);
                await db.SaveChangesAsync(token);
                await audit.WriteAsync(new AuditEvent("performance.rule", "performance.ScoreRule", rule.Id) { ActorUserId = me.UserId }, token);
            },
            ct);
        return ok ? null : "changed-elsewhere";
    }

    /// <summary>Average days per stage (KPI-04). What was finished in the period counts.</summary>
    public async Task<object?> MeasuresAsync(ICurrentUser me, MeasureSearch q, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(me);
        ArgumentNullException.ThrowIfNull(q);
        var to = q.To ?? Today;
        var from = q.From ?? to.AddDays(-89);
        if (from > to || to.DayNumber - from.DayNumber > 1100)
        {
            return null;
        }

        var roles = await permissions.RolesAsync(me.UserId, ct);
        var all = await units.ListAsync(ct);
        var mine = roles.Contains("CEO") || roles.Contains("HrTeam") ? null : await UnitsAsync(me, ["BuHead", "Manager"], ct);
        var allowed = all.Where(u => mine is null || mine.Contains(u.Id)).ToList();
        bool Seen(Guid? unit) => q.Unit is { } wanted ? unit == wanted && allowed.Exists(u => u.Id == wanted) : mine is null || (unit is { } u && mine.Contains(u));
        bool In(DateTime at) => calendar.DayOf(at) is var day && day >= from && day <= to;
        var (first, last) = (calendar.EndOf(from.AddDays(-1)), calendar.EndOf(to));
        var steps = (await onboarding.StepsAsync(first, last, ct)).Where(s => Seen(s.UnitId) && In(s.To)).ToList();
        var loops = await feedback.ClosedAsync(first, last, ct);
        var headers = await jobs.AllAsync([.. loops.Select(l => l.JobId)], ct);
        var closed = loops.Where(l => headers.TryGetValue(l.JobId, out var j) && Seen(j.UnitId) && In(l.ClosedAt)).Select(l => (l.ClosedAt - l.OpenedAt).TotalDays).ToList();
        object Row(string code, string name, string who, List<double> days) => new { Code = code, Name = name, Who = who, Items = days.Count, AverageDays = days.Count == 0 ? (double?)null : Math.Round(days.Average(), 1) };
        List<double> Of(string measure) => [.. steps.Where(s => s.Measure == measure).Select(s => (s.To - s.From).TotalDays)];
        return new
        {
            From = from,
            To = to,
            Units = allowed,
            Rows = new[]
            {
                Row("screening", "Screening vendor applications", "HR Team", Of("screening")),
                Row("assessing", "Assessing vendors", "BU Head", Of("assessing")),
                Row("tests", "Assessing the test files", "BU Head", Of("tests")),
                Row("contracts", "Closing vendor contracts", "HR Team", Of("contracts")),
                Row("feedback", "Closing the feedback loop", "Project Manager", closed),
                Row("onboarding", "Total onboarding time", "All departments", Of("onboarding")),
            },
        };
    }

    private static PiiLocation Place(RatingSet s) => new("performance.RatingSet", "RemarkEnc", s.Id, s.SubjectId, DataGroup.Communication);

    private static PiiLocation ReasonPlace(Contest c) => new("performance.Contest", "ReasonEnc", c.Id, c.SubjectId, DataGroup.Communication);

    private static PiiLocation AnswerPlace(Contest c) => new("performance.Contest", "AnswerEnc", c.Id, c.SubjectId, DataGroup.Communication);

    private static Dictionary<string, int> Ratings(AssistAnswer answer) =>
        (answer.Values.FirstOrDefault(v => v.Field == "ratings")?.Value ?? string.Empty).Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).Select(p => p.Split('=')).Where(p => p.Length == 2 && p[1].Trim() is "1" or "2" or "3" or "4" or "5")
            .GroupBy(p => p[0].Trim()).ToDictionary(g => g.Key, g => g.First()[1].Trim()[0] - '0');

    private static object View(ScoreLine l, ScoreRuleView r, string? customer) => new { Customer = customer, r.CustomerId, l.Level, l.Files, l.Sampled, l.SampledPct, l.Tat, l.Positive, l.Negative, l.CustomerNegative, l.Total, l.Raw, r.MinFiles, r.PeriodDays, r.OwnFilesOnly, Weights = new { r.Tat, r.Positive, r.Negative, r.CustomerNegative } };

    /// <summary>All of a vendor in a service. Visible: the customers whose rules the reader may see, or null for all.</summary>
    private async Task<object> CardAsync(Guid reader, Guid vendor, string service, bool availability, HashSet<Guid>? visible, CancellationToken ct)
    {
        var lines = (await scores.LinesAsync([vendor], ScoreRuleView.Standard, ct)).Where(l => l.Service == service).Select(l => View(l, ScoreRuleView.Standard, null)).ToList();
        var names = (await customers.CustomerUnitsAsync(ct)).ToDictionary(c => c.Id, c => c.Name);
        foreach (var rule in (await scores.RulesAsync(ct)).Where(r => visible is null || visible.Contains(r.CustomerId!.Value)))
        {
            if ((await customers.ScopeAsync(rule.CustomerId!.Value, service, ct)).Contains(vendor))
            {
                lines.AddRange((await scores.LinesAsync([vendor], rule, ct)).Where(l => l.Service == service).Select(l => View(l, rule, names.GetValueOrDefault(rule.CustomerId!.Value))));
            }
        }

        var sets = (await db.RatingSets.AsNoTracking().Where(s => s.VendorId == vendor && s.ServiceCode == service && s.RemovedAt == null).OrderByDescending(s => s.ConfirmedAt).ThenByDescending(s => s.Id).ToListAsync(ct)).DistinctBy(s => s.ProcessCode).ToList();
        var ratings = new List<object>();
        foreach (var set in sets)
        {
            ratings.Add(await SetAsync(reader, set, ct));
        }

        var contests = new List<object>();
        foreach (var c in await db.Contests.AsNoTracking().Where(c => c.VendorId == vendor && c.ServiceCode == service).OrderByDescending(c => c.CreatedAt).ThenByDescending(c => c.RecordKey).Take(50).ToListAsync(ct))
        {
            contests.Add(new { Key = c.RecordKey, Kind = c.KindCode, Level = c.ComplexityLevel, c.CustomerId, Set = c.RatingSetId, c.State, c.CreatedAt, Reason = await pii.UnprotectAsync(c.ReasonEnc, ReasonPlace(c), ct), Answer = c.AnswerEnc is { } a ? await pii.UnprotectAsync(a, AnswerPlace(c), ct) : null });
        }

        return new { Availability = availability ? await AvailabilityAsync(vendor, ct) : (decimal?)null, Lines = lines, Ratings = ratings, Contests = contests };
    }

    private async Task<object> SetAsync(Guid reader, RatingSet set, CancellationToken ct)
    {
        var rows = await db.MicroRatings.AsNoTracking().Where(r => r.RatingSetId == set.Id).ToListAsync(ct);
        var process = parameters.For(set.ServiceCode).FirstOrDefault(p => p.Code == set.ProcessCode);
        var names = process?.Parameters.ToDictionary(p => p.Code, p => p.Name) ?? [];
        var by = (await people.NamesAsync(reader, [set.ConfirmedByUserId], ct)).GetValueOrDefault(set.ConfirmedByUserId);
        return new { set.Id, Process = process?.Name ?? set.ProcessCode, set.ConfirmedAt, By = by ?? "Staff", Remark = set.RemarkEnc is { } r ? await pii.UnprotectAsync(r, Place(set), ct) : null, Items = rows.OrderBy(x => x.ParameterCode, StringComparer.Ordinal).Select(x => new { Name = names.GetValueOrDefault(x.ParameterCode, x.ParameterCode), x.Rating }) };
    }

    private async Task<object?> AiAsync(RosterMember m, CancellationToken ct)
    {
        if (!assistant.IsOn(AiPurpose))
        {
            return null;
        }

        var latest = await assistant.LatestAsync(VendorType, m.ApplicationId, AiPurpose, ct);
        return new { latest?.Answer.State, Summary = latest?.Answer.Values.FirstOrDefault(v => v.Field == "summary")?.Value, Ratings = latest is { } l ? Ratings(l.Answer) : [] };
    }

    /// <summary>Days available in the last 365 days, in percent (KPI-01).</summary>
    private async Task<decimal> AvailabilityAsync(Guid vendor, CancellationToken ct)
    {
        var from = Today.AddDays(-364);
        var away = (await setup.AbsencesAsync([vendor], from, Today, ct)).SelectMany(a => Enumerable.Range(Math.Max(a.From.DayNumber, from.DayNumber), Math.Max(0, Math.Min(a.To.DayNumber, Today.DayNumber) - Math.Max(a.From.DayNumber, from.DayNumber) + 1))).Distinct().Count();
        return Math.Round((365 - away) * 100m / 365, 1);
    }

    private async Task<ScoreRuleView> RuleOfAsync(Contest c, CancellationToken ct) => c.CustomerId is { } customer ? await scores.RuleAsync(customer, ct) : ScoreRuleView.Standard;

    /// <summary>Null means all units.</summary>
    private async Task<IReadOnlyCollection<Guid>?> UnitsAsync(ICurrentUser me, IReadOnlyCollection<string> readers, CancellationToken ct)
    {
        var roles = await permissions.RolesAsync(me.UserId, ct);
        if (roles.Contains("CEO"))
        {
            return null;
        }

        var result = new HashSet<Guid>();
        foreach (var role in readers.Where(roles.Contains))
        {
            result.UnionWith(await units.OfAsync(me.UserId, role, ct));
        }

        return result;
    }

    private Task<IReadOnlyCollection<Guid>> HeadUnitsAsync(ICurrentUser me, CancellationToken ct) => units.OfAsync(me.UserId, "BuHead", ct);

    private async Task<RosterMember?> MemberAsync(ICurrentUser me, string key, CancellationToken ct) =>
        (await roster.MembersAsync(await UnitsAsync(me, Readers, ct), ct)).FirstOrDefault(m => m.Key == key);

    private async Task<Contest?> HeadContestAsync(ICurrentUser me, string key, CancellationToken ct) =>
        await db.Contests.AsNoTracking().SingleOrDefaultAsync(c => c.RecordKey == key, ct) is { } c && (await roster.MembersAsync(await HeadUnitsAsync(me, ct), ct)).Any(m => m.VendorId == c.VendorId && m.Service == c.ServiceCode) ? c : null;

    private Task AuditReadAsync(ICurrentUser me, string action, string type, Guid? id, CancellationToken ct) => session.RunAsync(t => audit.WriteAsync(new AuditEvent(action, type, id) { ActorUserId = me.UserId, FieldGroups = nameof(DataGroup.Communication) }, t), ct);

    private async Task TellAsync(Guid vendor, string subject, string text, CancellationToken ct)
    {
        if (await details.ContactAsync(vendor, ct) is { } to && await contacts.EmailOfAsync(to.UserId, ct) is { } email)
        {
            await emails.SendAsync(new EmailMessage(email, subject, $"Dear {to.Name},\n\n{text.Replace("{web}", contacts.WebAddress, StringComparison.Ordinal)}\n\nBest regards,\nVendor Management Team"), ct);
        }
    }
}
