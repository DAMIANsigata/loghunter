using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using LogHunter.App.Controls;
using LogHunter.App.Services;
using LogHunter.Core.Models;

namespace LogHunter.App.Views;

public partial class MonitoringView : UserControl, IPage, IRefreshable
{
    public string Title => "Monitoring";
    public string Subtitle => "Keep watching for new events and alert you";

    private readonly ProGate _gate;
    private readonly DispatcherTimer _timer = new();
    private bool _ticking;
    private DateTime? _lastCheck;
    private string? _lastWarning;

    public MonitoringView()
    {
        InitializeComponent();
        _gate = new ProGate("Continuous monitoring",
            "Monitoring checks your selected event channels on a schedule, evaluates the detection rules against new events and alerts you when something matches — while LogHunter stays open in the background. This is a Pro feature.");
        _gate.Visibility = Visibility.Collapsed;
        RootGrid.Children.Add(_gate);

        _timer.Tick += async (_, _) => await TickAsync();
        AppServices.License.StateChanged += _ => Dispatcher.Invoke(() =>
        {
            ApplyGate();
            if (!AppServices.IsPro && _timer.IsEnabled) StopMonitoring();
        });
    }

    public bool IsRunning => _timer.IsEnabled;

    public void OnNavigated()
    {
        ApplyGate();
        if (!AppServices.IsPro) return;

        var current = AppServices.Settings.MonitoringIntervalSeconds;
        foreach (var item in IntervalCombo.Items.OfType<ComboBoxItem>())
        {
            if (int.TryParse(item.Tag?.ToString(), out var seconds) && seconds == current) item.IsSelected = true;
        }
        RefreshAlerts();
        if (AppServices.Settings.MonitoringEnabled && !_timer.IsEnabled) StartMonitoring();
        UpdateStatus();
    }

    private void ApplyGate()
    {
        var pro = AppServices.IsPro;
        _gate.Visibility = pro ? Visibility.Collapsed : Visibility.Visible;
        ContentRoot.Visibility = pro ? Visibility.Visible : Visibility.Collapsed;
    }

    private void RefreshAlerts()
    {
        var alerts = AppServices.Db.QueryFindings(new FindingQuery { ScanId = "monitor", Limit = 200 });
        AlertsGrid.ItemsSource = alerts;
        AlertsEmpty.Visibility = alerts.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void StartMonitoring()
    {
        _timer.Interval = TimeSpan.FromSeconds(Math.Max(15, AppServices.Settings.MonitoringIntervalSeconds));
        _timer.Start();
        Core.Log.Info("Monitoring started");
        AppServices.Settings.MonitoringEnabled = true;
        UpdateStatus();
        _ = TickAsync();
    }

    private void StopMonitoring()
    {
        _timer.Stop();
        Core.Log.Info("Monitoring stopped");
        AppServices.Settings.MonitoringEnabled = false;
        UpdateStatus();
    }

    private void UpdateStatus()
    {
        var running = _timer.IsEnabled;
        StatusDot.Fill = running ? (System.Windows.Media.Brush)FindResource("SuccessBrush") : (System.Windows.Media.Brush)FindResource("TextMutedBrush");
        StatusTitle.Text = running ? "Monitoring is running" : "Monitoring is stopped";
        StatusDetail.Text = running
            ? $"Checking {string.Join(", ", AppServices.Settings.Channels)} every {AppServices.Settings.MonitoringIntervalSeconds} seconds. High findings raise a notification."
            : "Start monitoring to check for new events in the background.";
        ToggleButton.Content = running ? "Stop monitoring" : "Start monitoring";
        LastCheckText.Text = _lastCheck.HasValue ? $"Last check: {_lastCheck.Value.ToLocalTime():HH:mm:ss}" : "";
        if (_lastWarning != null) StatusDetail.Text = "Warning: " + _lastWarning;
    }

    private void Toggle_Click(object sender, RoutedEventArgs e)
    {
        if (_timer.IsEnabled) StopMonitoring();
        else StartMonitoring();
    }

    private void Interval_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (IntervalCombo.SelectedItem is ComboBoxItem item && int.TryParse(item.Tag?.ToString(), out var seconds))
        {
            AppServices.Settings.MonitoringIntervalSeconds = seconds;
            if (_timer.IsEnabled) _timer.Interval = TimeSpan.FromSeconds(seconds);
            if (IsLoaded) UpdateStatus();
        }
    }

    private async void CheckNow_Click(object sender, RoutedEventArgs e) => await TickAsync();

    private async Task TickAsync()
    {
        if (_ticking || !AppServices.IsPro) return;
        _ticking = true;
        try
        {
            var result = await AppServices.Monitoring.RunOnceAsync(AppServices.Settings.Channels, AppServices.IsPro);
            _lastCheck = result.CompletedUtc;
            _lastWarning = result.Warnings.Count > 0 ? result.Warnings[0] : null;
            UpdateStatus();

            if (result.NewFindings.Count > 0)
            {
                RefreshAlerts();
                var top = result.NewFindings.OrderByDescending(f => f.Severity).First();
                if (AppServices.Settings.NotifyOnFindings)
                {
                    AppServices.Toast($"{result.NewFindings.Count} new alert(s): {top.Title}", top.Severity == Severity.Info ? Severity.Low : top.Severity);
                }
            }
        }
        catch (Exception ex)
        {
            _lastWarning = ex.Message;
            Core.Log.Error("Monitoring tick failed", ex);
        }
        finally
        {
            _ticking = false;
        }
    }

    private void AlertsGrid_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (AlertsGrid.SelectedItem is Finding finding)
        {
            FindingDetailWindow.Show(UiHelpers.Owner, finding, AppServices.IsPro);
            RefreshAlerts();
        }
    }
}
