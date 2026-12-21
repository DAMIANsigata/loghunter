using LogHunter.App.Controls;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using LogHunter.App.Services;
using LogHunter.Core.Export;
using LogHunter.Core.Models;

namespace LogHunter.App.Views;

public partial class EventExplorerView : UserControl, IPage, IRefreshable
{
    public string Title => "Event Explorer";
    public string Subtitle => "Browse the events collected by your scans";

    private List<LogEvent> _current = new();
    private bool _ready;

    public EventExplorerView()
    {
        InitializeComponent();
        _ready = true;
    }

    public void OnNavigated()
    {
        LoadChannels();
        Refresh();
    }

    private bool _loadingChannels;

    private void LoadChannels()
    {
        _loadingChannels = true;
        try
        {
            var selected = (ChannelCombo.SelectedItem as ComboBoxItem)?.Content?.ToString();
            var channels = new List<string> { "All channels" };
            foreach (var c in AppServices.Db.GetEventChannels()) if (!channels.Contains(c)) channels.Add(c);

            ChannelCombo.Items.Clear();
            foreach (var c in channels) ChannelCombo.Items.Add(new ComboBoxItem { Content = c });
            var index = selected != null ? channels.IndexOf(selected) : 0;
            ChannelCombo.SelectedIndex = index >= 0 ? index : 0;
        }
        finally
        {
            _loadingChannels = false;
        }
    }

    private EventQuery BuildQuery()
    {
        var channel = (ChannelCombo.SelectedItem as ComboBoxItem)?.Content?.ToString();
        var level = LevelCombo.SelectedItem is ComboBoxItem li && int.TryParse(li.Tag?.ToString(), out var lv) && lv >= 0 ? (int?)lv : null;
        int? eventId = int.TryParse(EventIdBox.Text.Trim(), out var id) && id > 0 ? id : null;
        return new EventQuery
        {
            Channel = channel == null || channel == "All channels" ? null : channel,
            EventId = eventId,
            MinSeverityLevel = level,
            Text = string.IsNullOrWhiteSpace(SearchBox.Text) ? null : SearchBox.Text.Trim(),
            Limit = 1000
        };
    }

    private void Refresh()
    {
        var query = BuildQuery();
        _current = AppServices.Db.QueryEvents(query);
        EventsGrid.ItemsSource = _current;
        var total = AppServices.Db.CountEvents(query);
        CountText.Text = total > _current.Count ? $"showing {_current.Count:N0} of {total:N0}" : $"{_current.Count:N0} events";
        if (_current.Count == 0)
        {
            HintText.Text = AppServices.Db.GetStats().TotalEvents == 0
                ? "No events have been stored yet. Run a scan from the Dashboard first."
                : "No events match the current filter.";
        }
        else
        {
            HintText.Text = "Select an event to see its full message, properties and raw XML.";
        }
        DetailsBox.Text = "";
        DetailsTitleText.Text = "Event details";
        DetailsMetaText.Text = "";
    }

    private void Filter_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_ready && !_loadingChannels) Refresh();
    }

    private void SearchBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) Refresh();
    }

    private void Search_Click(object sender, RoutedEventArgs e) => Refresh();

    private void EventsGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (EventsGrid.SelectedItem is not LogEvent ev) return;
        DetailsTitleText.Text = $"Event {ev.EventId} · {ev.Provider}";
        DetailsMetaText.Text = $"{ev.TimeCreatedLocal:yyyy-MM-dd HH:mm:ss} · {ev.Channel} · record {ev.RecordId} · {ev.Computer}";

        var sb = new StringBuilder();
        if (!string.IsNullOrWhiteSpace(ev.Message)) sb.AppendLine(ev.Message.Trim());
        if (ev.Properties.Count > 0)
        {
            sb.AppendLine();
            sb.AppendLine("Properties (in event data order):");
            for (var i = 0; i < ev.Properties.Count; i++)
            {
                sb.AppendLine($"  [{i}] {ev.Properties[i]}");
            }
        }
        if (!string.IsNullOrWhiteSpace(ev.RawXml))
        {
            sb.AppendLine();
            sb.AppendLine("Raw XML:");
            sb.AppendLine(ev.RawXml);
        }
        DetailsBox.Text = sb.ToString();
    }

    private void ExportCsv_Click(object sender, RoutedEventArgs e)
    {
        if (_current.Count == 0)
        {
            AppServices.Toast("There are no events to export.");
            return;
        }
        var path = UiHelpers.SaveFile("Export events as CSV", "CSV files (*.csv)|*.csv", $"LogHunter-Events-{DateTime.Now:yyyyMMdd-HHmm}.csv");
        if (path == null) return;
        try
        {
            CsvExporter.WriteFile(path, CsvExporter.EventsToCsv(_current));
            AppServices.Toast($"Exported {_current.Count:N0} events to {Path.GetFileName(path)}.");
        }
        catch (Exception ex)
        {
            UiHelpers.Error("The CSV file could not be written: " + ex.Message);
        }
    }
}
