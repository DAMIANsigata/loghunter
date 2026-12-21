using System.Text.Json.Serialization;

namespace LogHunter.Core.Models;

public enum Severity
{
    Info = 0,
    Low = 1,
    Medium = 2,
    High = 3,
    Critical = 4
}

public static class SeverityExtensions
{
    public static string Label(this Severity s) => s switch
    {
        Severity.Critical => "Critical",
        Severity.High => "High",
        Severity.Medium => "Medium",
        Severity.Low => "Low",
        _ => "Info"
    };

    public static Severity Parse(string? text) => text?.Trim().ToLowerInvariant() switch
    {
        "critical" => Severity.Critical,
        "high" => Severity.High,
        "medium" or "med" => Severity.Medium,
        "low" => Severity.Low,
        "info" or "information" => Severity.Info,
        _ => Severity.Info
    };

    /// <summary>Weight used for the simple 0-100 health score shown on the dashboard.</summary>
    public static int Weight(this Severity s) => s switch
    {
        Severity.Critical => 15,
        Severity.High => 8,
        Severity.Medium => 3,
        Severity.Low => 1,
        _ => 0
    };
}

/// <summary>One Windows event log record captured during a scan.</summary>
public sealed class LogEvent
{
    public long Id { get; set; }
    public string Channel { get; set; } = "";
    public int EventId { get; set; }
    /// <summary>Raw Windows level: 1 Critical, 2 Error, 3 Warning, 4 Information, 5 Verbose, 0 LogAlways.</summary>
    public int Level { get; set; }
    public string Provider { get; set; } = "";
    public DateTime TimeCreatedUtc { get; set; }
    public string Computer { get; set; } = "";
    public long RecordId { get; set; }
    public string? UserName { get; set; }
    public string Message { get; set; } = "";
    public List<string> Properties { get; set; } = new();
    public string? RawXml { get; set; }

    [JsonIgnore] public string LevelLabel => Level switch
    {
        1 => "Critical",
        2 => "Error",
        3 => "Warning",
        4 => "Information",
        5 => "Verbose",
        _ => "LogAlways"
    };

    [JsonIgnore] public DateTime TimeCreatedLocal => TimeCreatedUtc.ToLocalTime();

    public string Property(int index) => index >= 0 && index < Properties.Count ? Properties[index] ?? "" : "";
}

public sealed class PropertyCondition
{
    public int Index { get; set; }
    public string? Regex { get; set; }
    [JsonPropertyName("equals")] public string? ValueEquals { get; set; }
    [JsonPropertyName("notEquals")] public string? NotEquals { get; set; }
}

public sealed class Aggregation
{
    /// <summary>Number of matching events required inside the window.</summary>
    public int Threshold { get; set; } = 1;
    public int WindowMinutes { get; set; } = 10;
    /// <summary>Property index whose value is used to group events (e.g. user name). Null = group everything.</summary>
    public int? GroupByProperty { get; set; }
    public string? GroupByLabel { get; set; }
}

public sealed class Rule
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public Severity Severity { get; set; } = Severity.Low;
    public string Category { get; set; } = "General";
    /// <summary>"Free" or "Pro".</summary>
    public string Edition { get; set; } = "Free";
    public string[] Channels { get; set; } = Array.Empty<string>();
    public int[] EventIds { get; set; } = Array.Empty<int>();
    public string? MessageRegex { get; set; }
    public PropertyCondition[]? PropertyConditions { get; set; }
    /// <summary>Extra predicates: "offhours", "public_ip".</summary>
    public string[]? Predicates { get; set; }
    public Aggregation? Aggregation { get; set; }
    public string[] Mitre { get; set; } = Array.Empty<string>();
    public string Recommendation { get; set; } = "";
    public string? TitleTemplate { get; set; }
    public string[] Tags { get; set; } = Array.Empty<string>();
    public bool Enabled { get; set; } = true;
    /// <summary>"builtin" or "custom".</summary>
    public string Source { get; set; } = "builtin";

    public bool IsPro => string.Equals(Edition, "Pro", StringComparison.OrdinalIgnoreCase);
    public bool IsCustom => string.Equals(Source, "custom", StringComparison.OrdinalIgnoreCase);
}

public sealed class CorrelationStep
{
    public string[] Channels { get; set; } = Array.Empty<string>();
    public int[] EventIds { get; set; } = Array.Empty<int>();
    public int MinCount { get; set; } = 1;
    public string? MessageRegex { get; set; }
    public int? PropertyIndex { get; set; }
    public string? PropertyRegex { get; set; }
    public int? GroupByProperty { get; set; }
}

public sealed class CorrelationRule
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public Severity Severity { get; set; } = Severity.Medium;
    public string Category { get; set; } = "Correlation";
    public string Edition { get; set; } = "Pro";
    public int WindowMinutes { get; set; } = 15;
    public int? GroupByProperty { get; set; }
    public string? GroupByLabel { get; set; }
    public CorrelationStep[] Steps { get; set; } = Array.Empty<CorrelationStep>();
    public string[] Mitre { get; set; } = Array.Empty<string>();
    public string Recommendation { get; set; } = "";
    public bool Enabled { get; set; } = true;

    public bool IsPro => !string.Equals(Edition, "Free", StringComparison.OrdinalIgnoreCase);
}

/// <summary>A detection result. Persisted in the findings table and shown in the UI/reports.</summary>
public sealed class Finding
{
    public long Id { get; set; }
    public string ScanId { get; set; } = "";
    public string Kind { get; set; } = "rule";
    public string RuleId { get; set; } = "";
    public string RuleName { get; set; } = "";
    public Severity Severity { get; set; } = Severity.Low;
    public string Category { get; set; } = "General";
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    public string Recommendation { get; set; } = "";
    public string[] Mitre { get; set; } = Array.Empty<string>();
    public DateTime FirstSeenUtc { get; set; }
    public DateTime LastSeenUtc { get; set; }
    public int EventCount { get; set; }
    public string? GroupKey { get; set; }
    public List<EvidenceEvent> Evidence { get; set; } = new();
    public string? InvestigationId { get; set; }
    public bool Acknowledged { get; set; }
    public DateTime CreatedUtc { get; set; }
    public string Fingerprint { get; set; } = "";

    [JsonIgnore] public DateTime FirstSeenLocal => FirstSeenUtc.ToLocalTime();
    [JsonIgnore] public DateTime LastSeenLocal => LastSeenUtc.ToLocalTime();
}

public sealed class EvidenceEvent
{
    public string Channel { get; set; } = "";
    public long RecordId { get; set; }
    public int EventId { get; set; }
    public DateTime TimeUtc { get; set; }
    public string Snippet { get; set; } = "";
}

public sealed class ScanResult
{
    public string ScanId { get; set; } = "";
    public DateTime StartedUtc { get; set; }
    public DateTime CompletedUtc { get; set; }
    public string[] Channels { get; set; } = Array.Empty<string>();
    public int EventsScanned { get; set; }
    public int EventsStored { get; set; }
    public int FindingsCount { get; set; }
    public bool ProFeaturesIncluded { get; set; }
    public string Status { get; set; } = "completed";
    public List<string> Warnings { get; set; } = new();
    public List<Finding> Findings { get; set; } = new();
    public int CriticalCount => Findings.Count(f => f.Severity == Severity.Critical);
    public int HighCount => Findings.Count(f => f.Severity == Severity.High);
    public int MediumCount => Findings.Count(f => f.Severity == Severity.Medium);
    public int LowCount => Findings.Count(f => f.Severity == Severity.Low);
    public int InfoCount => Findings.Count(f => f.Severity == Severity.Info);
    public TimeSpan Duration => CompletedUtc - StartedUtc;
}

public sealed class Investigation
{
    public string Id { get; set; } = "";
    public string Title { get; set; } = "";
    public string Status { get; set; } = "Open";
    public Severity Severity { get; set; } = Severity.Medium;
    public string Notes { get; set; } = "";
    public DateTime CreatedUtc { get; set; }
    public DateTime UpdatedUtc { get; set; }
}

public sealed class EventQuery
{
    public string? Channel { get; set; }
    public int? EventId { get; set; }
    public int? MinSeverityLevel { get; set; }
    public string? Text { get; set; }
    public DateTime? FromUtc { get; set; }
    public DateTime? ToUtc { get; set; }
    public int Limit { get; set; } = 500;
}

public sealed class FindingQuery
{
    public Severity? MinSeverity { get; set; }
    public string? Category { get; set; }
    public string? RuleId { get; set; }
    public string? Text { get; set; }
    public string? ScanId { get; set; }
    public bool IncludeAcknowledged { get; set; } = true;
    public int Limit { get; set; } = 1000;
}

public sealed class DashboardStats
{
    public int TotalEvents { get; set; }
    public int TotalFindings { get; set; }
    public int Critical { get; set; }
    public int High { get; set; }
    public int Medium { get; set; }
    public int Low { get; set; }
    public int Info { get; set; }
    public DateTime? LastScanUtc { get; set; }
    public int ScanCount { get; set; }
    public int RulesEvaluated { get; set; }
    public int OpenInvestigations { get; set; }
    public int EventsLast24h { get; set; }

    /// <summary>Simple 0-100 "attention score": higher means more findings need attention.</summary>
    public int HealthScore
    {
        get
        {
            var score = 100 - (Critical * 15 + High * 8 + Medium * 3 + Low * 1);
            return Math.Clamp(score, 0, 100);
        }
    }
}
