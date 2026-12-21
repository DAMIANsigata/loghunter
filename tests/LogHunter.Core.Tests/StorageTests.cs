using System.Text;
using LogHunter.Core;
using LogHunter.Core.Data;
using LogHunter.Core.Models;
using Microsoft.Data.Sqlite;

namespace LogHunter.Core.Tests;

public class StorageTests : IDisposable
{
    private readonly string _tempDir;
    private readonly string _dbPath;

    public StorageTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "loghunter-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDir);
        _dbPath = Path.Combine(_tempDir, "loghunter.db");
        AppPaths.SetDataDirectory(_tempDir);
    }

    public void Dispose()
    {
        AppPaths.SetDataDirectory(null);
        SqliteConnection.ClearAllPools();
        try { Directory.Delete(_tempDir, recursive: true); } catch { }
    }

    [Fact]
    public void Fresh_database_is_migrated_to_the_latest_schema()
    {
        using var db = new Database(_dbPath);
        Assert.Equal(Database.LatestSchemaVersion, db.SchemaVersion);
        Assert.Equal(Database.LatestSchemaVersion, db.GetUserVersion());
    }

    [Fact]
    public void Version_1_database_is_upgraded_to_version_2_with_a_backup()
    {
        // Build a v1 database by hand (schema of the first release).
        using (var conn = new SqliteConnection($"Data Source={_dbPath};Pooling=False"))
        {
            conn.Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = @"
CREATE TABLE schema_migrations (version INTEGER PRIMARY KEY, applied_utc TEXT NOT NULL);
CREATE TABLE scans (id TEXT PRIMARY KEY, started_utc TEXT NOT NULL, completed_utc TEXT NOT NULL, channels TEXT NOT NULL, events_scanned INTEGER NOT NULL DEFAULT 0, findings_count INTEGER NOT NULL DEFAULT 0, pro_included INTEGER NOT NULL DEFAULT 0, status TEXT NOT NULL, message TEXT);
CREATE TABLE events (id INTEGER PRIMARY KEY AUTOINCREMENT, scan_id TEXT, channel TEXT NOT NULL, event_id INTEGER NOT NULL, level INTEGER NOT NULL, provider TEXT, time_created_utc TEXT NOT NULL, computer TEXT, record_id INTEGER NOT NULL, user_name TEXT, message TEXT, properties_json TEXT, raw_xml TEXT, UNIQUE(channel, record_id));
CREATE TABLE findings (id INTEGER PRIMARY KEY AUTOINCREMENT, scan_id TEXT, kind TEXT NOT NULL DEFAULT 'rule', rule_id TEXT NOT NULL, rule_name TEXT NOT NULL, severity INTEGER NOT NULL, category TEXT, title TEXT NOT NULL, description TEXT, recommendation TEXT, mitre_json TEXT, first_seen_utc TEXT NOT NULL, last_seen_utc TEXT NOT NULL, event_count INTEGER NOT NULL DEFAULT 1, group_key TEXT, evidence_json TEXT, investigation_id TEXT, acknowledged INTEGER NOT NULL DEFAULT 0, created_utc TEXT NOT NULL);
CREATE TABLE investigations (id TEXT PRIMARY KEY, title TEXT NOT NULL, status TEXT NOT NULL DEFAULT 'Open', severity INTEGER NOT NULL DEFAULT 2, notes TEXT, created_utc TEXT NOT NULL, updated_utc TEXT NOT NULL);
CREATE TABLE investigation_findings (investigation_id TEXT NOT NULL, finding_id INTEGER NOT NULL, added_utc TEXT NOT NULL, PRIMARY KEY (investigation_id, finding_id));
CREATE TABLE monitoring_state (channel TEXT PRIMARY KEY, last_record_id INTEGER NOT NULL DEFAULT 0, last_time_utc TEXT NOT NULL);
CREATE TABLE settings (key TEXT PRIMARY KEY, value TEXT NOT NULL);
INSERT INTO findings(scan_id, kind, rule_id, rule_name, severity, title, first_seen_utc, last_seen_utc, event_count, created_utc) VALUES ('s', 'rule', 'LH-F001', 'Failed logon', 1, 'old finding', '2026-01-01T00:00:00.000Z', '2026-01-01T00:00:00.000Z', 1, '2026-01-01T00:00:00.000Z');
INSERT INTO schema_migrations(version, applied_utc) VALUES (1, '2026-01-01T00:00:00.000Z');
PRAGMA user_version = 1;";
            cmd.ExecuteNonQuery();
        }

        using (var db = new Database(_dbPath))
        {
            Assert.Equal(2, db.SchemaVersion);
            Assert.NotNull(db.MigrationBackupPath);
            Assert.True(File.Exists(db.MigrationBackupPath!));
            var findings = db.QueryFindings(new FindingQuery());
            var old = Assert.Single(findings);
            Assert.Equal("old finding", old.Title);
            Assert.Equal("", old.Fingerprint);
        }
    }

    [Fact]
    public void Events_are_deduplicated_by_channel_and_record_id()
    {
        using var db = new Database(_dbPath);
        var t = new DateTime(2026, 2, 1, 8, 0, 0, DateTimeKind.Utc);
        var events = new List<LogEvent>
        {
            TestHelpers.Event("System", 7045, t, "first") ,
            TestHelpers.Event("System", 7045, t.AddMinutes(1), "second"),
            TestHelpers.Event("Application", 1000, t.AddMinutes(2), "third")
        };
        events[0].RecordId = 101; events[1].RecordId = 102; events[2].RecordId = 101;

        Assert.Equal(3, db.SaveEvents("scan-1", events));
        Assert.Equal(0, db.SaveEvents("scan-2", events));
        Assert.Equal(0, db.SaveEvents("scan-3", new[] { events[0] }));
        var extra = events[0];
        extra.RecordId = 103;
        Assert.Equal(1, db.SaveEvents("scan-4", new[] { extra }));
        Assert.Equal(4, db.QueryEvents(new EventQuery { Limit = 100 }).Count);
    }

    [Fact]
    public void Findings_can_be_stored_queried_acknowledged_and_grouped_into_investigations()
    {
        using var db = new Database(_dbPath);
        var finding = new Finding
        {
            ScanId = "scan-1", Kind = "rule", RuleId = "LH-P001", RuleName = "Repeated failed logons for one account", Severity = Severity.High,
            Category = "Authentication", Title = "Repeated failed logons for bob", Description = "d", Recommendation = "r", Mitre = new[] { "T1110" },
            FirstSeenUtc = DateTime.UtcNow.AddMinutes(-30), LastSeenUtc = DateTime.UtcNow, EventCount = 7, GroupKey = "bob",
            Evidence = new List<EvidenceEvent> { new() { Channel = "Security", RecordId = 1, EventId = 4625, TimeUtc = DateTime.UtcNow, Snippet = "failed" } },
            CreatedUtc = DateTime.UtcNow, Fingerprint = "fp-1"
        };
        var id = db.SaveFinding(finding);
        Assert.True(id > 0);
        Assert.True(db.FindingExistsByFingerprint("fp-1"));

        var loaded = db.GetFinding(id)!;
        Assert.Equal(Severity.High, loaded.Severity);
        Assert.Equal(7, loaded.EventCount);
        Assert.Single(loaded.Evidence);
        Assert.Equal("T1110", loaded.Mitre[0]);

        Assert.Single(db.QueryFindings(new FindingQuery { MinSeverity = Severity.High }));
        Assert.Empty(db.QueryFindings(new FindingQuery { MinSeverity = Severity.Critical }));

        db.SetFindingAcknowledged(id, true);
        Assert.Empty(db.QueryFindings(new FindingQuery { IncludeAcknowledged = false }));
        db.SetFindingAcknowledged(id, false);
        Assert.Single(db.QueryFindings(new FindingQuery { IncludeAcknowledged = false }));

        var inv = db.CreateInvestigation("Suspicious logons", Severity.High);
        db.AddFindingToInvestigation(inv.Id, id);
        Assert.Single(db.GetInvestigationFindings(inv.Id));
        Assert.Equal(1, db.GetStats().OpenInvestigations);
        Assert.Equal(inv.Id, db.GetFinding(id)!.InvestigationId);

        db.UpdateInvestigation(new Investigation { Id = inv.Id, Title = "Closed case", Status = "Closed", Severity = Severity.Medium, Notes = "done" });
        Assert.Equal("Closed", db.GetInvestigations().Single().Status);
        Assert.Equal(0, db.GetStats().OpenInvestigations);

        db.DeleteInvestigation(inv.Id);
        Assert.Empty(db.GetInvestigations());
        Assert.Null(db.GetFinding(id)!.InvestigationId);
    }

    [Fact]
    public void Settings_monitoring_state_and_statistics_round_trip()
    {
        using var db = new Database(_dbPath);
        var settings = new SettingsStore(db);
        Assert.Equal(new[] { "System", "Application", "Security" }, settings.Channels);
        settings.Channels = new[] { "System", "Security" };
        settings.MaxEventsPerChannel = 1234;
        settings.UpdateChannel = "beta";
        settings.RetentionDays = 7;
        Assert.Equal(new[] { "System", "Security" }, new SettingsStore(db).Channels);
        Assert.Equal(1234, settings.MaxEventsPerChannel);
        Assert.Equal("beta", settings.UpdateChannel);
        Assert.False(settings.MonitoringEnabled);
        settings.MonitoringEnabled = true;
        Assert.True(settings.MonitoringEnabled);

        db.SetMonitoringState("Security", 424242, new DateTime(2026, 2, 1, 0, 0, 0, DateTimeKind.Utc));
        var state = db.GetMonitoringState();
        Assert.Equal(424242, state["Security"].LastRecordId);

        var stats = db.GetStats();
        Assert.Equal(0, stats.TotalEvents);
        Assert.Equal(100, stats.HealthScore);
    }

    [Fact]
    public void Pruning_removes_old_events_and_old_unlinked_findings()
    {
        using var db = new Database(_dbPath);
        var old = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var recent = DateTime.UtcNow;
        db.SaveEvents("s", new[]
        {
            TestHelpers.Event("System", 1, old, "old"),
            TestHelpers.Event("System", 1, recent, "new")
        });
        Assert.Equal(1, db.PruneOldEvents(DateTime.UtcNow.AddDays(-30)));

        db.SaveFinding(new Finding { RuleId = "R", RuleName = "R", Title = "old", FirstSeenUtc = old, LastSeenUtc = old, CreatedUtc = old, Fingerprint = "f1" });
        db.SaveFinding(new Finding { RuleId = "R", RuleName = "R", Title = "new", FirstSeenUtc = recent, LastSeenUtc = recent, CreatedUtc = recent, Fingerprint = "f2" });
        Assert.Equal(1, db.PruneFindings(30));
        Assert.Equal("new", db.QueryFindings(new FindingQuery()).Single().Title);
    }

    [Fact]
    public void Opening_a_database_from_a_newer_schema_fails_with_a_clear_message()
    {
        using (var conn = new SqliteConnection($"Data Source={_dbPath};Pooling=False"))
        {
            conn.Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "PRAGMA user_version = 99;";
            cmd.ExecuteNonQuery();
        }
        var ex = Assert.Throws<InvalidOperationException>(() => new Database(_dbPath));
        Assert.Contains("v99", ex.Message);
    }
}
