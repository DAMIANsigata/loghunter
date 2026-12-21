using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using LogHunter.App.Controls;
using LogHunter.App.Services;
using LogHunter.App.Views;
using LogHunter.Core;
using LogHunter.Core.Licensing;
using LogHunter.Core.Models;

namespace LogHunter.App;

public partial class MainWindow : Window
{
    private sealed record NavItem(string Key, string Title, string Glyph, bool ProOnly, Func<UserControl> Factory, string Subtitle);

    private readonly List<(NavItem Item, NavButton Button)> _navButtons = new();
    private readonly Dictionary<string, UserControl> _views = new();
    private readonly DispatcherTimer _toastTimer = new() { Interval = TimeSpan.FromSeconds(7) };
    private readonly DispatcherTimer _licenseTimer = new() { Interval = TimeSpan.FromMinutes(5) };

    private string _currentKey = "";

    private static readonly NavItem[] NavItems =
    {
        new("dashboard", "Dashboard", "\uE80F", false, () => new DashboardView(), "What your Windows event logs are telling you"),
        new("explorer", "Event Explorer", "\uE8A5", false, () => new EventExplorerView(), "Browse the events collected by your scans"),
        new("findings", "Findings", "\uE7BA", false, () => new FindingsView(), "Detection results with context and next steps"),
        new("correlation", "Correlation", "\uE71B", true, () => new CorrelationView(), "Multi-event patterns across logon, service, audit and Defender events"),
        new("monitoring", "Monitoring", "\uE9D9", true, () => new MonitoringView(), "Keep watching for new events and alert you"),
        new("investigations", "Investigations", "\uE81C", true, () => new InvestigationsView(), "Organise findings into cases with notes and status"),
        new("reports", "Reports", "\uE7C3", true, () => new ReportsView(), "Generate a PDF report or export data as CSV"),
        new("customrules", "Custom rules", "\uE70F", true, () => new CustomRulesView(), "Write your own detections for your environment"),
        new("license", "License", "\uE8D7", false, () => new LicenseView(), "Activation, devices and plans"),
        new("settings", "Settings", "\uE713", false, () => new SettingsView(), "Channels, scan limits, updates and data"),
        new("about", "About", "\uE946", false, () => new AboutView(), "Version, rules and disclaimers")
    };

    public MainWindow()
    {
        InitializeComponent();
        VersionLabel.Text = $"LogHunter {AppInfo.Version}";
        EditionLabel.Text = "Free edition";
        BuildNavigation();
        ShowPage("dashboard");

        _toastTimer.Tick += (_, _) => { _toastTimer.Stop(); ToastBorder.Visibility = Visibility.Collapsed; };
        _licenseTimer.Tick += (_, _) => AppServices.License.Refresh();
        _licenseTimer.Start();

        AppServices.License.StateChanged += OnLicenseStateChanged;
        AppServices.UpdateChecked += OnUpdateChecked;
        AppServices.ToastRequested += OnToastRequested;
        AppServices.UpgradeRequested += () => Dispatcher.Invoke(() => ShowPage("license"));

        Loaded += MainWindow_Loaded;
        Closed += (_, _) =>
        {
            _toastTimer.Stop();
            _licenseTimer.Stop();
            try { AppServices.Db.Dispose(); } catch { /* ignore */ }
        };
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        WindowChrome.UseDarkTitleBar(this);
    }

    private void BuildNavigation()
    {
        foreach (var item in NavItems)
        {
            var button = new NavButton
            {
                Key = item.Key,
                Content = item.Title,
                Glyph = item.Glyph,
                Badge = item.ProOnly ? "Pro" : "",
                Margin = new Thickness(0, 2, 0, 2),
                Style = (Style)FindResource("NavButtonStyle")
            };
            button.Click += (_, _) => ShowPage(item.Key);
            NavPanel.Children.Add(button);
            _navButtons.Add((item, button));
        }
    }

    private async void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        ApplyLicenseState(AppServices.License.State);
        ElevateButton.Visibility = AppServices.IsElevated ? Visibility.Collapsed : Visibility.Visible;

        // Warm the pricing configuration in the background (remote values override the bundled ones).
        _ = AppServices.Pricing.RefreshAsync();
        _ = AppServices.CheckUpdatesAsync(manual: false);
        await Task.CompletedTask;
    }

    public void ShowPage(string key)
    {
        var entry = _navButtons.FirstOrDefault(b => b.Item.Key == key);
        if (entry.Item == null) return;

        Log.Info($"ShowPage({key})");
        _currentKey = key;
        foreach (var (item, button) in _navButtons)
        {
            button.IsActive = item.Key == key;
        }

        if (!_views.TryGetValue(key, out var view))
        {
            view = entry.Item.Factory();
            _views[key] = view;
        }
        ContentHost.Content = view;

        if (view is IPage page)
        {
            PageTitleText.Text = page.Title;
            PageSubtitleText.Text = page.Subtitle;
        }
        else
        {
            PageTitleText.Text = entry.Item.Title;
            PageSubtitleText.Text = entry.Item.Subtitle;
        }

        if (view is IRefreshable refreshable) refreshable.OnNavigated();
    }

    public void NavigateTo(string key) => ShowPage(key);

    // ------------------------------------------------------------------ license state

    private void OnLicenseStateChanged(LicenseState state) => Dispatcher.Invoke(() => ApplyLicenseState(state));

    private void ApplyLicenseState(LicenseState state)
    {
        if (state.IsPro)
        {
            EditionLabel.Text = state.Tier == LicenseTier.ProLifetime ? "Pro Lifetime" : "Pro Subscription";
            EditionLabel.Foreground = (System.Windows.Media.Brush)FindResource("ProBrush");
            SidebarPlanText.Text = state.StatusMessage;
            UpgradeButton.Content = "Manage license";
            foreach (var (item, button) in _navButtons)
            {
                if (item.ProOnly && item.Key != "license") button.Badge = "";
            }
        }
        else
        {
            EditionLabel.Text = "Free edition";
            EditionLabel.Foreground = (System.Windows.Media.Brush)FindResource("AccentBrush");
            SidebarPlanText.Text = state.ErrorCode is "expired" or "revoked" or "expired_grace" or "validation_required"
                ? state.StatusMessage
                : "Free edition: standard rules, Event Explorer and CSV export. Unlock Pro for advanced rules, correlation, monitoring and PDF reports.";
            UpgradeButton.Content = "Get LogHunter Pro";
            foreach (var (item, button) in _navButtons)
            {
                if (item.ProOnly && item.Key != "license") button.Badge = "Pro";
            }
        }
        DeviceStatusText.Text = $"Device {AppServices.License.DeviceId[..8]}… · v{AppInfo.Version}";
    }

    private void Upgrade_Click(object sender, RoutedEventArgs e) => ShowPage("license");

    private void CloseToast_Click(object sender, RoutedEventArgs e)
    {
        ToastBorder.Visibility = Visibility.Collapsed;
        _toastTimer.Stop();
    }

    private void OnToastRequested(string message, Severity severity)
    {
        Dispatcher.Invoke(() =>
        {
            ToastText.Text = message;
            ToastBorder.BorderBrush = severity switch
            {
                Severity.Critical or Severity.High => (System.Windows.Media.Brush)FindResource("DangerBrush"),
                Severity.Medium => (System.Windows.Media.Brush)FindResource("WarningBrush"),
                _ => (System.Windows.Media.Brush)FindResource("AccentBrush")
            };
            ToastBorder.Visibility = Visibility.Visible;
            _toastTimer.Stop();
            _toastTimer.Start();
        });
    }

    private void OnUpdateChecked(Core.Update.UpdateCheckResult result)
    {
        Dispatcher.Invoke(() =>
        {
            if (result.UpdateAvailable && result.Latest != null)
            {
                UpdateBannerText.Text = $"LogHunter {result.Latest.Version} is available";
                UpdateBanner.Visibility = Visibility.Visible;
            }
            else
            {
                UpdateBanner.Visibility = Visibility.Collapsed;
            }
        });
    }

    private void UpdateDownload_Click(object sender, RoutedEventArgs e)
    {
        var url = AppServices.LastUpdateCheck?.Latest?.DownloadUrl;
        if (!string.IsNullOrWhiteSpace(url)) AppServices.OpenUrl(url!);
    }

    private void Elevate_Click(object sender, RoutedEventArgs e)
    {
        AppServices.RestartAsAdministrator();
        Close();
    }

    private async void ValidateLicense_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrEmpty(AppServices.License.State.LicenseId))
        {
            ShowPage("license");
            AppServices.Toast("Enter your license key on the License page to activate LogHunter Pro.");
            return;
        }
        ValidateButton.IsEnabled = false;
        try
        {
            StatusText.Text = "Validating license…";
            var result = await AppServices.License.ValidateAsync();
            AppServices.Toast(result.Message, result.Ok ? Severity.Info : Severity.Medium);
        }
        finally
        {
            ValidateButton.IsEnabled = true;
            StatusText.Text = "Ready";
        }
    }

    public void SetStatus(string text) => Dispatcher.Invoke(() => StatusText.Text = text);

    public void SetBusy(bool busy, string? text = null)
    {
        Dispatcher.Invoke(() =>
        {
            ScanProgressBar.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
            ScanProgressBar.IsIndeterminate = busy;
            if (text != null) StatusText.Text = text;
            else if (!busy) StatusText.Text = "Ready";
        });
    }
}
