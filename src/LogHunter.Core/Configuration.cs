using System.Text.Json;
using LogHunter.Core.Data;

namespace LogHunter.Core;

/// <summary>Feature keys used for edition gating.</summary>
public static class FeatureKeys
{
    public const string BasicDashboard = "basic_dashboard";
    public const string EventExplorer = "event_explorer";
    public const string StandardRules = "standard_rules";
    public const string CsvExport = "csv_export";
    public const string AdvancedRules = "advanced_rules";
    public const string EventCorrelation = "event_correlation";
    public const string ContinuousMonitoring = "continuous_monitoring";
    public const string PdfReporting = "pdf_reporting";
    public const string CustomRules = "custom_rules";
    public const string Investigations = "investigations";
    public const string RuleUpdates = "rule_updates";
    public const string PrioritySupport = "priority_support";

    public static readonly string[] ProFeatures =
    {
        AdvancedRules, EventCorrelation, ContinuousMonitoring, PdfReporting, CustomRules, Investigations, RuleUpdates, PrioritySupport
    };
}

/// <summary>Product-level configuration that can be changed without rebuilding the application.</summary>
public static class AppConfig
{
    public const string DefaultApiBaseUrl = "https://loghunter-api.onrender.com";

    private sealed class ConfigModel
    {
        public string? ApiBaseUrl { get; set; }
        public string? PrivacyPolicyUrl { get; set; }
        public string? TermsUrl { get; set; }
        public string? WebsiteUrl { get; set; }
        public string? SupportEmail { get; set; }
        public string? CheckoutBaseUrl { get; set; }
    }

    private static ConfigModel? _cached;
    private static readonly object Gate = new();

    private static ConfigModel Load()
    {
        lock (Gate)
        {
            if (_cached != null) return _cached;
            ConfigModel? model = null;
            try
            {
                var path = Path.Combine(AppPaths.DataDirectory, "config.json");
                if (File.Exists(path))
                {
                    model = JsonSerializer.Deserialize<ConfigModel>(File.ReadAllText(path), Json.Options);
                }
            }
            catch (Exception ex)
            {
                Log.Warn("Could not read config.json: " + ex.Message);
            }
            _cached = model ?? new ConfigModel();
            return _cached;
        }
    }

    public static void Reload()
    {
        lock (Gate) _cached = null;
    }

    public static string ApiBaseUrl
    {
        get
        {
            var env = Environment.GetEnvironmentVariable("LOGHUNTER_API_URL");
            if (!string.IsNullOrWhiteSpace(env)) return env.TrimEnd('/');
            var configured = Load().ApiBaseUrl;
            return string.IsNullOrWhiteSpace(configured) ? DefaultApiBaseUrl : configured.TrimEnd('/');
        }
    }

    public static string PrivacyPolicyUrl => Load().PrivacyPolicyUrl ?? AppInfo.PrivacyPolicyUrl;
    public static string TermsUrl => Load().TermsUrl ?? AppInfo.TermsUrl;
    public static string WebsiteUrl => Load().WebsiteUrl ?? AppInfo.Website;
    public static string SupportEmail => Load().SupportEmail ?? AppInfo.SupportEmail;
    public static string? CheckoutBaseUrl => Load().CheckoutBaseUrl;
}

/// <summary>Typed access to user settings stored in the local database.</summary>
public sealed class SettingsStore
{
    private readonly Database _db;

    public SettingsStore(Database db) => _db = db;

    public string[] Channels
    {
        get
        {
            var raw = _db.GetSetting("channels");
            if (string.IsNullOrWhiteSpace(raw)) return new[] { "System", "Application", "Security" };
            return raw.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        }
        set => _db.SetSetting("channels", string.Join(",", value));
    }

    public int MaxEventsPerChannel
    {
        get => GetInt("max_events_per_channel", 5000);
        set => _db.SetSetting("max_events_per_channel", Math.Clamp(value, 100, 50000).ToString());
    }

    public int DefaultScanRangeHours
    {
        get => GetInt("default_scan_range_hours", 24);
        set => _db.SetSetting("default_scan_range_hours", Math.Clamp(value, 1, 720).ToString());
    }

    public bool AutoScanOnStart
    {
        get => GetBool("auto_scan_on_start", true);
        set => _db.SetSetting("auto_scan_on_start", value ? "1" : "0");
    }

    public int MonitoringIntervalSeconds
    {
        get => GetInt("monitoring_interval_seconds", 60);
        set => _db.SetSetting("monitoring_interval_seconds", Math.Clamp(value, 15, 3600).ToString());
    }

    public bool NotifyOnFindings
    {
        get => GetBool("notify_on_findings", true);
        set => _db.SetSetting("notify_on_findings", value ? "1" : "0");
    }

    public string UpdateChannel
    {
        get
        {
            var v = _db.GetSetting("update_channel");
            return string.Equals(v, "beta", StringComparison.OrdinalIgnoreCase) ? "beta" : "stable";
        }
        set => _db.SetSetting("update_channel", string.Equals(value, "beta", StringComparison.OrdinalIgnoreCase) ? "beta" : "stable");
    }

    public bool AutoCheckUpdates
    {
        get => GetBool("auto_check_updates", true);
        set => _db.SetSetting("auto_check_updates", value ? "1" : "0");
    }

    public int RetentionDays
    {
        get => GetInt("retention_days", 30);
        set => _db.SetSetting("retention_days", Math.Clamp(value, 1, 365).ToString());
    }

    public bool MonitoringEnabled
    {
        get => GetBool("monitoring_enabled", false);
        set => _db.SetSetting("monitoring_enabled", value ? "1" : "0");
    }

    private int GetInt(string key, int fallback) => int.TryParse(_db.GetSetting(key), out var v) ? v : fallback;
    private bool GetBool(string key, bool fallback) => _db.GetSetting(key) is { } s ? s == "1" || s.Equals("true", StringComparison.OrdinalIgnoreCase) : fallback;
}
