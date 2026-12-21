using System.Diagnostics;
using System.Net.Http;
using LogHunter.Core;
using LogHunter.Core.Data;
using LogHunter.Core.Detection;
using LogHunter.Core.Events;
using LogHunter.Core.Licensing;
using LogHunter.Core.Models;
using LogHunter.Core.Pricing;
using LogHunter.Core.Scanning;
using LogHunter.Core.Update;

namespace LogHunter.App.Services;

/// <summary>Application-wide service locator, created once at startup.</summary>
public static class AppServices
{
    public static Database Db { get; private set; } = null!;
    public static SettingsStore Settings { get; private set; } = null!;
    public static EventLogService EventLogs { get; private set; } = null!;
    public static RuleCatalog Catalog { get; private set; } = null!;
    public static CustomRuleStore CustomRules { get; private set; } = null!;
    public static ScanService Scans { get; private set; } = null!;
    public static MonitoringService Monitoring { get; private set; } = null!;
    public static LicenseManager License { get; private set; } = null!;
    public static PricingService Pricing { get; private set; } = null!;
    public static UpdateService Updates { get; private set; } = null!;
    public static HttpClient Http { get; private set; } = null!;

    public static bool IsPro => License.State.IsPro;
    public static bool IsElevated => EventLogService.IsElevated;

    public static UpdateCheckResult? LastUpdateCheck { get; private set; }
    public static event Action<UpdateCheckResult>? UpdateChecked;
    public static event Action<string, Severity>? ToastRequested;
    /// <summary>Raised by Pro-gated pages when the user wants to see the plans / enter a key.</summary>
    public static event Action? UpgradeRequested;
    public static void RequestUpgrade() => UpgradeRequested?.Invoke();

    public static void Initialize()
    {
        AppPaths.EnsureCreated();
        Http = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
        Http.DefaultRequestHeaders.UserAgent.ParseAdd(AppInfo.UserAgent);

        Db = Database.OpenDefault();
        Settings = new SettingsStore(Db);
        EventLogs = new EventLogService();
        Catalog = RuleCatalog.LoadEmbedded();
        CustomRules = new CustomRuleStore(AppPaths.CustomRulesPath);
        Scans = new ScanService(Db, EventLogs, Catalog, CustomRules);
        Monitoring = new MonitoringService(Db, EventLogs, Catalog, CustomRules);
        License = new LicenseManager(new LicenseStorage(), new LicenseClient(Http));
        License.Load();
        Pricing = new PricingService(Http);
        Pricing.LoadLocal();
        Updates = new UpdateService(Http);
    }

    public static async Task CheckUpdatesAsync(bool manual)
    {
        if (!manual && !Settings.AutoCheckUpdates) return;
        try
        {
            var result = await Updates.CheckAsync(Settings.UpdateChannel).ConfigureAwait(false);
            LastUpdateCheck = result;
            UpdateChecked?.Invoke(result);
        }
        catch (Exception ex)
        {
            Log.Warn("Update check failed: " + ex.Message);
        }
    }

    public static void Toast(string message, Severity severity = Severity.Info) => ToastRequested?.Invoke(message, severity);

    public static void OpenUrl(string url)
    {
        try
        {
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            Log.Warn("Could not open URL: " + ex.Message);
        }
    }

    public static void RestartAsAdministrator()
    {
        try
        {
            var exe = Environment.ProcessPath ?? Process.GetCurrentProcess().MainModule?.FileName;
            if (!string.IsNullOrEmpty(exe))
            {
                Process.Start(new ProcessStartInfo(exe) { UseShellExecute = true, Verb = "runas" });
            }
        }
        catch (Exception ex)
        {
            Log.Warn("Elevation cancelled or failed: " + ex.Message);
        }
    }
}
