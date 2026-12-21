using System.Globalization;
using System.Text;
using LogHunter.Core.Models;

namespace LogHunter.Core.Export;

/// <summary>UTF-8 (with BOM) CSV writers that open cleanly in Excel.</summary>
public static class CsvExporter
{
    private static string Q(string? value)
    {
        value ??= "";
        if (value.Contains('"') || value.Contains(',') || value.Contains('\n') || value.Contains('\r'))
        {
            return "\"" + value.Replace("\"", "\"\"") + "\"";
        }
        return value;
    }

    public static string EventsToCsv(IEnumerable<LogEvent> events)
    {
        var sb = new StringBuilder();
        sb.AppendLine("TimeUtc,Channel,EventId,Level,Provider,Computer,RecordId,User,Message");
        foreach (var e in events)
        {
            sb.Append(Q(e.TimeCreatedUtc.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture))).Append(',')
              .Append(Q(e.Channel)).Append(',')
              .Append(e.EventId.ToString(CultureInfo.InvariantCulture)).Append(',')
              .Append(Q(e.LevelLabel)).Append(',')
              .Append(Q(e.Provider)).Append(',')
              .Append(Q(e.Computer)).Append(',')
              .Append(e.RecordId.ToString(CultureInfo.InvariantCulture)).Append(',')
              .Append(Q(e.UserName)).Append(',')
              .AppendLine(Q(e.Message));
        }
        return sb.ToString();
    }

    public static string FindingsToCsv(IEnumerable<Finding> findings)
    {
        var sb = new StringBuilder();
        sb.AppendLine("Severity,RuleId,RuleName,Category,Title,FirstSeenUtc,LastSeenUtc,EventCount,GroupKey,Mitre,Recommendation");
        foreach (var f in findings)
        {
            sb.Append(Q(f.Severity.Label())).Append(',')
              .Append(Q(f.RuleId)).Append(',')
              .Append(Q(f.RuleName)).Append(',')
              .Append(Q(f.Category)).Append(',')
              .Append(Q(f.Title)).Append(',')
              .Append(Q(f.FirstSeenUtc.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture))).Append(',')
              .Append(Q(f.LastSeenUtc.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture))).Append(',')
              .Append(f.EventCount.ToString(CultureInfo.InvariantCulture)).Append(',')
              .Append(Q(f.GroupKey)).Append(',')
              .Append(Q(string.Join("; ", f.Mitre))).Append(',')
              .AppendLine(Q(f.Recommendation));
        }
        return sb.ToString();
    }

    /// <summary>Writes a UTF-8 CSV file with a BOM so Excel detects the encoding correctly.</summary>
    public static void WriteFile(string path, string csv)
    {
        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        File.WriteAllText(path, csv, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
    }
}
