using System.Text.Json;
using System.Text.RegularExpressions;
using LogHunter.Core.Models;

namespace LogHunter.Core.Detection;

/// <summary>Persists user-defined custom rules (Pro) in a JSON file next to the database.</summary>
public sealed class CustomRuleStore
{
    private readonly string _path;
    private readonly object _gate = new();

    public CustomRuleStore(string path)
    {
        _path = path;
    }

    private sealed class FileModel
    {
        public int SchemaVersion { get; set; } = 1;
        public List<Rule> Rules { get; set; } = new();
    }

    public List<Rule> Load()
    {
        lock (_gate)
        {
            try
            {
                if (!File.Exists(_path)) return new List<Rule>();
                var model = JsonSerializer.Deserialize<FileModel>(File.ReadAllText(_path), Json.Options);
                if (model?.Rules == null) return new List<Rule>();
                foreach (var r in model.Rules)
                {
                    r.Source = "custom";
                    r.Edition = "Pro";
                }
                return model.Rules;
            }
            catch (Exception)
            {
                // A corrupt custom rule file must never stop the application from starting.
                return new List<Rule>();
            }
        }
    }

    public void Save(IEnumerable<Rule> rules)
    {
        lock (_gate)
        {
            var dir = Path.GetDirectoryName(_path);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            var model = new FileModel { Rules = rules.ToList() };
            File.WriteAllText(_path, JsonSerializer.Serialize(model, Json.Indented));
        }
    }

    /// <summary>Validates a custom rule and returns a list of human-readable problems (empty = valid).</summary>
    public static List<string> Validate(Rule rule)
    {
        var errors = new List<string>();
        if (string.IsNullOrWhiteSpace(rule.Name)) errors.Add("A rule name is required.");
        if (rule.EventIds.Length == 0) errors.Add("At least one event ID is required.");
        if (rule.EventIds.Any(id => id <= 0 || id > 65535)) errors.Add("Event IDs must be between 1 and 65535.");
        if (rule.Channels.Length == 0) errors.Add("Choose at least one channel (or * for all channels).");
        if (string.IsNullOrWhiteSpace(rule.MessageRegex) && (rule.PropertyConditions == null || rule.PropertyConditions.Length == 0))
        {
            errors.Add("Add a message pattern or a property condition so the rule can match something specific.");
        }
        if (!string.IsNullOrEmpty(rule.MessageRegex))
        {
            try { _ = new Regex(rule.MessageRegex, RegexOptions.IgnoreCase, TimeSpan.FromSeconds(2)); }
            catch (Exception ex) { errors.Add("Message pattern is not a valid regular expression: " + ex.Message); }
        }
        if (rule.PropertyConditions != null)
        {
            foreach (var c in rule.PropertyConditions)
            {
                if (c.Index < 0 || c.Index > 64) errors.Add("Property index must be between 0 and 64.");
                if (!string.IsNullOrEmpty(c.Regex))
                {
                    try { _ = new Regex(c.Regex!, RegexOptions.IgnoreCase, TimeSpan.FromSeconds(2)); }
                    catch (Exception ex) { errors.Add($"Property {c.Index} pattern is not a valid regular expression: {ex.Message}"); }
                }
            }
        }
        if (rule.Aggregation != null)
        {
            if (rule.Aggregation.Threshold < 1) errors.Add("Threshold must be at least 1.");
            if (rule.Aggregation.Threshold > 1 && rule.Aggregation.WindowMinutes < 1) errors.Add("A time window (minutes) is required when the threshold is above 1.");
            if (rule.Aggregation.GroupByProperty is < 0 or > 64) errors.Add("Group-by property must be between 0 and 64.");
        }
        if (rule.Predicates != null)
        {
            foreach (var p in rule.Predicates)
            {
                if (!string.Equals(p, Predicates.OffHours, StringComparison.OrdinalIgnoreCase) && !string.Equals(p, Predicates.PublicIp, StringComparison.OrdinalIgnoreCase))
                {
                    errors.Add($"Unknown predicate '{p}'. Supported: {Predicates.OffHours}, {Predicates.PublicIp}.");
                }
            }
        }
        return errors;
    }

    public static Rule CreateNew()
    {
        return new Rule
        {
            Id = "CUSTOM-" + Guid.NewGuid().ToString("N")[..8].ToUpperInvariant(),
            Name = "My rule",
            Description = "",
            Severity = Severity.Medium,
            Category = "Custom",
            Edition = "Pro",
            Source = "custom",
            Channels = new[] { "Security" },
            EventIds = Array.Empty<int>(),
            Recommendation = ""
        };
    }
}
