using System.Reflection;
using System.Text.Json;
using LogHunter.Core.Models;

namespace LogHunter.Core.Detection;

/// <summary>Loads built-in rules, correlation rules and user-defined custom rules.</summary>
public sealed class RuleCatalog
{
    public IReadOnlyList<Rule> Rules { get; }
    public IReadOnlyList<CorrelationRule> CorrelationRules { get; }
    public string RulesVersion { get; }
    public string CorrelationVersion { get; }
    public int InvalidRuleCount { get; }

    private RuleCatalog(IReadOnlyList<Rule> rules, IReadOnlyList<CorrelationRule> correlations, string rulesVersion, string correlationVersion, int invalid)
    {
        Rules = rules;
        CorrelationRules = correlations;
        RulesVersion = rulesVersion;
        CorrelationVersion = correlationVersion;
        InvalidRuleCount = invalid;
    }

    private sealed class RulesFile
    {
        public string? RulesVersion { get; set; }
        public List<Rule>? Rules { get; set; }
    }

    private sealed class CorrelationsFile
    {
        public string? RulesVersion { get; set; }
        public List<CorrelationRule>? Rules { get; set; }
    }

    public static RuleCatalog LoadEmbedded()
    {
        var rulesJson = ReadResource("LogHunter.Core.rules.json");
        var corrJson = ReadResource("LogHunter.Core.correlations.json");
        var rulesFile = JsonSerializer.Deserialize<RulesFile>(rulesJson, Json.Options) ?? new RulesFile();
        var corrFile = JsonSerializer.Deserialize<CorrelationsFile>(corrJson, Json.Options) ?? new CorrelationsFile();
        return new RuleCatalog(
            rulesFile.Rules ?? new List<Rule>(),
            corrFile.Rules ?? new List<CorrelationRule>(),
            rulesFile.RulesVersion ?? "unknown",
            corrFile.RulesVersion ?? "unknown",
            0);
    }

    /// <summary>Returns a new catalog with custom rules merged in (custom rules with the same id replace built-in ones).</summary>
    public RuleCatalog WithCustomRules(IEnumerable<Rule> customRules)
    {
        var merged = Rules.ToDictionary(r => r.Id, StringComparer.OrdinalIgnoreCase);
        foreach (var rule in customRules)
        {
            rule.Source = "custom";
            rule.Edition = "Pro";
            merged[rule.Id] = rule;
        }
        return new RuleCatalog(merged.Values.OrderBy(r => r.Id, StringComparer.OrdinalIgnoreCase).ToList(), CorrelationRules, RulesVersion, CorrelationVersion, InvalidRuleCount);
    }

    public static string ReadResource(string logicalName)
    {
        var asm = typeof(RuleCatalog).Assembly;
        using var stream = asm.GetManifestResourceStream(logicalName)
            ?? throw new InvalidOperationException($"Embedded resource '{logicalName}' not found. Available: {string.Join(", ", asm.GetManifestResourceNames())}");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    public static string PublicKeyPem => ReadResource("LogHunter.Core.license-public-key.pem");
    public static string PricingJson => ReadResource("LogHunter.Core.pricing.json");
}
