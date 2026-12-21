using LogHunter.App.Controls;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using LogHunter.App.Services;
using LogHunter.Core;

namespace LogHunter.App.Views;

public partial class SettingsView : UserControl, IPage, IRefreshable
{
    public string Title => "Settings";
    public string Subtitle => "Channels, scan limits, updates and data";

    private static readonly string[] KnownChannels =
    {
        "System",
        "Application",
        "Security",
        "Microsoft-Windows-PowerShell/Operational",
        "Microsoft-Windows-TaskScheduler/Operational",
        "Microsoft-Windows-Windows Defender/Operational"
    };

    private readonly List<CheckBox> _channelBoxes = new();

    public SettingsView()
    {
        InitializeComponent();
    }

    public void OnNavigated()
    {
        var settings = AppServices.Settings;
        var selected = settings.Channels;

        ChannelsPanel.Children.Clear();
        _channelBoxes.Clear();
        foreach (var channel in KnownChannels)
        {
            var box = new CheckBox
            {
                Content = channel,
                Style = (Style)FindResource("DarkCheck"),
                IsChecked = selected.Contains(channel, StringComparer.OrdinalIgnoreCase),
                Margin = new Thickness(0, 0, 0, 8)
            };
            _channelBoxes.Add(box);
            ChannelsPanel.Children.Add(box);
        }

        MaxEventsBox.Text = settings.MaxEventsPerChannel.ToString();
        RangeBox.Text = settings.DefaultScanRangeHours.ToString();
        AutoScanCheck.IsChecked = settings.AutoScanOnStart;
        NotifyCheck.IsChecked = settings.NotifyOnFindings;
        AutoUpdateCheck.IsChecked = settings.AutoCheckUpdates;
        RetentionBox.Text = settings.RetentionDays.ToString();

        SelectComboByTag(IntervalCombo, settings.MonitoringIntervalSeconds.ToString());
        SelectComboByTag(ChannelCombo, settings.UpdateChannel);

        var stats = AppServices.Db.GetStats();
        DataInfoText.Text = $"Database: {AppPaths.DatabasePath} (schema v{AppServices.Db.SchemaVersion})\n" +
                            $"Stored: {stats.TotalEvents:N0} events · {stats.TotalFindings:N0} findings · {stats.ScanCount} scans\n" +
                            $"Licensing API: {AppConfig.ApiBaseUrl}";
        UpdateStatusText.Text = "";
        SaveStatusText.Text = "";
    }

    private static void SelectComboByTag(ComboBox combo, string tag)
    {
        foreach (var item in combo.Items.OfType<ComboBoxItem>())
        {
            if (string.Equals(item.Tag?.ToString(), tag, StringComparison.OrdinalIgnoreCase))
            {
                item.IsSelected = true;
                return;
            }
        }
        if (combo.Items.Count > 0 && combo.SelectedIndex < 0) combo.SelectedIndex = 0;
    }

    private static string SelectedTag(ComboBox combo, string fallback) =>
        (combo.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? fallback;

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        var settings = AppServices.Settings;
        var channels = _channelBoxes.Where(b => b.IsChecked == true).Select(b => b.Content?.ToString() ?? "").Where(c => c.Length > 0).ToArray();
        if (channels.Length == 0)
        {
            AppServices.Toast("Select at least one event channel.", Core.Models.Severity.Medium);
            return;
        }
        settings.Channels = channels;
        if (int.TryParse(MaxEventsBox.Text.Trim(), out var max)) settings.MaxEventsPerChannel = max;
        if (int.TryParse(RangeBox.Text.Trim(), out var range)) settings.DefaultScanRangeHours = range;
        if (int.TryParse(RetentionBox.Text.Trim(), out var retention)) settings.RetentionDays = retention;
        settings.AutoScanOnStart = AutoScanCheck.IsChecked == true;
        settings.NotifyOnFindings = NotifyCheck.IsChecked == true;
        settings.AutoCheckUpdates = AutoUpdateCheck.IsChecked == true;
        if (int.TryParse(SelectedTag(IntervalCombo, "60"), out var interval)) settings.MonitoringIntervalSeconds = interval;
        settings.UpdateChannel = SelectedTag(ChannelCombo, "stable");

        MaxEventsBox.Text = settings.MaxEventsPerChannel.ToString();
        RangeBox.Text = settings.DefaultScanRangeHours.ToString();
        RetentionBox.Text = settings.RetentionDays.ToString();
        SaveStatusText.Text = "Saved.";
        AppServices.Toast("Settings saved.");
    }

    private async void CheckUpdates_Click(object sender, RoutedEventArgs e)
    {
        UpdateStatusText.Text = "Checking…";
        var channel = SelectedTag(ChannelCombo, "stable");
        try
        {
            var result = await AppServices.Updates.CheckAsync(channel);
            if (result.Error != null)
            {
                UpdateStatusText.Text = result.Error;
            }
            else if (result.UpdateAvailable && result.Latest != null)
            {
                UpdateStatusText.Text = $"Version {result.Latest.Version} is available (you have {AppInfo.Version}).";
                AppServices.OpenUrl(string.IsNullOrEmpty(result.Latest.DownloadUrl) ? result.Latest.ReleaseUrl : result.Latest.DownloadUrl);
            }
            else
            {
                UpdateStatusText.Text = $"You are up to date (v{AppInfo.Version}).";
            }
        }
        catch (Exception ex)
        {
            UpdateStatusText.Text = "Update check failed: " + ex.Message;
        }
    }

    private void OpenDataFolder_Click(object sender, RoutedEventArgs e)
    {
        Directory.CreateDirectory(AppPaths.DataDirectory);
        UiHelpers.RevealInExplorer(AppPaths.DataDirectory);
    }

    private void ClearData_Click(object sender, RoutedEventArgs e)
    {
        if (!UiHelpers.Confirm("Delete all captured events, findings, investigations and scan history?\n\nSettings, your license and custom rules are kept. This cannot be undone.")) return;
        AppServices.Db.ClearCapturedData();
        AppServices.Toast("Captured data cleared.");
        OnNavigated();
    }
}
