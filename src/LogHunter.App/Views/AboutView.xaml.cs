using System.Windows;
using System.Windows.Controls;
using LogHunter.App.Services;
using LogHunter.Core;
using LogHunter.Core.Licensing;

namespace LogHunter.App.Views;

public partial class AboutView : UserControl, IPage, IRefreshable
{
    public string Title => "About";
    public string Subtitle => "Version, rules and disclaimers";

    public AboutView()
    {
        InitializeComponent();
    }

    public void OnNavigated()
    {
        var catalog = AppServices.Catalog;
        var freeRules = catalog.Rules.Count(r => r.Edition == "Free");
        var proRules = catalog.Rules.Count(r => r.Edition == "Pro");
        VersionText.Text = $"Version {AppInfo.Version} · build {AppInfo.PackageVersion} · {(AppServices.IsPro ? "Pro edition" : "Free edition")} · {AppInfo.Copyright}";
        RulesText.Text = $"Rules: {freeRules} standard + {proRules} advanced detection rules, {catalog.CorrelationRules.Count} correlation rules (rules version {catalog.RulesVersion}).";
        DataText.Text = $"Data folder: {AppPaths.DataDirectory} · database schema v{AppServices.Db.SchemaVersion}";
        var state = AppServices.License.State;
        SocialText.Text = "GitHub: github.com/DAMIANsigata  ·  LinkedIn: linkedin.com/in/gherman-damian  ·  Discord: zwxde";
        LicenseText.Text = state.IsPro
            ? $"License: {state.Tier} · {state.LicenseKeyMasked} · {state.Email ?? "no e-mail on file"} · devices {state.DevicesActive ?? 0}/{state.MaxDevices}"
            : "License: Free edition (no license activated)";
    }

    private void GitHub_Click(object sender, RoutedEventArgs e) => AppServices.OpenUrl(AppInfo.AuthorGitHubUrl);
    private void LinkedIn_Click(object sender, RoutedEventArgs e) => AppServices.OpenUrl(AppInfo.AuthorLinkedInUrl);

    private void Discord_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Clipboard.SetText(AppInfo.AuthorDiscord);
            AppServices.Toast($"Discord handle copied to the clipboard: {AppInfo.AuthorDiscord}");
        }
        catch (Exception ex)
        {
            AppServices.Toast($"Discord: {AppInfo.AuthorDiscord} (clipboard unavailable: {ex.Message})", Core.Models.Severity.Low);
        }
    }

    private void Privacy_Click(object sender, RoutedEventArgs e) => AppServices.OpenUrl(AppConfig.PrivacyPolicyUrl);
    private void Terms_Click(object sender, RoutedEventArgs e) => AppServices.OpenUrl(AppConfig.TermsUrl);
    private void Website_Click(object sender, RoutedEventArgs e) => AppServices.OpenUrl(AppConfig.WebsiteUrl);
    private void Releases_Click(object sender, RoutedEventArgs e) => AppServices.OpenUrl(AppInfo.ReleasesUrl);
    private void Support_Click(object sender, RoutedEventArgs e) => AppServices.OpenUrl("mailto:" + AppConfig.SupportEmail);
}
