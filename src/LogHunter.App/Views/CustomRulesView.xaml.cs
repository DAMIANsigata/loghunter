using System.Windows;
using System.Windows.Controls;
using LogHunter.App.Controls;
using LogHunter.App.Services;
using LogHunter.Core;
using LogHunter.Core.Detection;
using LogHunter.Core.Models;

namespace LogHunter.App.Views;

public partial class CustomRulesView : UserControl, IPage, IRefreshable
{
    public string Title => "Custom rules";
    public string Subtitle => "Write your own detections for your environment";

    private readonly ProGate _gate;
    private List<Rule> _rules = new();
    private Rule? _editing;

    public CustomRulesView()
    {
        InitializeComponent();
        _gate = new ProGate("Custom rules",
            "Custom rules let you describe what matters in your own environment: choose the channel and event IDs, add a message or property pattern, and optionally require several matches inside a time window. Your rules run on every scan and monitoring check. This is a Pro feature.");
        _gate.Visibility = Visibility.Collapsed;
        RootGrid.Children.Add(_gate);
        AppServices.License.StateChanged += _ => Dispatcher.Invoke(OnNavigated);
    }

    public sealed class RuleRow
    {
        public string Id { get; init; } = "";
        public string Name { get; init; } = "";
        public string SeverityLabel { get; init; } = "";
        public string Events { get; init; } = "";
    }

    public void OnNavigated()
    {
        var pro = AppServices.IsPro;
        _gate.Visibility = pro ? Visibility.Collapsed : Visibility.Visible;
        ContentRoot.Visibility = pro ? Visibility.Visible : Visibility.Collapsed;
        if (!pro) return;
        LoadRules();
    }

    private void LoadRules(string? selectId = null)
    {
        _rules = AppServices.CustomRules.Load();
        RulesList.ItemsSource = _rules.Select(r => new RuleRow
        {
            Id = r.Id,
            Name = r.Name,
            SeverityLabel = r.Severity.Label(),
            Events = r.EventIds.Length > 0 ? string.Join(", ", r.EventIds) : "any"
        }).ToList();
        if (selectId != null)
        {
            var match = _rules.FirstOrDefault(r => r.Id == selectId);
            if (match != null)
            {
                RulesList.SelectedItem = RulesList.Items.OfType<RuleRow>().FirstOrDefault(r => r.Id == selectId);
                LoadEditor(match);
                return;
            }
        }
        if (_editing == null) LoadEditor(null);
    }

    private void LoadEditor(Rule? rule)
    {
        _editing = rule;
        ValidationText.Text = "";
        TestText.Text = "";
        if (rule == null)
        {
            NameBox.Text = "";
            DescriptionBox.Text = "";
            ChannelsBox.Text = "Security";
            EventIdsBox.Text = "";
            RegexBox.Text = "";
            PropIndexBox.Text = "";
            PropRegexBox.Text = "";
            ThresholdBox.Text = "1";
            WindowBox.Text = "0";
            GroupIndexBox.Text = "";
            RecommendationBox.Text = "";
            EnabledCheck.IsChecked = true;
            return;
        }
        NameBox.Text = rule.Name;
        DescriptionBox.Text = rule.Description;
        ChannelsBox.Text = string.Join(", ", rule.Channels);
        EventIdsBox.Text = string.Join(", ", rule.EventIds);
        RegexBox.Text = rule.MessageRegex ?? "";
        var cond = rule.PropertyConditions?.FirstOrDefault();
        PropIndexBox.Text = cond?.Index.ToString() ?? "";
        PropRegexBox.Text = cond?.Regex ?? "";
        ThresholdBox.Text = (rule.Aggregation?.Threshold ?? 1).ToString();
        WindowBox.Text = (rule.Aggregation?.WindowMinutes ?? 0).ToString();
        GroupIndexBox.Text = rule.Aggregation?.GroupByProperty?.ToString() ?? "";
        RecommendationBox.Text = rule.Recommendation;
        EnabledCheck.IsChecked = rule.Enabled;
        var sev = ((int)rule.Severity).ToString();
        foreach (var item in SeverityCombo.Items.OfType<ComboBoxItem>())
        {
            if (item.Tag?.ToString() == sev) item.IsSelected = true;
        }
    }

    private Rule BuildRuleFromForm()
    {
        var rule = _editing != null ? Clone(_editing) : CustomRuleStore.CreateNew();
        rule.Name = NameBox.Text.Trim();
        rule.Description = DescriptionBox.Text.Trim();
        rule.Category = "Custom";
        rule.Channels = ChannelsBox.Text.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(c => c.Trim()).ToArray();
        var ids = new List<int>();
        foreach (var part in EventIdsBox.Text.Split(new[] { ',', ' ', ';' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (int.TryParse(part, out var id)) ids.Add(id);
            else ValidationText.Text = $"'{part}' is not a valid event ID. ";
        }
        rule.EventIds = ids.ToArray();
        rule.MessageRegex = string.IsNullOrWhiteSpace(RegexBox.Text) ? null : RegexBox.Text.Trim();
        rule.Recommendation = RecommendationBox.Text.Trim();
        rule.Enabled = EnabledCheck.IsChecked == true;
        rule.Edition = "Pro";
        rule.Source = "custom";

        if (int.TryParse(PropIndexBox.Text.Trim(), out var propIndex) && propIndex >= 0)
        {
            rule.PropertyConditions = new[] { new PropertyCondition { Index = propIndex, Regex = string.IsNullOrWhiteSpace(PropRegexBox.Text) ? null : PropRegexBox.Text.Trim() } };
        }
        else
        {
            rule.PropertyConditions = null;
        }

        var threshold = int.TryParse(ThresholdBox.Text.Trim(), out var t) && t > 0 ? t : 1;
        var window = int.TryParse(WindowBox.Text.Trim(), out var w) && w > 0 ? w : 0;
        int? groupIndex = int.TryParse(GroupIndexBox.Text.Trim(), out var g) && g >= 0 ? g : null;
        if (threshold > 1 || groupIndex.HasValue)
        {
            rule.Aggregation = new Aggregation { Threshold = threshold, WindowMinutes = window, GroupByProperty = groupIndex };
        }
        else
        {
            rule.Aggregation = null;
        }

        if (SeverityCombo.SelectedItem is ComboBoxItem sevItem && int.TryParse(sevItem.Tag?.ToString(), out var sev)) rule.Severity = (Severity)sev;
        return rule;
    }

    private static Rule Clone(Rule r) => new()
    {
        Id = r.Id, Name = r.Name, Description = r.Description, Severity = r.Severity, Category = r.Category, Edition = r.Edition,
        Channels = r.Channels.ToArray(), EventIds = r.EventIds.ToArray(), MessageRegex = r.MessageRegex,
        PropertyConditions = r.PropertyConditions?.Select(c => new PropertyCondition { Index = c.Index, Regex = c.Regex, ValueEquals = c.ValueEquals, NotEquals = c.NotEquals }).ToArray(),
        Predicates = r.Predicates?.ToArray(), Aggregation = r.Aggregation == null ? null : new Aggregation { Threshold = r.Aggregation.Threshold, WindowMinutes = r.Aggregation.WindowMinutes, GroupByProperty = r.Aggregation.GroupByProperty },
        Mitre = r.Mitre.ToArray(), Recommendation = r.Recommendation, TitleTemplate = r.TitleTemplate, Tags = r.Tags.ToArray(), Enabled = r.Enabled, Source = r.Source
    };

    private void RulesList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (RulesList.SelectedItem is RuleRow row)
        {
            var rule = _rules.FirstOrDefault(r => r.Id == row.Id);
            if (rule != null) LoadEditor(rule);
        }
    }

    private void New_Click(object sender, RoutedEventArgs e)
    {
        RulesList.SelectedItem = null;
        LoadEditor(null);
        NameBox.Focus();
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        ValidationText.Foreground = (System.Windows.Media.Brush)FindResource("DangerBrush");
        var rule = BuildRuleFromForm();
        var errors = CustomRuleStore.Validate(rule);
        if (errors.Count > 0)
        {
            ValidationText.Text = string.Join(" ", errors);
            return;
        }
        ValidationText.Foreground = (System.Windows.Media.Brush)FindResource("SuccessBrush");
        ValidationText.Text = "Rule saved. It will be evaluated on the next scan or monitoring check.";

        var all = _rules.Where(r => !string.Equals(r.Id, rule.Id, StringComparison.OrdinalIgnoreCase)).ToList();
        all.Add(rule);
        AppServices.CustomRules.Save(all);
        _editing = rule;
        LoadRules(rule.Id);
        AppServices.Toast($"Custom rule '{rule.Name}' saved.");
    }

    private void Delete_Click(object sender, RoutedEventArgs e)
    {
        if (_editing == null)
        {
            AppServices.Toast("Select a custom rule to delete.");
            return;
        }
        if (!UiHelpers.Confirm($"Delete the custom rule '{_editing.Name}'?")) return;
        var all = _rules.Where(r => !string.Equals(r.Id, _editing.Id, StringComparison.OrdinalIgnoreCase)).ToList();
        AppServices.CustomRules.Save(all);
        _editing = null;
        RulesList.SelectedItem = null;
        LoadRules();
        LoadEditor(null);
        AppServices.Toast("Custom rule deleted.");
    }

    private void Test_Click(object sender, RoutedEventArgs e)
    {
        ValidationText.Text = "";
        var rule = BuildRuleFromForm();
        var errors = CustomRuleStore.Validate(rule);
        if (errors.Count > 0)
        {
            ValidationText.Text = string.Join(" ", errors);
            return;
        }
        try
        {
            var events = AppServices.Db.QueryEvents(new EventQuery { Limit = 2000 });
            if (events.Count == 0)
            {
                TestText.Text = "No stored events to test against. Run a scan first.";
                return;
            }
            var engine = new RuleEngine(new[] { rule });
            var findings = engine.Evaluate(events, includePro: true, "custom-test", DateTime.UtcNow);
            var matchedEvents = findings.Sum(f => f.EventCount);
            TestText.Text = findings.Count == 0
                ? $"No matches in the last {events.Count:N0} stored events."
                : $"{findings.Count} finding(s) from {matchedEvents} matching event(s) in the last {events.Count:N0} stored events.";
        }
        catch (Exception ex)
        {
            TestText.Text = "Test failed: " + ex.Message;
        }
    }
}
