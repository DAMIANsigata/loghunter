using LogHunter.Core.Detection;
using LogHunter.Core.Models;

namespace LogHunter.Core.Tests;

public class DetectionTests
{
    private static readonly DateTime T0 = new(2026, 3, 10, 10, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Embedded_catalog_has_expected_rule_counts_and_all_regexes_compile()
    {
        var catalog = RuleCatalog.LoadEmbedded();
        Assert.Equal(40, catalog.Rules.Count);
        Assert.Equal(21, catalog.Rules.Count(r => r.Edition == "Free"));
        Assert.Equal(19, catalog.Rules.Count(r => r.Edition == "Pro"));
        Assert.Equal(10, catalog.CorrelationRules.Count);
        Assert.All(catalog.Rules, r => Assert.False(string.IsNullOrWhiteSpace(r.Id)));
        Assert.Equal(catalog.Rules.Count, catalog.Rules.Select(r => r.Id).Distinct(StringComparer.OrdinalIgnoreCase).Count());

        var engine = new RuleEngine(catalog.Rules);
        Assert.Equal(0, engine.InvalidRuleCount);
        var corr = new CorrelationEngine(catalog.CorrelationRules);
        Assert.Equal(0, corr.InvalidRuleCount);
        Assert.Equal(21, engine.RuleCount(includePro: false));
        Assert.Equal(40, engine.RuleCount(includePro: true));
        Assert.Equal(10, corr.RuleCount);
    }

    [Fact]
    public void Free_rule_groups_failed_logons_by_account()
    {
        var catalog = RuleCatalog.LoadEmbedded();
        var engine = new RuleEngine(catalog.Rules.Where(r => r.Edition == "Free"));
        var events = new[]
        {
            TestHelpers.FailedLogon("alice", "10.0.0.5", T0),
            TestHelpers.FailedLogon("alice", "10.0.0.5", T0.AddMinutes(1)),
            TestHelpers.FailedLogon("alice", "10.0.0.5", T0.AddMinutes(2)),
            TestHelpers.FailedLogon("bob", "10.0.0.6", T0.AddMinutes(3))
        };

        var findings = engine.Evaluate(events, includePro: false, "scan-test", T0.AddMinutes(5));

        var alice = findings.Single(f => f.RuleId == "LH-F001" && f.GroupKey == "alice");
        Assert.Equal(3, alice.EventCount);
        Assert.Equal("Failed logon for alice", alice.Title);
        Assert.Equal(Severity.Low, alice.Severity);
        Assert.Equal(3, alice.Evidence.Count);
        Assert.False(string.IsNullOrEmpty(alice.Fingerprint));
        Assert.Contains(findings, f => f.RuleId == "LH-F001" && f.GroupKey == "bob" && f.EventCount == 1);
    }

    [Fact]
    public void Pro_threshold_rule_is_gated_by_edition()
    {
        var catalog = RuleCatalog.LoadEmbedded();
        var engine = new RuleEngine(catalog.Rules);
        var events = Enumerable.Range(0, 5).Select(i => TestHelpers.FailedLogon("bob", "203.0.113.9", T0.AddMinutes(i))).ToList();

        var freeFindings = engine.Evaluate(events, includePro: false, "s1", T0.AddHours(1));
        Assert.DoesNotContain(freeFindings, f => f.RuleId == "LH-P001");

        var proFindings = engine.Evaluate(events, includePro: true, "s2", T0.AddHours(1));
        var hit = proFindings.Single(f => f.RuleId == "LH-P001");
        Assert.Equal(Severity.High, hit.Severity);
        Assert.Equal(5, hit.EventCount);
        Assert.Equal("bob", hit.GroupKey);
        Assert.StartsWith("Repeated failed logons for", hit.Title);
    }

    [Fact]
    public void Threshold_rule_requires_events_inside_the_window()
    {
        var catalog = RuleCatalog.LoadEmbedded();
        var engine = new RuleEngine(catalog.Rules.Where(r => r.Id == "LH-P001"));
        var spread = Enumerable.Range(0, 5).Select(i => TestHelpers.FailedLogon("bob", "1.2.3.4", T0.AddMinutes(i * 8))).ToList();
        Assert.Empty(engine.Evaluate(spread, includePro: true, "s", T0.AddHours(2)));

        var dense = Enumerable.Range(0, 5).Select(i => TestHelpers.FailedLogon("bob", "1.2.3.4", T0.AddMinutes(i * 2))).ToList();
        var hits = engine.Evaluate(dense, includePro: true, "s", T0.AddHours(2));
        Assert.Single(hits);
        Assert.Equal(5, hits[0].EventCount);
    }

    [Fact]
    public void Property_regex_restricts_remote_logon_failures_to_network_or_rdp_logon_types()
    {
        var catalog = RuleCatalog.LoadEmbedded();
        var engine = new RuleEngine(catalog.Rules.Where(r => r.Id == "LH-P003"));
        var events = new List<LogEvent>();
        for (var i = 0; i < 5; i++) events.Add(TestHelpers.FailedLogon("carol", "198.51.100.7", T0.AddMinutes(i), logonType: "10"));
        for (var i = 0; i < 3; i++) events.Add(TestHelpers.FailedLogon("carol", "198.51.100.7", T0.AddMinutes(i), logonType: "2"));

        var hits = engine.Evaluate(events, includePro: true, "s", T0.AddHours(1));
        var hit = Assert.Single(hits);
        Assert.Equal(5, hit.EventCount);
        Assert.Equal("198.51.100.7", hit.GroupKey);
    }

    [Fact]
    public void Public_ip_predicate_distinguishes_private_and_public_addresses()
    {
        Assert.True(Predicates.IsPublicAddress("8.8.8.8"));
        Assert.True(Predicates.IsPublicAddress("203.0.113.10"));
        Assert.False(Predicates.IsPublicAddress("10.1.2.3"));
        Assert.False(Predicates.IsPublicAddress("172.20.0.1"));
        Assert.False(Predicates.IsPublicAddress("192.168.0.5"));
        Assert.False(Predicates.IsPublicAddress("127.0.0.1"));
        Assert.False(Predicates.IsPublicAddress("-"));
        Assert.False(Predicates.IsPublicAddress(""));
        Assert.False(Predicates.IsPublicAddress("::1"));
        Assert.False(Predicates.IsPublicAddress("fe80::1"));
        Assert.True(Predicates.IsPublicAddress("2001:4860:4860::8888"));

        var catalog = RuleCatalog.LoadEmbedded();
        var engine = new RuleEngine(catalog.Rules.Where(r => r.Id == "LH-P012"));
        var publicLogon = TestHelpers.SuccessfulLogon("dave", "45.77.12.9", T0, logonType: "10");
        var privateLogon = TestHelpers.SuccessfulLogon("dave", "192.168.1.20", T0.AddMinutes(1), logonType: "10");
        var localLogon = TestHelpers.SuccessfulLogon("dave", "45.77.12.9", T0.AddMinutes(2), logonType: "2");
        var hits = engine.Evaluate(new[] { publicLogon, privateLogon, localLogon }, includePro: true, "s", T0.AddHours(1));
        Assert.Single(hits);
        Assert.Equal(T0, hits[0].FirstSeenUtc);
    }

    [Fact]
    public void Per_event_rules_emit_one_finding_per_event_and_collapse_large_sets()
    {
        var catalog = RuleCatalog.LoadEmbedded();
        var engine = new RuleEngine(catalog.Rules.Where(r => r.Id == "LH-F006"));
        var two = new[] { TestHelpers.Event("Security", 1102, T0, "log cleared"), TestHelpers.Event("Security", 1102, T0.AddMinutes(5), "log cleared again") };
        Assert.Equal(2, engine.Evaluate(two, includePro: false, "s", T0.AddHours(1)).Count);

        var many = Enumerable.Range(0, 70).Select(i => TestHelpers.Event("Security", 1102, T0.AddMinutes(i), "cleared " + i)).ToList();
        var collapsed = engine.Evaluate(many, includePro: false, "s", T0.AddHours(2));
        var single = Assert.Single(collapsed);
        Assert.Equal(70, single.EventCount);
    }

    [Fact]
    public void Correlation_rule_matches_failures_followed_by_a_success_for_the_same_account()
    {
        var catalog = RuleCatalog.LoadEmbedded();
        var engine = new CorrelationEngine(catalog.CorrelationRules);
        var events = new List<LogEvent>();
        for (var i = 0; i < 5; i++) events.Add(TestHelpers.FailedLogon("alice", "10.0.0.5", T0.AddMinutes(i)));
        events.Add(TestHelpers.SuccessfulLogon("alice", "10.0.0.5", T0.AddMinutes(6)));

        var hits = engine.Evaluate(events, "scan-c", T0.AddHours(1));
        var hit = hits.Single(f => f.RuleId == "LH-C001");
        Assert.Equal("correlation", hit.Kind);
        Assert.Equal(Severity.High, hit.Severity);
        Assert.Equal(6, hit.EventCount);
        Assert.Equal("alice", hit.GroupKey);
        Assert.Equal(T0, hit.FirstSeenUtc);
        Assert.Equal(T0.AddMinutes(6), hit.LastSeenUtc);
    }

    [Fact]
    public void Correlation_rule_does_not_match_a_success_for_a_different_account_or_outside_the_window()
    {
        var catalog = RuleCatalog.LoadEmbedded();
        var engine = new CorrelationEngine(catalog.CorrelationRules);

        var otherUser = new List<LogEvent>();
        for (var i = 0; i < 5; i++) otherUser.Add(TestHelpers.FailedLogon("alice", "10.0.0.5", T0.AddMinutes(i)));
        otherUser.Add(TestHelpers.SuccessfulLogon("bob", "10.0.0.5", T0.AddMinutes(6)));
        Assert.DoesNotContain(engine.Evaluate(otherUser, "s", T0.AddHours(1)), f => f.RuleId == "LH-C001");

        var late = new List<LogEvent>();
        for (var i = 0; i < 5; i++) late.Add(TestHelpers.FailedLogon("alice", "10.0.0.5", T0.AddMinutes(i)));
        late.Add(TestHelpers.SuccessfulLogon("alice", "10.0.0.5", T0.AddMinutes(40)));
        Assert.DoesNotContain(engine.Evaluate(late, "s", T0.AddHours(1)), f => f.RuleId == "LH-C001");
    }

    [Fact]
    public void Correlation_rule_with_property_regex_matches_defender_exclusion_then_detection()
    {
        var catalog = RuleCatalog.LoadEmbedded();
        var engine = new CorrelationEngine(catalog.CorrelationRules);
        var channel = "Microsoft-Windows-Windows Defender/Operational";
        var events = new[]
        {
            TestHelpers.Event(channel, 5007, T0, "Defender configuration changed: Exclusions added", "Exclusions", "C:\\Tools"),
            TestHelpers.Event(channel, 1116, T0.AddMinutes(10), "Malware detected: TestThreat")
        };
        var hits = engine.Evaluate(events, "s", T0.AddHours(1));
        Assert.Contains(hits, f => f.RuleId == "LH-C008");
    }

    [Fact]
    public void Custom_rule_validation_reports_problems()
    {
        var rule = CustomRuleStore.CreateNew();
        rule.EventIds = Array.Empty<int>();
        rule.Channels = Array.Empty<string>();
        var errors = CustomRuleStore.Validate(rule);
        Assert.Contains(errors, e => e.Contains("event ID", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(errors, e => e.Contains("channel", StringComparison.OrdinalIgnoreCase));

        rule.EventIds = new[] { 4625 };
        rule.Channels = new[] { "Security" };
        rule.MessageRegex = "(";
        Assert.Contains(CustomRuleStore.Validate(rule), e => e.Contains("regular expression", StringComparison.OrdinalIgnoreCase));

        rule.MessageRegex = "failed";
        rule.Aggregation = new Aggregation { Threshold = 3, WindowMinutes = 10, GroupByProperty = 4 };
        Assert.Empty(CustomRuleStore.Validate(rule));
    }
}
