using System.Windows;
using System.Windows.Media;
using LogHunter.App.Converters;
using LogHunter.App.Services;
using LogHunter.Core.Models;

namespace LogHunter.App;

public partial class FindingDetailWindow : Window
{
    private readonly Finding _finding;
    private readonly bool _isPro;

    private FindingDetailWindow(Finding finding, bool isPro)
    {
        InitializeComponent();
        _finding = finding;
        _isPro = isPro;
        LoadFinding();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        Services.WindowChrome.UseDarkTitleBar(this);
    }

    public static void Show(Window? owner, Finding finding, bool isPro)
    {
        var window = new FindingDetailWindow(finding, isPro);
        if (owner != null && owner.IsLoaded) window.Owner = owner;
        window.ShowDialog();
    }

    private void LoadFinding()
    {
        var brush = SeverityBrushes.For(_finding.Severity);
        SeverityChip.Background = brush;
        SeverityText.Text = _finding.Severity.Label();
        MetaText.Text = $"{_finding.RuleId} · {_finding.Category} · {_finding.EventCount} event(s)" + (_finding.Kind == "correlation" ? " · correlation" : "");
        TitleText.Text = _finding.Title;

        var mitre = _finding.Mitre.Length > 0 ? $" · MITRE ATT&CK: {string.Join(", ", _finding.Mitre)}" : "";
        TimesText.Text = $"{_finding.FirstSeenLocal:yyyy-MM-dd HH:mm} → {_finding.LastSeenLocal:yyyy-MM-dd HH:mm} local time{mitre}";

        DescriptionText.Text = string.IsNullOrWhiteSpace(_finding.Description) ? "No description is available for this rule." : _finding.Description;
        RecommendationText.Text = string.IsNullOrWhiteSpace(_finding.Recommendation) ? "Review the evidence events and decide whether any action is needed." : _finding.Recommendation;

        EvidenceList.ItemsSource = _finding.Evidence;
        EvidenceTitle.Text = _finding.Evidence.Count > 0
            ? $"Evidence ({_finding.Evidence.Count} of {_finding.EventCount} events shown)"
            : "Evidence (events were not stored)";

        AckCheck.IsChecked = _finding.Acknowledged;

        if (_isPro)
        {
            LoadInvestigations();
        }
        else
        {
            InvestigationPanel.Visibility = Visibility.Collapsed;
        }
    }

    private void LoadInvestigations()
    {
        var investigations = AppServices.Db.GetInvestigations();
        var items = investigations.Select(i => new InvestigationOption(i.Id, $"{i.Title} ({i.Status})")).ToList();
        InvestigationCombo.ItemsSource = items;
        InvestigationCombo.DisplayMemberPath = nameof(InvestigationOption.Display);
        if (items.Count > 0) InvestigationCombo.SelectedIndex = 0;
        InvestigationHint.Text = _finding.InvestigationId != null
            ? "This finding is already linked to an investigation. Adding it again moves it to the selected one."
            : "Group related findings into an investigation to track your analysis.";
    }

    private sealed record InvestigationOption(string Id, string Display);

    private void Ack_Click(object sender, RoutedEventArgs e)
    {
        _finding.Acknowledged = AckCheck.IsChecked == true;
        AppServices.Db.SetFindingAcknowledged(_finding.Id, _finding.Acknowledged);
        AppServices.Toast(_finding.Acknowledged ? "Finding marked as acknowledged." : "Finding returned to the open list.");
    }

    private void NewInvestigation_Click(object sender, RoutedEventArgs e)
    {
        var title = PromptWindow.Ask(this, "New investigation", "Give the investigation a short title (for example the computer name or the account involved):", "Investigation " + DateTime.Now.ToString("yyyy-MM-dd"));
        if (string.IsNullOrWhiteSpace(title)) return;
        var inv = AppServices.Db.CreateInvestigation(title.Trim(), _finding.Severity);
        AppServices.Db.AddFindingToInvestigation(inv.Id, _finding.Id);
        _finding.InvestigationId = inv.Id;
        LoadInvestigations();
        AppServices.Toast($"Finding added to investigation '{inv.Title}'.");
    }

    private void AddToInvestigation_Click(object sender, RoutedEventArgs e)
    {
        if (InvestigationCombo.SelectedItem is not InvestigationOption option)
        {
            AppServices.Toast("Create an investigation first.", Severity.Medium);
            return;
        }
        AppServices.Db.AddFindingToInvestigation(option.Id, _finding.Id);
        _finding.InvestigationId = option.Id;
        InvestigationHint.Text = "Added to the investigation.";
        AppServices.Toast("Finding added to the investigation.");
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
