using LogHunter.App.Controls;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using LogHunter.App.Services;
using LogHunter.Core.Export;
using LogHunter.Core.Models;

namespace LogHunter.App.Views;

public partial class FindingsView : UserControl, IPage, IRefreshable
{
    public string Title => "Findings";
    public string Subtitle => "Detection results with context and next steps";

    private List<Finding> _current = new();
    private bool _ready;

    public FindingsView()
    {
        InitializeComponent();
        _ready = true;
        AppServices.License.StateChanged += _ => Dispatcher.Invoke(Refresh);
    }

    public void OnNavigated() => Refresh();

    private void Refresh()
    {
        var isPro = AppServices.IsPro;
        var minSeverity = SeverityCombo.SelectedItem is ComboBoxItem item && int.TryParse(item.Tag?.ToString(), out var sev) && sev >= 0
            ? (Severity?)sev
            : null;

        var findings = AppServices.Db.QueryFindings(new FindingQuery
        {
            MinSeverity = minSeverity,
            Text = string.IsNullOrWhiteSpace(SearchBox.Text) ? null : SearchBox.Text.Trim(),
            IncludeAcknowledged = OpenOnlyCheck.IsChecked != true,
            Limit = 2000
        }).Where(f => DashboardView.IsVisibleForEdition(f, isPro)).ToList();

        _current = findings;
        FindingsGrid.ItemsSource = findings;
        CountText.Text = findings.Count == 1 ? "1 finding" : $"{findings.Count} findings";
        ProHint.Visibility = isPro ? Visibility.Collapsed : Visibility.Visible;
        HintText.Text = findings.Count == 0
            ? "No findings match the current filter. Run a scan from the Dashboard, or clear the filters."
            : "Double-click a finding to see its explanation, suggested next step and the events that matched.";
    }

    private void Filter_Changed(object sender, RoutedEventArgs e) => Refresh();

    private void Severity_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_ready) Refresh();
    }

    private void SearchBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) Refresh();
    }

    private void FindingsGrid_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (FindingsGrid.SelectedItem is Finding finding)
        {
            FindingDetailWindow.Show(UiHelpers.Owner, finding, AppServices.IsPro);
            Refresh();
        }
    }

    private void FindingsGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (FindingsGrid.SelectedItem is Finding f)
        {
            HintText.Text = $"{f.RuleId} · {f.Category} · {f.EventCount} event(s) · double-click for the full explanation and evidence.";
        }
    }

    private void ExportCsv_Click(object sender, RoutedEventArgs e)
    {
        if (_current.Count == 0)
        {
            AppServices.Toast("There are no findings to export.");
            return;
        }
        var path = UiHelpers.SaveFile("Export findings as CSV", "CSV files (*.csv)|*.csv", $"LogHunter-Findings-{DateTime.Now:yyyyMMdd-HHmm}.csv");
        if (path == null) return;
        try
        {
            CsvExporter.WriteFile(path, CsvExporter.FindingsToCsv(_current));
            AppServices.Toast($"Exported {_current.Count} findings to {Path.GetFileName(path)}.");
        }
        catch (Exception ex)
        {
            UiHelpers.Error("The CSV file could not be written: " + ex.Message);
        }
    }

    private void OpenLicense_Click(object sender, RoutedEventArgs e) => (Application.Current.MainWindow as MainWindow)?.ShowPage("license");
}
