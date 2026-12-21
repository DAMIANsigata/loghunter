using LogHunter.Core.Models;

namespace LogHunter.Core.Detection;

/// <summary>Evaluates ordered multi-step correlation rules (Pro).</summary>
public sealed class CorrelationEngine
{
    private sealed class CompiledStep
    {
        public required CorrelationStep Step { get; init; }
        public required EventFilter Filter { get; init; }
    }

    private sealed class CompiledCorrelation
    {
        public required CorrelationRule Rule { get; init; }
        public required List<CompiledStep> Steps { get; init; }
    }

    private readonly List<CompiledCorrelation> _rules = new();
    public int InvalidRuleCount { get; private set; }

    public CorrelationEngine(IEnumerable<CorrelationRule> rules)
    {
        foreach (var rule in rules)
        {
            if (!rule.Enabled || rule.Steps.Length < 2) continue;
            try
            {
                var steps = rule.Steps.Select(s => new CompiledStep
                {
                    Step = s,
                    Filter = EventFilter.Create(s.Channels, s.EventIds, s.MessageRegex,
                        s.PropertyIndex.HasValue ? new[] { new PropertyCondition { Index = s.PropertyIndex.Value, Regex = s.PropertyRegex } } : null,
                        null)
                }).ToList();
                _rules.Add(new CompiledCorrelation { Rule = rule, Steps = steps });
            }
            catch (Exception)
            {
                InvalidRuleCount++;
            }
        }
    }

    public int RuleCount => _rules.Count;

    public IReadOnlyList<Finding> Evaluate(IReadOnlyList<LogEvent> events, string scanId, DateTime nowUtc)
    {
        var findings = new List<Finding>();
        foreach (var compiled in _rules)
        {
            var rule = compiled.Rule;
            var window = TimeSpan.FromMinutes(Math.Max(rule.WindowMinutes, 1));

            // Group the matching events of every step by the step's group key (usually an account name).
            var perStep = new List<Dictionary<string, List<LogEvent>>>();
            foreach (var step in compiled.Steps)
            {
                var groups = new Dictionary<string, List<LogEvent>>(StringComparer.OrdinalIgnoreCase);
                foreach (var ev in events)
                {
                    if (!step.Filter.Matches(ev)) continue;
                    var key = step.Step.GroupByProperty.HasValue ? ev.Property(step.Step.GroupByProperty.Value).Trim() : "";
                    if (!groups.TryGetValue(key, out var list))
                    {
                        list = new List<LogEvent>();
                        groups[key] = list;
                    }
                    list.Add(ev);
                }
                foreach (var list in groups.Values) list.Sort((a, b) => a.TimeCreatedUtc.CompareTo(b.TimeCreatedUtc));
                perStep.Add(groups);
            }

            var keys = perStep.SelectMany(d => d.Keys).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            foreach (var key in keys)
            {
                if (key.Length == 0 && rule.Steps.Any(s => s.GroupByProperty.HasValue))
                {
                    // Steps that group by account should not match events without a value.
                    continue;
                }
                var used = TrySequence(compiled, perStep, key, window);
                if (used == null || used.Count == 0) continue;

                var ordered = used.OrderBy(e => e.TimeCreatedUtc).ToList();
                findings.Add(new Finding
                {
                    ScanId = scanId,
                    Kind = "correlation",
                    RuleId = rule.Id,
                    RuleName = rule.Name,
                    Severity = rule.Severity,
                    Category = rule.Category,
                    Title = string.IsNullOrEmpty(key) ? rule.Name : $"{rule.Name}: {key}",
                    Description = rule.Description,
                    Recommendation = rule.Recommendation,
                    Mitre = rule.Mitre,
                    FirstSeenUtc = ordered[0].TimeCreatedUtc,
                    LastSeenUtc = ordered[^1].TimeCreatedUtc,
                    EventCount = ordered.Count,
                    GroupKey = string.IsNullOrEmpty(key) ? null : key,
                    Evidence = ordered.Take(RuleEngine.MaxEvidenceEvents).Select(RuleEngine.ToEvidence).ToList(),
                    CreatedUtc = nowUtc,
                    Fingerprint = RuleEngine.Fingerprint(rule.Id, key, ordered[^1].TimeCreatedUtc)
                });
            }
        }

        findings.Sort((a, b) => b.Severity != a.Severity ? b.Severity.CompareTo(a.Severity) : a.FirstSeenUtc.CompareTo(b.FirstSeenUtc));
        return findings;
    }

    /// <summary>
    /// Tries to match all steps in order for one group key. Returns the events that participated, or null.
    /// Step 0 needs at least MinCount events within the window; every later step must occur at or after the
    /// previous step's last event and still inside the window that started with step 0.
    /// </summary>
    private static List<LogEvent>? TrySequence(CompiledCorrelation compiled, List<Dictionary<string, List<LogEvent>>> perStep, string key, TimeSpan window)
    {
        var used = new List<LogEvent>();
        DateTime? cursor = null;
        DateTime? windowStart = null;

        for (var i = 0; i < compiled.Steps.Count; i++)
        {
            var minCount = Math.Max(1, compiled.Steps[i].Step.MinCount);
            if (!perStep[i].TryGetValue(key, out var list) || list.Count == 0) return null;

            if (i == 0)
            {
                var found = false;
                for (var l = 0; l + minCount - 1 < list.Count; l++)
                {
                    var r = l + minCount - 1;
                    if (list[r].TimeCreatedUtc - list[l].TimeCreatedUtc <= window)
                    {
                        windowStart = list[l].TimeCreatedUtc;
                        cursor = list[r].TimeCreatedUtc;
                        for (var k = l; k <= r; k++) used.Add(list[k]);
                        found = true;
                        break;
                    }
                }
                if (!found) return null;
            }
            else
            {
                var limit = windowStart!.Value + window;
                var taken = 0;
                DateTime? last = null;
                foreach (var ev in list)
                {
                    if (ev.TimeCreatedUtc < cursor!.Value) continue;
                    if (ev.TimeCreatedUtc > limit) break;
                    used.Add(ev);
                    last = ev.TimeCreatedUtc;
                    taken++;
                    if (taken >= minCount) break;
                }
                if (taken < minCount) return null;
                cursor = last;
            }
        }
        return used;
    }
}
