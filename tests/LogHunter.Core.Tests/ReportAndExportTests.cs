using System.Text;
using LogHunter.Core;
using LogHunter.Core.Export;
using LogHunter.Core.Models;
using LogHunter.Core.Reporting;

namespace LogHunter.Core.Tests;

public class ReportAndExportTests
{
    private static readonly DateTime T0 = new(2026, 3, 10, 10, 0, 0, DateTimeKind.Utc);

    private static ReportModel BuildModel()
    {
        var findings = new List<Finding>
        {
            new()
            {
                RuleId = "LH-P001", RuleName = "Repeated failed logons for one account", Severity = Severity.High, Category = "Authentication",
                Title = "Repeated failed logons for bob", Description = "Five or more failed logons for the same account within ten minutes. This pattern is consistent with a brute-force attempt.",
                Recommendation = "Check the source workstation or IP address in the events.", Mitre = new[] { "T1110" },
                FirstSeenUtc = T0, LastSeenUtc = T0.AddMinutes(8), EventCount = 6, GroupKey = "bob",
                Evidence = new List<EvidenceEvent> { new() { Channel = "Security", RecordId = 5, EventId = 4625, TimeUtc = T0, Snippet = "An account failed to log on. Account Name: bob (test with unicode: € – “quotes” & <tags>)" } }
            },
            new()
            {
                RuleId = "LH-F001", RuleName = "Failed logon", Severity = Severity.Low, Category = "Authentication",
                Title = "Failed logon for alice", Description = "An account failed to log on.", Recommendation = "Confirm the account and source.",
                FirstSeenUtc = T0.AddHours(1), LastSeenUtc = T0.AddHours(1), EventCount = 1, GroupKey = "alice"
            },
            new()
            {
                RuleId = "LH-C001", RuleName = "Successful logon after repeated failures", Severity = Severity.Critical, Category = "Correlation",
                Title = "Successful logon after repeated failures: bob", Description = "Failures followed by a success.", Recommendation = "Review the successful logon.",
                FirstSeenUtc = T0, LastSeenUtc = T0.AddMinutes(9), EventCount = 7, GroupKey = "bob"
            }
        };

        return new ReportModel
        {
            Pro = true,
            Edition = "Pro",
            GeneratedUtc = T0.AddHours(2),
            FromUtc = T0.AddDays(-1),
            ToUtc = T0.AddHours(2),
            RulesEvaluated = 50,
            LicensedTo = "tester@example.com",
            Findings = findings,
            Stats = new DashboardStats { TotalEvents = 1234, TotalFindings = findings.Count, High = 1, Low = 1, Critical = 1, LastScanUtc = T0 }
        };
    }

    [Fact]
    public void Pdf_report_is_a_structurally_valid_pdf_with_multiple_pages()
    {
        var bytes = ReportRenderer.BuildPdf(BuildModel());
        var text = Encoding.Latin1.GetString(bytes);

        Assert.StartsWith("%PDF-1.4", text);
        Assert.Contains("%%EOF", text);
        Assert.Contains("xref", text);
        Assert.Contains("/Type /Catalog", text);
        Assert.Contains("/Producer (LogHunter", text);
        Assert.Contains("(LogHunter)", text);

        var pageObjects = text.Split("/Type /Page ").Length - 1;
        Assert.True(pageObjects >= 3, $"expected at least 3 pages, found {pageObjects}");
        Assert.Contains($"/Count {pageObjects}", text);

        // The startxref offset must point at the xref table.
        var startxrefIndex = text.LastIndexOf("startxref", StringComparison.Ordinal);
        var offsetText = text[(startxrefIndex + 9)..].Trim().Split('\n')[0].Trim();
        var offset = int.Parse(offsetText);
        Assert.StartsWith("xref", text[offset..(offset + 4)]);

        // Every object offset in the xref table must point at "<n> 0 obj".
        var xrefStart = text.IndexOf("xref", offset, StringComparison.Ordinal);
        var xrefLines = text[xrefStart..].Split('\n').Skip(2).Take(pageObjects * 2 + 4).ToList();
        var checkedEntries = 0;
        for (var i = 0; i < xrefLines.Count && checkedEntries < 4; i++)
        {
            var line = xrefLines[i];
            if (line.Length < 18) continue;
            var entryOffset = int.Parse(line[..10]);
            if (entryOffset == 0) continue;
            Assert.EndsWith("obj", text[entryOffset..(entryOffset + 14)].Split('\n')[0].TrimEnd());
            checkedEntries++;
        }
        Assert.Equal(4, checkedEntries);
    }

    [Fact]
    public void Pdf_report_escapes_special_characters_and_survives_empty_findings()
    {
        var model = BuildModel();
        model.Findings = Array.Empty<Finding>();
        var empty = ReportRenderer.BuildPdf(model);
        Assert.StartsWith("%PDF-1.4", Encoding.Latin1.GetString(empty));

        var bytes = ReportRenderer.BuildPdf(BuildModel());
        var text = Encoding.Latin1.GetString(bytes);
        // WinAnsi 0x80 is the euro sign; it must be octal-escaped in the content stream.
        Assert.Contains("\\200", text);
        Assert.DoesNotContain("(An account failed\\", text); // parentheses inside text must be escaped
        Assert.Contains("\\)", text);
    }

    [Fact]
    public void Csv_export_escapes_commas_quotes_and_newlines()
    {
        var events = new List<LogEvent>
        {
            TestHelpers.Event("Security", 4625, T0, "Line one\nLine two, with \"quotes\"", "a"),
            TestHelpers.Event("System", 7045, T0.AddMinutes(1), "plain")
        };
        var csv = CsvExporter.EventsToCsv(events);
        Assert.StartsWith("TimeUtc,Channel,EventId,Level,Provider,Computer,RecordId,User,Message", csv);
        Assert.Contains("\"Line one\nLine two, with \"\"quotes\"\"\"", csv);
        Assert.Contains(",7045,", csv);

        var findings = CsvExporter.FindingsToCsv(BuildModel().Findings);
        Assert.StartsWith("Severity,RuleId,RuleName", findings);
        Assert.Contains("Critical,LH-C001", findings);
        Assert.Contains("T1110", findings);

        var path = Path.Combine(Path.GetTempPath(), "lh-csv-" + Guid.NewGuid().ToString("N") + ".csv");
        try
        {
            CsvExporter.WriteFile(path, csv);
            var bytes = File.ReadAllBytes(path);
            Assert.Equal(0xEF, bytes[0]);
            Assert.Equal(0xBB, bytes[1]);
            Assert.Equal(0xBF, bytes[2]);
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }
}
