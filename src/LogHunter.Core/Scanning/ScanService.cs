using LogHunter.Core.Data;
using LogHunter.Core.Detection;
using LogHunter.Core.Events;
using LogHunter.Core.Models;

namespace LogHunter.Core.Scanning;

public sealed class ScanOptions
{
    public string[] Channels { get; set; } = EventLogService.DefaultChannels;
    public DateTime FromUtc { get; set; } = DateTime.UtcNow.AddHours(-24);
    public DateTime ToUtc { get; set; } = DateTime.UtcNow;
    public int MaxEventsPerChannel { get; set; } = 5000;
    /// <summary>When true, Pro rules and correlation rules are evaluated.</summary>
    public bool IncludePro { get; set; }
    public bool PersistEvents { get; set; } = true;
    public bool PersistFindings { get; set; } = true;
}

public sealed record ScanProgress(string Stage, string Message, double Fraction);

/// <summary>Orchestrates: read event logs → store → run rules → run correlation → store findings.</summary>
public sealed class ScanService
{
    private readonly Database _db;
    private readonly EventLogService _events;
    private readonly RuleCatalog _catalog;
    private readonly CustomRuleStore _customRules;

    public event EventHandler<ScanProgress>? Progress;

    public ScanService(Database db, EventLogService events, RuleCatalog catalog, CustomRuleStore customRules)
    {
        _db = db;
        _events = events;
        _catalog = catalog;
        _customRules = customRules;
    }

    public int RuleCount(bool includePro)
    {
        var catalog = CurrentCatalog();
        var engine = new RuleEngine(catalog.Rules);
        var count = engine.RuleCount(includePro);
        if (includePro)
        {
            count += new CorrelationEngine(catalog.CorrelationRules).RuleCount;
        }
        return count;
    }

    private RuleCatalog CurrentCatalog()
    {
        var custom = _customRules.Load();
        return custom.Count > 0 ? _catalog.WithCustomRules(custom) : _catalog;
    }

    public async Task<ScanResult> RunAsync(ScanOptions options, CancellationToken ct = default)
    {
        var result = new ScanResult
        {
            ScanId = "scan-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss") + "-" + Guid.NewGuid().ToString("N")[..6],
            StartedUtc = DateTime.UtcNow,
            Channels = options.Channels,
            ProFeaturesIncluded = options.IncludePro
        };

        var allEvents = new List<LogEvent>();
        var channelCount = Math.Max(1, options.Channels.Length);
        for (var i = 0; i < options.Channels.Length; i++)
        {
            ct.ThrowIfCancellationRequested();
            var channel = options.Channels[i];
            Report("read", $"Reading {channel}…", 0.05 + 0.45 * i / channelCount);
            try
            {
                var read = await Task.Run(() => _events.ReadEvents(channel, options.FromUtc, options.ToUtc, options.MaxEventsPerChannel, ct), ct).ConfigureAwait(false);
                allEvents.AddRange(read);
                Report("read", $"{channel}: {read.Count} events", 0.05 + 0.45 * (i + 1) / channelCount);
            }
            catch (EventLogAccessException ex)
            {
                result.Warnings.Add(ex.Message);
                Log.Warn($"Scan warning: {ex.Message}");
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                result.Warnings.Add($"{channel}: {ex.Message}");
                Log.Error($"Unexpected error reading {channel}", ex);
            }
        }

        ct.ThrowIfCancellationRequested();
        allEvents.Sort((a, b) => a.TimeCreatedUtc.CompareTo(b.TimeCreatedUtc));
        result.EventsScanned = allEvents.Count;

        if (options.PersistEvents && allEvents.Count > 0)
        {
            Report("store", "Storing events…", 0.55);
            result.EventsStored = await Task.Run(() => _db.SaveEvents(result.ScanId, allEvents), ct).ConfigureAwait(false);
        }

        Report("analyze", "Evaluating detection rules…", 0.65);
        var catalog = CurrentCatalog();
        var engine = new RuleEngine(catalog.Rules);
        var findings = new List<Finding>(engine.Evaluate(allEvents, options.IncludePro, result.ScanId, DateTime.UtcNow));

        if (options.IncludePro)
        {
            Report("analyze", "Evaluating correlation rules…", 0.8);
            var correlation = new CorrelationEngine(catalog.CorrelationRules);
            findings.AddRange(correlation.Evaluate(allEvents, result.ScanId, DateTime.UtcNow));
        }

        findings.Sort((a, b) => b.Severity != a.Severity ? b.Severity.CompareTo(a.Severity) : a.FirstSeenUtc.CompareTo(b.FirstSeenUtc));
        result.Findings = findings;
        result.FindingsCount = findings.Count;
        result.CompletedUtc = DateTime.UtcNow;

        if (options.PersistFindings && findings.Count > 0)
        {
            Report("store", "Storing findings…", 0.9);
            await Task.Run(() => _db.SaveFindings(findings), ct).ConfigureAwait(false);
        }
        await Task.Run(() => _db.SaveScan(result), ct).ConfigureAwait(false);

        Report("done", $"Scan complete: {result.EventsScanned} events, {result.FindingsCount} findings", 1.0);
        return result;
    }

    private void Report(string stage, string message, double fraction) => Progress?.Invoke(this, new ScanProgress(stage, message, fraction));
}
