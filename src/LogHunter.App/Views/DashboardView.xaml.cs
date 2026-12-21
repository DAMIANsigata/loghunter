using LogHunter.App.Converters;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using LogHunter.App.Controls;
using LogHunter.App.Services;
using LogHunter.Core.Models;
using LogHunter.Core.Scanning;

namespace LogHunter.App.Views;

public partial class DashboardView : UserControl, IPage, IRefreshable
{
    public string Title => "Dashboard";
    public string Subtitle => "What your Windows event logs are telling you";

    private bool _autoScanAttempted;

    public DashboardView()
    {
        InitializeComponent();
    }

    public static bool IsVisibleForEdition(Finding finding, bool isPro) =>
        isPro || finding.RuleId.StartsWith("LH-F", StringComparison.OrdinalIgnoreCase);

    public static List<Finding> VisibleFindings(bool isPro, int limit = 2000)
    {
        var findings = AppServices.Db.QueryFindings(new FindingQuery { Limit = limit });
        return isPro ? findings : findings.Where(f => IsVisibleForEdition(f, false)).ToList();
    }

    public static int ScoreFor(IEnumerable<Finding> findings)
    {
        var score = 100;
        foreach (var f in findings) score -= f.Severity.Weight();
        return Math.Clamp(score, 0, 100);
    }

    public void OnNavigated()
    {
        Refresh();
        if (!_autoScanAttempted)
        {
            _autoScanAttempted = true;
            if (AppServices.Settings.AutoScanOnStart)
            {
                var last = AppServices.Db.GetStats().LastScanUtc;
                if (last == null || last < DateTime.UtcNow.AddMinutes(-15))
                {
                    _ = RunScanAsync(24);
                }
            }
        }
    }

    private void Refresh()
    {
        var stats = AppServices.Db.GetStats();
        var isPro = AppServices.IsPro;
        var findings = VisibleFindings(isPro);

        EventsTile.Text = stats.TotalEvents.ToString("N0");
        EventsSubTile.Text = $"{stats.EventsLast24h:N0} in the last 24 hours";

        FindingsTile.Text = findings.Count.ToString("N0");
        FindingsSubTile.Text = isPro ? $"{stats.OpenInvestigations} open investigation(s)" : "standard rules · Free edition";

        var attention = findings.Count(f => f.Severity is Severity.Critical or Severity.High);
        AttentionTile.Text = attention.ToString("N0");
        AttentionSubTile.Text = $"{findings.Count(f => f.Severity == Severity.Critical)} critical · {findings.Count(f => f.Severity == Severity.High)} high";

        var score = ScoreFor(findings);
        ScoreTile.Text = score.ToString();
        ScoreTile.Foreground = score >= 70 ? UiHelpers.Brush("SuccessBrush") : score >= 40 ? UiHelpers.Brush("WarningBrush") : UiHelpers.Brush("DangerBrush");
        ScoreSubTile.Text = score >= 70 ? "looking calm" : score >= 40 ? "worth a closer look" : "needs attention";

        var slices = new List<ChartSlice>
        {
            new() { Label = "Critical", Value = findings.Count(f => f.Severity == Severity.Critical), Color = SeverityBrushes.Critical },
            new() { Label = "High", Value = findings.Count(f => f.Severity == Severity.High), Color = SeverityBrushes.High },
            new() { Label = "Medium", Value = findings.Count(f => f.Severity == Severity.Medium), Color = SeverityBrushes.Medium },
            new() { Label = "Low", Value = findings.Count(f => f.Severity == Severity.Low), Color = SeverityBrushes.Low },
            new() { Label = "Info", Value = findings.Count(f => f.Severity == Severity.Info), Color = SeverityBrushes.Info }
        };
        SeverityChart.Slices = slices;
        ChartEmptyText.Visibility = findings.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

        FindingsGrid.ItemsSource = findings.OrderByDescending(f => f.Severity).ThenByDescending(f => f.LastSeenUtc).Take(8).ToList();
        FindingsEmptyText.Visibility = findings.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

        var channels = AppServices.Settings.Channels;
        ChannelsText.Text = $"Channels: {string.Join(", ", channels)}  ·  max {AppServices.Settings.MaxEventsPerChannel:N0} events per channel";

        var lastScan = AppServices.Db.GetLastScan();
        if (lastScan != null)
        {
            ScanInfoText.Text = $"Last scan: {lastScan.CompletedUtc.ToLocalTime():yyyy-MM-dd HH:mm} · {lastScan.EventsScanned:N0} events · {lastScan.FindingsCount} findings";
            if (!string.IsNullOrEmpty(lastScan.Message))
            {
                AdminBannerText.Text = lastScan.Message!;
                AdminBanner.Visibility = Visibility.Visible;
            }
        }
        else
        {
            ScanInfoText.Text = "No scan has been run yet.";
        }

        AdminBanner.Visibility = !AppServices.IsElevated || (lastScan?.Message != null) ? Visibility.Visible : Visibility.Collapsed;
    }

    private int SelectedRangeHours()
    {
        if (RangeCombo.SelectedItem is ComboBoxItem item && int.TryParse(item.Tag?.ToString(), out var hours)) return hours;
        return 24;
    }

    private async void Scan_Click(object sender, RoutedEventArgs e) => await RunScanAsync(SelectedRangeHours());

    private async Task RunScanAsync(int hours)
    {
        if (ScanRunner.IsRunning) return;
        ScanButton.IsEnabled = false;
        ScanButton.Content = "Scanning…";
        try
        {
            var result = await ScanRunner.RunAsync(hours, p => ScanInfoText.Text = p.Message);
            if (result != null)
            {
                Refresh();
                var visible = DashboardView.VisibleFindings(AppServices.IsPro).Count;
                var summary = result.Warnings.Count > 0
                    ? $"Scan finished with warnings: {result.Warnings[0]}"
                    : $"Scan finished: {result.EventsScanned:N0} events analysed, {result.FindingsCount} findings ({visible} visible in your edition).";
                AppServices.Toast(summary, result.Warnings.Count > 0 ? Severity.Medium : Severity.Info);
            }
        }
        finally
        {
            ScanButton.IsEnabled = true;
            ScanButton.Content = "Scan now";
        }
    }

    private void RestartAdmin_Click(object sender, RoutedEventArgs e)
    {
        AppServices.RestartAsAdministrator();
        Application.Current.MainWindow?.Close();
    }

    private void OpenFindings_Click(object sender, RoutedEventArgs e) => (Application.Current.MainWindow as MainWindow)?.ShowPage("findings");

    private void FindingsGrid_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (FindingsGrid.SelectedItem is Finding finding)
        {
            FindingDetailWindow.Show(UiHelpers.Owner, finding, AppServices.IsPro);
        }
    }
}
