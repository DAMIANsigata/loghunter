using System.Security.Cryptography;
using System.Text;
using LogHunter.Core.Models;

namespace LogHunter.Core.Detection;

/// <summary>Evaluates single-event and threshold rules against a set of events.</summary>
public sealed class RuleEngine
{
    public const int MaxFindingsPerRule = 200;
    public const int MaxPerEventFindings = 50;
    public const int MaxEvidenceEvents = 10;
    private const string NotFound = "(not present in event)";

    private sealed class CompiledRule
    {
        public required Rule Rule { get; init; }
        public required EventFilter Filter { get; init; }
    }

    private readonly List<CompiledRule> _rules = new();
    public int InvalidRuleCount { get; private set; }

    public RuleEngine(IEnumerable<Rule> rules)
    {
        foreach (var rule in rules)
        {
            if (!rule.Enabled) continue;
            try
            {
                var filter = EventFilter.Create(rule.Channels, rule.EventIds, rule.MessageRegex, rule.PropertyConditions, rule.Predicates);
                _rules.Add(new CompiledRule { Rule = rule, Filter = filter });
            }
            catch (Exception)
            {
                InvalidRuleCount++;
            }
        }
    }

    public int RuleCount(bool includePro) => _rules.Count(r => includePro || !r.Rule.IsPro);

    public IReadOnlyList<Finding> Evaluate(IReadOnlyList<LogEvent> events, bool includePro, string scanId, DateTime nowUtc)
    {
        var findings = new List<Finding>();
        foreach (var compiled in _rules)
        {
            var rule = compiled.Rule;
            if (rule.IsPro && !includePro) continue;

            var matched = new List<LogEvent>();
            foreach (var ev in events)
            {
                if (compiled.Filter.Matches(ev)) matched.Add(ev);
            }
            if (matched.Count == 0) continue;
            matched.Sort((a, b) => a.TimeCreatedUtc.CompareTo(b.TimeCreatedUtc));

            var agg = rule.Aggregation;
            if (agg == null)
            {
                if (matched.Count <= MaxPerEventFindings)
                {
                    foreach (var ev in matched)
                    {
                        findings.Add(CreateFinding(rule, scanId, nowUtc, new[] { ev }, GroupValue(rule, ev, out _), null));
                    }
                }
                else
                {
                    findings.Add(CreateFinding(rule, scanId, nowUtc, matched, null, matched.Count));
                }
                continue;
            }

            // Group matching events by the configured property (or one group when no property is set).
            var groups = new Dictionary<string, List<LogEvent>>(StringComparer.OrdinalIgnoreCase);
            foreach (var ev in matched)
            {
                var key = GroupValue(rule, ev, out _);
                if (!groups.TryGetValue(key, out var list))
                {
                    list = new List<LogEvent>();
                    groups[key] = list;
                }
                list.Add(ev);
            }

            var emitted = 0;
            foreach (var pair in groups.OrderByDescending(g => g.Value.Count))
            {
                if (emitted >= MaxFindingsPerRule) break;
                var groupEvents = pair.Value;
                var label = pair.Key.Length == 0 ? null : pair.Key;

                if (agg.Threshold <= 1)
                {
                    findings.Add(CreateFinding(rule, scanId, nowUtc, groupEvents, label, null));
                    emitted++;
                    continue;
                }

                var window = FindDensestWindow(groupEvents, TimeSpan.FromMinutes(Math.Max(agg.WindowMinutes, 1)), agg.Threshold);
                if (window == null) continue;
                findings.Add(CreateFinding(rule, scanId, nowUtc, window, label, window.Count));
                emitted++;
            }
        }

        findings.Sort((a, b) => b.Severity != a.Severity ? b.Severity.CompareTo(a.Severity) : a.FirstSeenUtc.CompareTo(b.FirstSeenUtc));
        return findings;
    }

    private static string GroupValue(Rule rule, LogEvent ev, out bool hasGroup)
    {
        var index = rule.Aggregation?.GroupByProperty;
        if (index == null)
        {
            hasGroup = false;
            return "";
        }
        var v = ev.Property(index.Value).Trim();
        hasGroup = v.Length > 0;
        return hasGroup ? v : NotFound;
    }

    /// <summary>Finds the largest cluster of events inside the time window (two-pointer sliding window).</summary>
    private static List<LogEvent>? FindDensestWindow(List<LogEvent> sorted, TimeSpan window, int threshold)
    {
        if (sorted.Count < threshold) return null;
        var bestStart = -1;
        var bestCount = 0;
        var left = 0;
        for (var right = 0; right < sorted.Count; right++)
        {
            while (sorted[right].TimeCreatedUtc - sorted[left].TimeCreatedUtc > window) left++;
            var count = right - left + 1;
            if (count > bestCount)
            {
                bestCount = count;
                bestStart = left;
            }
        }
        if (bestCount < threshold || bestStart < 0) return null;
        return sorted.GetRange(bestStart, bestCount);
    }

    internal static Finding CreateFinding(Rule rule, string scanId, DateTime nowUtc, IReadOnlyList<LogEvent> events, string? groupKey, int? explicitCount)
    {
        var ordered = events.OrderBy(e => e.TimeCreatedUtc).ToList();
        var title = rule.Name;
        if (!string.IsNullOrWhiteSpace(rule.TitleTemplate))
        {
            title = rule.TitleTemplate!
                .Replace("{group}", string.IsNullOrWhiteSpace(groupKey) ? "matching events" : groupKey)
                .Replace("{count}", ordered.Count.ToString());
        }

        var evidence = ordered.Take(MaxEvidenceEvents).Select(ToEvidence).ToList();
        var finding = new Finding
        {
            ScanId = scanId,
            Kind = "rule",
            RuleId = rule.Id,
            RuleName = rule.Name,
            Severity = rule.Severity,
            Category = rule.Category,
            Title = title,
            Description = rule.Description,
            Recommendation = rule.Recommendation,
            Mitre = rule.Mitre,
            FirstSeenUtc = ordered[0].TimeCreatedUtc,
            LastSeenUtc = ordered[^1].TimeCreatedUtc,
            EventCount = explicitCount ?? ordered.Count,
            GroupKey = groupKey,
            Evidence = evidence,
            CreatedUtc = nowUtc,
            Fingerprint = Fingerprint(rule.Id, groupKey, ordered[^1].TimeCreatedUtc)
        };
        return finding;
    }

    internal static EvidenceEvent ToEvidence(LogEvent ev) => new()
    {
        Channel = ev.Channel,
        RecordId = ev.RecordId,
        EventId = ev.EventId,
        TimeUtc = ev.TimeCreatedUtc,
        Snippet = Truncate(ev.Message, 320)
    };

    internal static string Truncate(string text, int max)
    {
        if (string.IsNullOrEmpty(text)) return "";
        var oneLine = text.Replace("\r", " ").Replace("\n", " ").Trim();
        return oneLine.Length <= max ? oneLine : oneLine[..(max - 1)] + "…";
    }

    /// <summary>Stable fingerprint used to avoid storing duplicates across monitoring cycles.</summary>
    internal static string Fingerprint(string ruleId, string? groupKey, DateTime lastSeenUtc)
    {
        var bucket = new DateTime(lastSeenUtc.Year, lastSeenUtc.Month, lastSeenUtc.Day, lastSeenUtc.Hour, 0, 0, DateTimeKind.Utc);
        var raw = $"{ruleId}|{groupKey ?? ""}|{bucket:yyyyMMddHH}";
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(raw))).ToLowerInvariant();
    }
}
