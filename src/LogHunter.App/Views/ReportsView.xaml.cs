using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using LogHunter.App.Controls;
using LogHunter.App.Services;
using LogHunter.Core;
using LogHunter.Core.Export;
using LogHunter.Core.Models;
using LogHunter.Core.Reporting;

namespace LogHunter.App.Views;

public partial class ReportsView : UserControl, IPage, IRefreshable
{
    public string Title => "Reports";
    public string Subtitle => "Generate a PDF report or export data as CSV";

    private readonly ProGate _gate;

    public ReportsView()
    {
        InitializeComponent();
        _gate = new ProGate("PDF reporting",
            "Generate a professional PDF report of your analysis: severity summary, attention score, most frequent rules and finding details with recommended next steps. This is a Pro feature. CSV export stays available in the Free edition.");
        _gate.Visibility = Visibility.Collapsed;
        RootGrid.Children.Add(_gate);
        AppServices.License.StateChanged += _ => Dispatcher.Invoke(OnNavigated);
    }

    private sealed record ReportFile(string Path, string Name, string Info);

    public void OnNavigated()
    {
        var pro = AppServices.IsPro;
        _gate.Visibility = pro ? Visibility.Collapsed : Visibility.Visible;
        ContentRoot.Visibility = pro ? Visibility.Visible : Visibility.Collapsed;
        ExportHint.Text = $"Events currently stored: {AppServices.Db.GetStats().TotalEvents:N0}. CSV export works in every edition.";
        LoadReportFiles();
    }

    private void LoadReportFiles()
    {
        var files = new List<ReportFile>();
        try
        {
            if (Directory.Exists(AppPaths.ReportsDirectory))
            {
                foreach (var file in new DirectoryInfo(AppPaths.ReportsDirectory).GetFiles("*.pdf").OrderByDescending(f => f.LastWriteTimeUtc).Take(20))
                {
                    files.Add(new ReportFile(file.FullName, file.Name, $"{file.LastWriteTime:yyyy-MM-dd HH:mm} · {file.Length / 1024.0:0.0} KB"));
                }
            }
        }
        catch (Exception ex)
        {
            Log.Warn("Could not list reports: " + ex.Message);
        }
        ReportsList.ItemsSource = files;
    }

    private async void Generate_Click(object sender, RoutedEventArgs e)
    {
        if (!AppServices.IsPro)
        {
            AppServices.RequestUpgrade();
            return;
        }
        GenerateButton.IsEnabled = false;
        ReportResultText.Text = "Building the report…";
        try
        {
            var limit = 25;
            if (LimitCombo.SelectedItem is ComboBoxItem item && int.TryParse(item.Tag?.ToString(), out var parsed)) limit = parsed;
            var includeAck = IncludeAckCheck.IsChecked == true;
            var state = AppServices.License.State;
            var lastScan = AppServices.Db.GetLastScan();

            var findings = DashboardView.VisibleFindings(true)
                .Where(f => includeAck || !f.Acknowledged)
                .OrderByDescending(f => f.Severity).ThenByDescending(f => f.LastSeenUtc)
                .ToList();
            if (findings.Count == 0)
            {
                ReportResultText.Text = "There are no findings to report yet. Run a scan first.";
                return;
            }

            var model = new ReportModel
            {
                Pro = true,
                Edition = state.Tier == Core.Licensing.LicenseTier.ProLifetime ? "Pro Lifetime" : state.Tier == Core.Licensing.LicenseTier.ProSubscription ? "Pro Subscription" : "Pro",
                ProductVersion = AppInfo.Version,
                ComputerName = Environment.MachineName,
                GeneratedUtc = DateTime.UtcNow,
                FromUtc = lastScan?.StartedUtc ?? DateTime.UtcNow.AddDays(-1),
                ToUtc = lastScan?.CompletedUtc ?? DateTime.UtcNow,
                Stats = AppServices.Db.GetStats(),
                Findings = findings,
                RulesEvaluated = AppServices.Scans.RuleCount(true),
                LicensedTo = state.Email,
                MaxFindingsInReport = Math.Min(limit, 200)
            };

            var bytes = await Task.Run(() => ReportRenderer.BuildPdf(model));
            Directory.CreateDirectory(AppPaths.ReportsDirectory);
            var path = Path.Combine(AppPaths.ReportsDirectory, $"LogHunter-Report-{DateTime.Now:yyyyMMdd-HHmmss}.pdf");
            await File.WriteAllBytesAsync(path, bytes);
            ReportResultText.Text = $"Report saved: {path}";
            LoadReportFiles();
            AppServices.Toast($"PDF report generated ({bytes.Length / 1024:N0} KB).");
        }
        catch (Exception ex)
        {
            Log.Error("PDF report failed", ex);
            ReportResultText.Text = "The report could not be generated: " + ex.Message;
        }
        finally
        {
            GenerateButton.IsEnabled = true;
        }
    }

    private void ReportsList_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (ReportsList.SelectedItem is ReportFile file)
        {
            AppServices.OpenUrl(file.Path);
        }
    }

    private void OpenFolder_Click(object sender, RoutedEventArgs e)
    {
        Directory.CreateDirectory(AppPaths.ReportsDirectory);
        UiHelpers.RevealInExplorer(AppPaths.ReportsDirectory);
    }

    private void ExportFindings_Click(object sender, RoutedEventArgs e)
    {
        var findings = AppServices.Db.QueryFindings(new FindingQuery { Limit = 5000 });
        if (findings.Count == 0)
        {
            AppServices.Toast("There are no findings to export yet.");
            return;
        }
        var path = UiHelpers.SaveFile("Export findings as CSV", "CSV files (*.csv)|*.csv", $"LogHunter-Findings-{DateTime.Now:yyyyMMdd-HHmm}.csv");
        if (path == null) return;
        try
        {
            CsvExporter.WriteFile(path, CsvExporter.FindingsToCsv(findings));
            AppServices.Toast($"Exported {findings.Count:N0} findings.");
        }
        catch (Exception ex)
        {
            UiHelpers.Error("The CSV file could not be written: " + ex.Message);
        }
    }

    private void ExportEvents_Click(object sender, RoutedEventArgs e)
    {
        var events = AppServices.Db.QueryEvents(new EventQuery { Limit = 20000 });
        if (events.Count == 0)
        {
            AppServices.Toast("There are no stored events to export yet.");
            return;
        }
        var path = UiHelpers.SaveFile("Export events as CSV", "CSV files (*.csv)|*.csv", $"LogHunter-Events-{DateTime.Now:yyyyMMdd-HHmm}.csv");
        if (path == null) return;
        try
        {
            CsvExporter.WriteFile(path, CsvExporter.EventsToCsv(events));
            AppServices.Toast($"Exported {events.Count:N0} events.");
        }
        catch (Exception ex)
        {
            UiHelpers.Error("The CSV file could not be written: " + ex.Message);
        }
    }
}
