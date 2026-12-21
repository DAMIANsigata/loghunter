using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using LogHunter.App.Controls;
using LogHunter.App.Services;
using LogHunter.Core.Models;

namespace LogHunter.App.Views;

public partial class InvestigationsView : UserControl, IPage, IRefreshable
{
    public string Title => "Investigations";
    public string Subtitle => "Organise findings into cases with notes and status";

    private readonly ProGate _gate;
    private readonly ObservableCollection<InvestigationRow> _rows = new();
    private Investigation? _selected;

    public InvestigationsView()
    {
        InitializeComponent();
        _gate = new ProGate("Investigation management",
            "Group related findings into investigations, write notes and track a status (Open, In review, Closed) for each case. Investigations are stored locally and are never uploaded. This is a Pro feature.");
        _gate.Visibility = Visibility.Collapsed;
        RootGrid.Children.Add(_gate);
        InvestigationList.ItemsSource = _rows;
        AppServices.License.StateChanged += _ => Dispatcher.Invoke(OnNavigated);
    }

    public sealed class InvestigationRow
    {
        public string Id { get; init; } = "";
        public string Title { get; init; } = "";
        public string Status { get; init; } = "";
        public string SeverityLabel { get; init; } = "";
        public DateTime UpdatedLocal { get; init; }
    }

    public void OnNavigated()
    {
        var pro = AppServices.IsPro;
        _gate.Visibility = pro ? Visibility.Collapsed : Visibility.Visible;
        ContentRoot.Visibility = pro ? Visibility.Visible : Visibility.Collapsed;
        if (pro) LoadList();
    }

    private void LoadList(string? selectId = null)
    {
        var keep = selectId ?? _selected?.Id;
        _rows.Clear();
        foreach (var inv in AppServices.Db.GetInvestigations())
        {
            _rows.Add(new InvestigationRow { Id = inv.Id, Title = inv.Title, Status = inv.Status, SeverityLabel = inv.Severity.Label(), UpdatedLocal = inv.UpdatedUtc.ToLocalTime() });
        }
        if (keep != null)
        {
            var index = _rows.ToList().FindIndex(r => r.Id == keep);
            if (index >= 0)
            {
                InvestigationList.SelectedIndex = index;
                return;
            }
        }
        if (_rows.Count == 0) ShowDetail(null);
    }

    private void ShowDetail(Investigation? inv)
    {
        _selected = inv;
        if (inv == null)
        {
            EmptyPanel.Visibility = Visibility.Visible;
            DetailPanel.Visibility = Visibility.Collapsed;
            return;
        }
        EmptyPanel.Visibility = Visibility.Collapsed;
        DetailPanel.Visibility = Visibility.Visible;
        TitleBox.Text = inv.Title;
        StatusCombo.SelectedIndex = StatusCombo.Items.OfType<ComboBoxItem>().ToList().FindIndex(i => string.Equals(i.Content?.ToString(), inv.Status, StringComparison.OrdinalIgnoreCase));
        if (StatusCombo.SelectedIndex < 0) StatusCombo.SelectedIndex = 0;
        SeverityCombo.SelectedIndex = SeverityCombo.Items.OfType<ComboBoxItem>().ToList().FindIndex(i => i.Tag?.ToString() == ((int)inv.Severity).ToString());
        if (SeverityCombo.SelectedIndex < 0) SeverityCombo.SelectedIndex = 2;
        NotesBox.Text = inv.Notes;
        UpdatedText.Text = $"Updated {inv.UpdatedUtc.ToLocalTime():yyyy-MM-dd HH:mm} · {inv.Id}";

        var linked = AppServices.Db.GetInvestigationFindings(inv.Id);
        LinkedGrid.ItemsSource = linked;
        FindingsTitle.Text = $"Linked findings ({linked.Count})";
        NoFindingsText.Visibility = linked.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void InvestigationList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (InvestigationList.SelectedItem is InvestigationRow row)
        {
            var inv = AppServices.Db.GetInvestigations().FirstOrDefault(i => i.Id == row.Id);
            ShowDetail(inv);
        }
    }

    private void New_Click(object sender, RoutedEventArgs e)
    {
        var title = PromptWindow.Ask(UiHelpers.Owner, "New investigation", "Title (for example a computer name, an account or a short description):", "Investigation " + DateTime.Now.ToString("yyyy-MM-dd HH:mm"));
        if (string.IsNullOrWhiteSpace(title)) return;
        var inv = AppServices.Db.CreateInvestigation(title.Trim(), Severity.Medium);
        LoadList(inv.Id);
        AppServices.Toast("Investigation created. Add findings from the Findings page.");
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if (_selected == null) return;
        if (string.IsNullOrWhiteSpace(TitleBox.Text))
        {
            AppServices.Toast("The investigation needs a title.", Severity.Medium);
            return;
        }
        _selected.Title = TitleBox.Text.Trim();
        _selected.Status = (StatusCombo.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "Open";
        var sev = (SeverityCombo.SelectedItem as ComboBoxItem)?.Tag?.ToString();
        if (int.TryParse(sev, out var s)) _selected.Severity = (Severity)s;
        _selected.Notes = NotesBox.Text;
        AppServices.Db.UpdateInvestigation(_selected);
        LoadList(_selected.Id);
        ShowDetail(_selected);
        AppServices.Toast("Investigation saved.");
    }

    private void Delete_Click(object sender, RoutedEventArgs e)
    {
        if (_selected == null) return;
        if (!UiHelpers.Confirm($"Delete the investigation '{_selected.Title}'?\n\nThe linked findings are kept; they simply lose their link to this investigation.")) return;
        AppServices.Db.DeleteInvestigation(_selected.Id);
        _selected = null;
        ShowDetail(null);
        LoadList();
        AppServices.Toast("Investigation deleted.");
    }

    private void RemoveFinding_Click(object sender, RoutedEventArgs e)
    {
        if (_selected == null || LinkedGrid.SelectedItem is not Finding finding) return;
        AppServices.Db.RemoveFindingFromInvestigation(finding.Id);
        ShowDetail(_selected);
        AppServices.Toast("Finding removed from the investigation.");
    }

    private void LinkedGrid_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (LinkedGrid.SelectedItem is Finding finding)
        {
            FindingDetailWindow.Show(UiHelpers.Owner, finding, AppServices.IsPro);
            if (_selected != null) ShowDetail(_selected);
        }
    }
}
