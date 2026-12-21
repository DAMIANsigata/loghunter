using LogHunter.Core.Data;
using LogHunter.Core.Detection;
using LogHunter.Core.Events;
using LogHunter.Core.Models;

namespace LogHunter.Core.Scanning;

public sealed class MonitoringTickResult
{
    public DateTime StartedUtc { get; set; }
    public DateTime CompletedUtc { get; set; }
    public int EventsRead { get; set; }
    public int EventsStored { get; set; }
    public List<Finding> NewFindings { get; set; } = new();
    public List<string> Warnings { get; set; } = new();
}

/// <summary>
/// One monitoring cycle: reads events that arrived since the last cycle, stores them,
/// evaluates rules (and correlation when Pro is active) and persists findings that are new.
/// </summary>
public sealed class MonitoringService
{
    private readonly Database _db;
    private readonly EventLogService _events;
    private readonly RuleCatalog _catalog;
    private readonly CustomRuleStore _customRules;
    private readonly SemaphoreSlim _gate = new(1, 1);

    public MonitoringService(Database db, EventLogService events, RuleCatalog catalog, CustomRuleStore customRules)
    {
        _db = db;
        _events = events;
        _catalog = catalog;
        _customRules = customRules;
    }

    public async Task<MonitoringTickResult> RunOnceAsync(string[] channels, bool includePro, CancellationToken ct = default)
    {
        await _gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            var result = new MonitoringTickResult { StartedUtc = DateTime.UtcNow };
            var now = DateTime.UtcNow;
            var state = _db.GetMonitoringState();
            var fresh = new List<LogEvent>();

            foreach (var channel in channels)
            {
                ct.ThrowIfCancellationRequested();
                state.TryGetValue(channel, out var prev);
                var from = prev.LastTimeUtc == default ? now.AddMinutes(-5) : prev.LastTimeUtc.AddSeconds(-30);
                try
                {
                    var read = await Task.Run(() => _events.ReadEvents(channel, from, now, 2000, ct), ct).ConfigureAwait(false);
                    result.EventsRead += read.Count;
                    var newOnes = prev.LastRecordId > 0
                        ? read.Where(e => e.RecordId > prev.LastRecordId).ToList()
                        : read.Where(e => e.TimeCreatedUtc >= now.AddMinutes(-5)).ToList();
                    if (newOnes.Count == 0) continue;
                    fresh.AddRange(newOnes);
                    if (newOnes.Count > 0)
                    {
                        _db.SetMonitoringState(channel, newOnes.Max(e => e.RecordId), newOnes.Max(e => e.TimeCreatedUtc));
                    }
                }
                catch (EventLogAccessException ex)
                {
                    result.Warnings.Add(ex.Message);
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    result.Warnings.Add($"{channel}: {ex.Message}");
                }
            }

            if (fresh.Count == 0)
            {
                result.CompletedUtc = DateTime.UtcNow;
                return result;
            }

            fresh.Sort((a, b) => a.TimeCreatedUtc.CompareTo(b.TimeCreatedUtc));
            result.EventsStored = _db.SaveEvents("monitor", fresh);

            var catalog = _customRules.Load() is { Count: > 0 } custom ? _catalog.WithCustomRules(custom) : _catalog;
            var engine = new RuleEngine(catalog.Rules);
            var findings = new List<Finding>(engine.Evaluate(fresh, includePro, "monitor", DateTime.UtcNow));
            if (includePro)
            {
                findings.AddRange(new CorrelationEngine(catalog.CorrelationRules).Evaluate(fresh, "monitor", DateTime.UtcNow));
            }

            foreach (var finding in findings.OrderByDescending(f => f.Severity))
            {
                if (_db.FindingExistsByFingerprint(finding.Fingerprint)) continue;
                _db.SaveFinding(finding);
                result.NewFindings.Add(finding);
            }

            result.CompletedUtc = DateTime.UtcNow;
            return result;
        }
        finally
        {
            _gate.Release();
        }
    }
}
