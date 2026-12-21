using System.Net.Http;
using System.Text.Json;
using LogHunter.Core;
using LogHunter.Core.Data;
using LogHunter.Core.Detection;
using LogHunter.Core.Events;
using LogHunter.Core.Licensing;
using LogHunter.Core.Models;
using LogHunter.Core.Pricing;
using LogHunter.Core.Reporting;
using LogHunter.Core.Scanning;
using LogHunter.Core.Update;

// LogHunter headless helper: licence operations, scans without UI, PDF generation and update checks.
// Usage: lh <version|status|activate KEY|validate|deactivate|scan|report OUT.pdf|updates|pricing>

var command = args.Length > 0 ? args[0].ToLowerInvariant() : "help";

string Option(string name, string fallback)
{
    for (var i = 0; i < args.Length - 1; i++)
    {
        if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase)) return args[i + 1];
    }
    return fallback;
}

HttpClient Http() => new() { Timeout = TimeSpan.FromSeconds(20) };
LicenseManager Manager() => new(new LicenseStorage(), new LicenseClient(Http()));

switch (command)
{
    case "version":
        Console.WriteLine(AppInfo.Version);
        break;

    case "status":
    {
        var manager = Manager();
        var state = manager.Load();
        Console.WriteLine(JsonSerializer.Serialize(new
        {
            state.Tier, state.IsPro, state.Plan, state.StatusMessage, state.LicenseId, state.LicenseKeyMasked, state.Email,
            state.SubscriptionExpiresUtc, state.GraceUntilUtc, state.LastValidatedUtc, state.DevicesActive, state.MaxDevices, deviceId = manager.DeviceId
        }, new JsonSerializerOptions { WriteIndented = true }));
        break;
    }

    case "activate":
    {
        if (args.Length < 2) { Console.Error.WriteLine("usage: lh activate <license-key>"); return 2; }
        var manager = Manager();
        manager.Load();
        var result = await manager.ActivateAsync(args[1]);
        Console.WriteLine((result.Ok ? "OK: " : "FAILED: ") + result.Message);
        Console.WriteLine($"tier={manager.State.Tier} plan={manager.State.Plan} devices={manager.State.DevicesActive}/{manager.State.MaxDevices} graceUntil={manager.State.GraceUntilUtc:O}");
        return result.Ok ? 0 : 1;
    }

    case "validate":
    {
        var manager = Manager();
        manager.Load();
        var result = await manager.ValidateAsync();
        Console.WriteLine((result.Ok ? "OK: " : "FAILED: ") + result.Message);
        return result.Ok ? 0 : 1;
    }

    case "deactivate":
    {
        var manager = Manager();
        manager.Load();
        var result = await manager.DeactivateAsync();
        Console.WriteLine((result.Ok ? "OK: " : "FAILED: ") + result.Message);
        return result.Ok ? 0 : 1;
    }

    case "scan":
    {
        AppPaths.EnsureCreated();
        using var db = new Database(Option("--db", AppPaths.DatabasePath));
        var hours = int.TryParse(Option("--hours", "24"), out var h) ? h : 24;
        var channels = Option("--channels", "System,Application").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var includePro = args.Contains("--pro");
        var catalog = RuleCatalog.LoadEmbedded();
        var custom = new CustomRuleStore(Option("--custom-rules", AppPaths.CustomRulesPath));
        var service = new ScanService(db, new EventLogService(), catalog, custom);
        var result = await service.RunAsync(new ScanOptions
        {
            Channels = channels,
            FromUtc = DateTime.UtcNow.AddHours(-hours),
            ToUtc = DateTime.UtcNow,
            MaxEventsPerChannel = int.TryParse(Option("--max", "5000"), out var m) ? m : 5000,
            IncludePro = includePro,
            PersistEvents = !args.Contains("--no-store")
        });
        Console.WriteLine($"scan {result.ScanId}: {result.EventsScanned} events ({result.EventsStored} stored), {result.FindingsCount} findings, pro={includePro}, {result.Duration.TotalSeconds:0.0}s");
        foreach (var warning in result.Warnings) Console.WriteLine("  warning: " + warning);
        foreach (var finding in result.Findings.Take(15)) Console.WriteLine($"  [{finding.Severity}] {finding.RuleId} {finding.Title} ({finding.EventCount} events)");
        break;
    }

    case "report":
    {
        var outPath = args.Length > 1 ? args[1] : Path.Combine(AppPaths.ReportsDirectory, $"LogHunter-Report-{DateTime.Now:yyyyMMdd-HHmmss}.pdf");
        AppPaths.EnsureCreated();
        using var db = new Database(Option("--db", AppPaths.DatabasePath));
        var findings = db.QueryFindings(new FindingQuery { Limit = 500 });
        var stats = db.GetStats();
        var lastScan = db.GetLastScan();
        var model = new ReportModel
        {
            Pro = true, Edition = "Pro (sample)", ProductVersion = AppInfo.Version, ComputerName = Environment.MachineName,
            GeneratedUtc = DateTime.UtcNow, FromUtc = lastScan?.StartedUtc ?? DateTime.UtcNow.AddDays(-1), ToUtc = lastScan?.CompletedUtc ?? DateTime.UtcNow,
            Stats = stats, Findings = findings, RulesEvaluated = 50, LicensedTo = "cli@loghunter.app", MaxFindingsInReport = 40
        };
        var bytes = ReportRenderer.BuildPdf(model);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outPath))!);
        await File.WriteAllBytesAsync(outPath, bytes);
        Console.WriteLine($"wrote {outPath} ({bytes.Length} bytes, {findings.Count} findings, {stats.TotalEvents} events)");
        break;
    }

    case "updates":
    {
        var service = new UpdateService(Http());
        var result = await service.CheckAsync(Option("--channel", "stable"));
        Console.WriteLine(result.Error != null
            ? "update check failed: " + result.Error
            : result.UpdateAvailable ? $"update available: {result.Latest?.Version} ({result.Latest?.DownloadUrl})" : $"up to date ({result.CurrentVersion})");
        break;
    }

    case "pricing":
    {
        var service = new PricingService(Http());
        var config = await service.RefreshAsync();
        foreach (var plan in config.Plans) Console.WriteLine($"{plan.Id,-14} {PricingService.FormatPrice(config, plan)}{PricingService.FormatBilling(plan)}");
        break;
    }

    case "self-test":
    {
        // Exercises the local stack without touching the network or the real event log.
        AppPaths.EnsureCreated();
        using var db = new Database(Option("--db", AppPaths.DatabasePath));
        var catalog = RuleCatalog.LoadEmbedded();
        var engine = new RuleEngine(catalog.Rules);
        var now = DateTime.UtcNow;
        var events = Enumerable.Range(0, 6).Select(i => new LogEvent
        {
            Channel = "Security", EventId = 4625, TimeCreatedUtc = now.AddMinutes(-10 + i), Message = "An account failed to log on.", RecordId = 900000 + i,
            Properties = new List<string> { "-", "SYSTEM", "NT AUTHORITY", "0x3e7", "self-test-user", "TEST", "0xC000006D", "-", "0xC000006A", "3", "-", "-", "-", "-", "-", "0", "0x0", "-", "203.0.113.5", "0" }
        }).ToList();
        var findings = engine.Evaluate(events, includePro: true, "self-test", now);
        Console.WriteLine($"self-test: {events.Count} synthetic events → {findings.Count} findings: {string.Join(", ", findings.Select(f => f.RuleId))}");
        break;
    }

    default:
        Console.WriteLine("LogHunter CLI - created by Damian Gherman");
        Console.WriteLine("  lh version | status | activate <key> | validate | deactivate");
        Console.WriteLine("  lh scan [--hours 24] [--channels System,Application] [--pro] [--max 5000] [--no-store] [--db path]");
        Console.WriteLine("  lh report [out.pdf] [--db path]");
        Console.WriteLine("  lh updates [--channel stable|beta]");
        Console.WriteLine("  lh pricing");
        Console.WriteLine("  lh self-test");
        Console.WriteLine("Environment: LOGHUNTER_API_URL overrides the licensing endpoint, LOGHUNTER_DATA_DIR the data folder.");
        break;
}

return 0;
