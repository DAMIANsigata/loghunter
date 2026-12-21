using System.Globalization;
using LogHunter.Core.Models;

namespace LogHunter.Core.Reporting;

public sealed class ReportModel
{
    public bool Pro { get; set; }
    public string Edition { get; set; } = "Free";
    public string ProductVersion { get; set; } = AppInfo.Version;
    public string ComputerName { get; set; } = Environment.MachineName;
    public DateTime GeneratedUtc { get; set; } = DateTime.UtcNow;
    public DateTime FromUtc { get; set; }
    public DateTime ToUtc { get; set; }
    public DashboardStats Stats { get; set; } = new();
    public IReadOnlyList<Finding> Findings { get; set; } = Array.Empty<Finding>();
    public int RulesEvaluated { get; set; }
    public string? LicensedTo { get; set; }
    public int MaxFindingsInReport { get; set; } = 40;
}

/// <summary>Renders the LogHunter PDF analysis report.</summary>
public static class ReportRenderer
{
    private const float Margin = 44f;
    private const float FooterHeight = 30f;

    private static PdfColor SevColor(Severity s) => s switch
    {
        Severity.Critical => PdfColor.Critical,
        Severity.High => PdfColor.High,
        Severity.Medium => PdfColor.Medium,
        Severity.Low => PdfColor.Low,
        _ => PdfColor.Info
    };

    public static byte[] BuildPdf(ReportModel model)
    {
        var doc = new SimplePdfDocument();
        var w = doc.PageWidth;
        var h = doc.PageHeight;
        var contentWidth = w - Margin * 2;
        var y = 0f;

        // ---------------------------------------------------------------- cover page
        doc.AddPage();
        var pw = doc.Writer;
        pw.FillRect(0, 0, w, 210, PdfColor.Navy);
        pw.FillRect(0, 210, w, 4, PdfColor.Accent);
        pw.Text("LogHunter", Margin, 58, 34, PdfColor.White, bold: true);
        pw.Text("Windows event log analysis report", Margin, 108, 15, PdfColor.Accent);
        pw.Text($"Version {model.ProductVersion}  ·  {model.Edition} edition  ·  Created by Damian Gherman", Margin, 140, 10, PdfColor.LightSlate);
        pw.TextRight("Security analysis", w - Margin, 58, 11, PdfColor.LightSlate);

        y = 250;
        pw.Text("Report details", Margin, y, 13, PdfColor.Black, bold: true);
        y += 24;
        void Row(string label, string value)
        {
            pw.Text(label, Margin, y, 9.5f, PdfColor.Slate);
            pw.Text(value, Margin + 140, y, 9.5f, PdfColor.Black, bold: true);
            y += 19;
        }
        Row("Generated", model.GeneratedUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + " local time");
        Row("Analysis period", $"{model.FromUtc.ToLocalTime():yyyy-MM-dd HH:mm} to {model.ToUtc.ToLocalTime():yyyy-MM-dd HH:mm}");
        Row("Computer", model.ComputerName);
        Row("Edition", model.Edition + (model.Pro ? " (Pro)" : ""));
        Row("Licensed to", string.IsNullOrWhiteSpace(model.LicensedTo) ? "—" : model.LicensedTo!);
        Row("Rules evaluated", model.RulesEvaluated.ToString(CultureInfo.InvariantCulture));
        Row("Events analysed", model.Stats.TotalEvents.ToString("N0", CultureInfo.InvariantCulture));

        // Severity tiles
        y += 16;
        var tileW = (contentWidth - 3 * 10f) / 4f;
        var tiles = new[] { (Severity.Critical, model.Findings.Count(f => f.Severity == Severity.Critical)), (Severity.High, model.Findings.Count(f => f.Severity == Severity.High)), (Severity.Medium, model.Findings.Count(f => f.Severity == Severity.Medium)), (Severity.Low, model.Findings.Count(f => f.Severity == Severity.Low)) };
        for (var i = 0; i < tiles.Length; i++)
        {
            var x = Margin + i * (tileW + 10f);
            pw.FillRect(x, y, tileW, 62, PdfColor.Panel);
            pw.FillRect(x, y, 4, 62, SevColor(tiles[i].Item1));
            pw.Text(tiles[i].Item2.ToString(CultureInfo.InvariantCulture), x + 14, y + 10, 22, SevColor(tiles[i].Item1), bold: true);
            pw.Text(tiles[i].Item1.Label(), x + 14, y + 40, 9, PdfColor.Slate);
        }
        y += 84;

        // Health score panel
        pw.FillRect(Margin, y, contentWidth, 58, PdfColor.Panel);
        pw.Text("Attention score", Margin + 14, y + 12, 10, PdfColor.Slate);
        pw.Text($"{model.Stats.HealthScore} / 100", Margin + 14, y + 26, 18, model.Stats.HealthScore >= 70 ? PdfColor.Green : (model.Stats.HealthScore >= 40 ? PdfColor.Medium : PdfColor.Critical), bold: true);
        pw.Text("Higher is calmer. The score subtracts weights for every finding that still needs review.", Margin + 170, y + 22, 8.5f, PdfColor.Slate);

        pw.Text("This report is produced by heuristic rules on Windows event logs. Findings are indicators that deserve a look, not proof of compromise.", Margin, h - 96, 8.5f, PdfColor.LightSlate);
        pw.Text("Always confirm findings against the source events before taking action.", Margin, h - 82, 8.5f, PdfColor.LightSlate);

        // ---------------------------------------------------------------- summary page
        doc.AddPage();
        pw = doc.Writer;
        y = Margin;
        pw.Text("Executive summary", Margin, y, 18, PdfColor.Black, bold: true);
        y += 32;

        var critical = model.Findings.Count(f => f.Severity == Severity.Critical);
        var high = model.Findings.Count(f => f.Severity == Severity.High);
        var medium = model.Findings.Count(f => f.Severity == Severity.Medium);
        var low = model.Findings.Count(f => f.Severity == Severity.Low);
        var info = model.Findings.Count(f => f.Severity == Severity.Info);
        var summary = $"LogHunter analysed {model.Stats.TotalEvents:N0} events from {model.FromUtc.ToLocalTime():yyyy-MM-dd HH:mm} to {model.ToUtc.ToLocalTime():yyyy-MM-dd HH:mm} " +
                      $"and recorded {model.Findings.Count} findings: {critical} critical, {high} high, {medium} medium, {low} low and {info} informational. " +
                      $"{model.RulesEvaluated} detection rules were evaluated for the {model.Edition} edition.";

        foreach (var line in pw.WrapText(summary, contentWidth, 10))
        {
            pw.Text(line, Margin, y, 10, PdfColor.Black);
            y += 15;
        }
        y += 12;

        // Top rules table
        var top = model.Findings
            .GroupBy(f => f.RuleId)
            .Select(g => new { RuleId = g.Key, Name = g.First().RuleName, Severity = g.Max(f => f.Severity), Count = g.Count(), Events = g.Sum(f => f.EventCount) })
            .OrderByDescending(g => g.Count).ThenByDescending(g => g.Severity)
            .Take(10).ToList();
        if (top.Count > 0)
        {
            pw.Text("Most frequent rules", Margin, y, 12, PdfColor.Black, bold: true);
            y += 20;
            pw.FillRect(Margin, y, contentWidth, 18, PdfColor.Navy);
            pw.Text("Severity", Margin + 6, y + 4, 8.5f, PdfColor.White, bold: true);
            pw.Text("Rule", Margin + 70, y + 4, 8.5f, PdfColor.White, bold: true);
            pw.TextRight("Findings", Margin + contentWidth - 6, y + 4, 8.5f, PdfColor.White, bold: true);
            y += 18;
            foreach (var t in top)
            {
                pw.FillRect(Margin, y, contentWidth, 17, PdfColor.Panel);
                pw.Text(t.Severity.Label(), Margin + 6, y + 4, 8.5f, SevColor(t.Severity), bold: true);
                pw.Text($"{t.RuleId}  {Truncate(t.Name, 62)}", Margin + 70, y + 4, 8.5f, PdfColor.Black);
                pw.TextRight(t.Count.ToString(CultureInfo.InvariantCulture), Margin + contentWidth - 6, y + 4, 8.5f, PdfColor.Black);
                y += 17;
            }
            y += 14;
        }

        // How to read this report
        pw.Text("How to read this report", Margin, y, 12, PdfColor.Black, bold: true);
        y += 20;
        var notes = new[]
        {
            "Each finding shows the rule that fired, a short explanation and a suggested next step. Evidence lists the events that matched.",
            "Rules are heuristics: a finding means \"this deserves a look\". Confirm against the source events and your own context before acting.",
            "LogHunter reads local event logs only. The report was generated on this computer and nothing was uploaded.",
            "Coverage depends on which channels were included and on Windows audit settings (for example process creation or PowerShell script block logging)."
        };
        foreach (var note in notes)
        {
            foreach (var line in pw.WrapText("• " + note, contentWidth - 4, 9))
            {
                pw.Text(line, Margin + 2, y, 9, PdfColor.Slate);
                y += 13;
            }
            y += 3;
        }

        // ---------------------------------------------------------------- findings
        if (model.Findings.Count > 0)
        {
            doc.AddPage();
            pw = doc.Writer;
            y = Margin;
            pw.Text("Findings", Margin, y, 18, PdfColor.Black, bold: true);
            pw.Text($"{model.Findings.Count} findings, most severe first", Margin, y + 22, 9.5f, PdfColor.Slate);
            y += 48;

            var shown = 0;
            foreach (var f in model.Findings.OrderByDescending(f => f.Severity).ThenByDescending(f => f.LastSeenUtc))
            {
                if (shown >= model.MaxFindingsInReport) break;

                // Pre-compute wrapped text so we can decide whether the finding fits on this page.
                var titleLines = pw.WrapText(f.Title, contentWidth - 78, 11, bold: true);
                var descLines = pw.WrapText(f.Description, contentWidth - 10, 8.8f).Take(4).ToList();
                var recLines = pw.WrapText(f.Recommendation, contentWidth - 24, 8.8f).Take(3).ToList();
                var evidenceLines = f.Evidence.Take(3).Select(e => $"#{e.EventId} · {e.TimeUtc.ToLocalTime():yyyy-MM-dd HH:mm:ss} · {Truncate(e.Snippet, 86)}").ToList();
                var needed = 30 + titleLines.Count * 14 + 12 + descLines.Count * 12 + (recLines.Count > 0 ? 10 + recLines.Count * 12 : 0) + (evidenceLines.Count > 0 ? 10 + evidenceLines.Count * 11 : 0) + 18;
                if (y + needed > h - Margin - FooterHeight)
                {
                    doc.AddPage();
                    pw = doc.Writer;
                    y = Margin;
                }

                var color = SevColor(f.Severity);
                pw.FillRect(Margin, y, 62, 15, color);
                pw.TextCentered(f.Severity.Label().ToUpperInvariant(), Margin + 31, y + 3.5f, 7.5f, PdfColor.White, bold: true);
                pw.Text($"{f.RuleId} · {f.Category} · {f.EventCount} event(s)", Margin + 70, y + 3.5f, 8.5f, PdfColor.Slate);
                y += 21;

                foreach (var line in titleLines)
                {
                    pw.Text(line, Margin, y, 11, PdfColor.Black, bold: true);
                    y += 14;
                }
                pw.Text($"{f.FirstSeenLocal:yyyy-MM-dd HH:mm} to {f.LastSeenLocal:yyyy-MM-dd HH:mm} local time" + (f.Mitre.Length > 0 ? $"   ·   MITRE ATT&CK: {string.Join(", ", f.Mitre)}" : ""), Margin, y, 8, PdfColor.LightSlate);
                y += 15;

                foreach (var line in descLines)
                {
                    pw.Text(line, Margin, y, 8.8f, PdfColor.Black);
                    y += 12;
                }
                if (recLines.Count > 0)
                {
                    y += 3;
                    pw.Text("Suggested next step", Margin, y, 8.5f, PdfColor.Slate, bold: true);
                    y += 12;
                    foreach (var line in recLines)
                    {
                        pw.Text(line, Margin + 2, y, 8.8f, PdfColor.Slate);
                        y += 12;
                    }
                }
                if (evidenceLines.Count > 0)
                {
                    y += 3;
                    pw.Text("Evidence (first events)", Margin, y, 8.5f, PdfColor.Slate, bold: true);
                    y += 12;
                    foreach (var line in evidenceLines)
                    {
                        pw.Text(line, Margin + 2, y, 7.8f, PdfColor.LightSlate);
                        y += 11;
                    }
                }
                y += 8;
                pw.Line(Margin, y, Margin + contentWidth, y, PdfColor.Border, 0.5f);
                y += 12;
                shown++;
            }

            if (model.Findings.Count > shown)
            {
                pw.Text($"… and {model.Findings.Count - shown} more findings. The full list is available in the application and in CSV exports.", Margin, y, 8.8f, PdfColor.Slate);
            }
        }

        // ---------------------------------------------------------------- about page
        doc.AddPage();
        pw = doc.Writer;
        y = Margin;
        pw.Text("About this report", Margin, y, 16, PdfColor.Black, bold: true);
        y += 28;
        var about = new[]
        {
            "LogHunter is a local Windows event log analysis tool. It reads the Windows Event Log on this computer, evaluates heuristic detection and correlation rules, and presents the results for review.",
            "LogHunter is not an antivirus, EDR or enterprise SIEM replacement. It complements them by making local event logs easier to read and by pointing at activity that may deserve further investigation.",
            "No claim is made that every attack or every problem is detected. Rule coverage depends on Windows audit configuration and on which event channels were analysed.",
            "Privacy: analysis happens on this device. The only network traffic LogHunter makes is license activation/validation, update checks and fetching the public pricing configuration. See the privacy policy for details.",
            $"Report generated by LogHunter {model.ProductVersion} (created by Damian Gherman) on {DateTime.Now:yyyy-MM-dd HH:mm:ss} local time."
        };
        foreach (var paragraph in about)
        {
            foreach (var line in pw.WrapText(paragraph, contentWidth, 9.5f))
            {
                pw.Text(line, Margin, y, 9.5f, PdfColor.Black);
                y += 14;
            }
            y += 8;
        }

        // ---------------------------------------------------------------- footers
        for (var i = 0; i < doc.PageCount; i++)
        {
            var index = i;
            doc.AppendRawToPage(index, p =>
            {
                p.Line(Margin, h - 34, w - Margin, h - 34, PdfColor.Border, 0.5f);
                p.Text($"LogHunter {model.ProductVersion} by Damian Gherman  ·  {model.Edition} edition  ·  Generated {model.GeneratedUtc.ToLocalTime():yyyy-MM-dd HH:mm}", Margin, h - 27, 7.5f, PdfColor.LightSlate);
                p.TextRight($"Page {index + 1} of {doc.PageCount}", w - Margin, h - 27, 7.5f, PdfColor.LightSlate);
            });
        }

        return doc.Build("LogHunter Security Analysis Report", "Damian Gherman (LogHunter)", model.GeneratedUtc);
    }

    private static string Truncate(string text, int max)
    {
        if (string.IsNullOrEmpty(text)) return "";
        var t = text.Replace('\n', ' ').Replace('\r', ' ').Trim();
        return t.Length <= max ? t : t[..(max - 1)] + "…";
    }
}
