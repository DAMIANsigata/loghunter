using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using LogHunter.App.Controls;
using LogHunter.App.Converters;
using LogHunter.App.Services;
using LogHunter.Core.Models;

namespace LogHunter.App.Views;

public partial class CorrelationView : UserControl, IPage, IRefreshable
{
    public string Title => "Correlation";
    public string Subtitle => "Multi-event patterns across logon, service, audit and Defender events";

    private readonly ProGate _gate;

    public CorrelationView()
    {
        InitializeComponent();
        _gate = new ProGate("Advanced event correlation",
            "Correlation rules look for ordered sequences of events — for example five failed logons followed by a successful one, a new account that is immediately added to a group, or an audit log cleared right before a service is installed. This is a Pro feature.");
        _gate.Visibility = Visibility.Collapsed;
        RootGrid.Children.Add(_gate);
        AppServices.License.StateChanged += _ => Dispatcher.Invoke(ApplyGate);
    }

    public sealed class CorrelationRuleRow
    {
        public string Name { get; set; } = "";
        public string Description { get; set; } = "";
        public string Severity { get; set; } = "";
        public Brush Brush { get; set; } = Brushes.Gray;
    }

    public void OnNavigated()
    {
        ApplyGate();
        if (!AppServices.IsPro) return;

        var findings = AppServices.Db.QueryFindings(new FindingQuery { Limit = 1000 })
            .Where(f => string.Equals(f.Kind, "correlation", StringComparison.OrdinalIgnoreCase))
            .ToList();
        CorrelationGrid.ItemsSource = findings;
        EmptyHint.Visibility = findings.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

        RulesList.ItemsSource = AppServices.Catalog.CorrelationRules.Select(r => new CorrelationRuleRow
        {
            Name = r.Name,
            Description = r.Description,
            Severity = r.Severity.Label(),
            Brush = SeverityBrushes.For(r.Severity)
        }).ToList();
    }

    private void ApplyGate()
    {
        var pro = AppServices.IsPro;
        _gate.Visibility = pro ? Visibility.Collapsed : Visibility.Visible;
        ContentRoot.Visibility = pro ? Visibility.Visible : Visibility.Collapsed;
        if (!pro) return;
        var findings = AppServices.Db.QueryFindings(new FindingQuery { Limit = 1000 })
            .Where(f => string.Equals(f.Kind, "correlation", StringComparison.OrdinalIgnoreCase))
            .ToList();
        CorrelationGrid.ItemsSource = findings;
        EmptyHint.Visibility = findings.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void Grid_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (CorrelationGrid.SelectedItem is Finding finding)
        {
            FindingDetailWindow.Show(UiHelpers.Owner, finding, AppServices.IsPro);
            OnNavigated();
        }
    }
}
