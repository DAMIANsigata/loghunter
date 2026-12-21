using System.Globalization;
using System.Text.Json;
using LogHunter.Core.Models;
using Microsoft.Data.Sqlite;

namespace LogHunter.Core.Data;

/// <summary>
/// Local SQLite storage with versioned schema migrations (PRAGMA user_version).
/// The database lives in %LOCALAPPDATA%\LogHunter\loghunter.db and never leaves the machine.
/// </summary>
public sealed class Database : IDisposable
{
    public const int LatestSchemaVersion = 2;

    private static readonly (int Version, string Sql)[] Migrations =
    {
        (1, @"
CREATE TABLE IF NOT EXISTS schema_migrations (
    version INTEGER PRIMARY KEY,
    applied_utc TEXT NOT NULL
);
CREATE TABLE IF NOT EXISTS scans (
    id TEXT PRIMARY KEY,
    started_utc TEXT NOT NULL,
    completed_utc TEXT NOT NULL,
    channels TEXT NOT NULL,
    events_scanned INTEGER NOT NULL DEFAULT 0,
    findings_count INTEGER NOT NULL DEFAULT 0,
    pro_included INTEGER NOT NULL DEFAULT 0,
    status TEXT NOT NULL,
    message TEXT
);
CREATE TABLE IF NOT EXISTS events (
    id INTEGER PRIMARY KEY AUTOINCREMENT,
    scan_id TEXT,
    channel TEXT NOT NULL,
    event_id INTEGER NOT NULL,
    level INTEGER NOT NULL,
    provider TEXT,
    time_created_utc TEXT NOT NULL,
    computer TEXT,
    record_id INTEGER NOT NULL,
    user_name TEXT,
    message TEXT,
    properties_json TEXT,
    raw_xml TEXT,
    UNIQUE(channel, record_id)
);
CREATE INDEX IF NOT EXISTS ix_events_time ON events(time_created_utc);
CREATE INDEX IF NOT EXISTS ix_events_eventid ON events(event_id);
CREATE TABLE IF NOT EXISTS findings (
    id INTEGER PRIMARY KEY AUTOINCREMENT,
    scan_id TEXT,
    kind TEXT NOT NULL DEFAULT 'rule',
    rule_id TEXT NOT NULL,
    rule_name TEXT NOT NULL,
    severity INTEGER NOT NULL,
    category TEXT,
    title TEXT NOT NULL,
    description TEXT,
    recommendation TEXT,
    mitre_json TEXT,
    first_seen_utc TEXT NOT NULL,
    last_seen_utc TEXT NOT NULL,
    event_count INTEGER NOT NULL DEFAULT 1,
    group_key TEXT,
    evidence_json TEXT,
    investigation_id TEXT,
    acknowledged INTEGER NOT NULL DEFAULT 0,
    created_utc TEXT NOT NULL
);
CREATE INDEX IF NOT EXISTS ix_findings_created ON findings(created_utc);
CREATE TABLE IF NOT EXISTS investigations (
    id TEXT PRIMARY KEY,
    title TEXT NOT NULL,
    status TEXT NOT NULL DEFAULT 'Open',
    severity INTEGER NOT NULL DEFAULT 2,
    notes TEXT,
    created_utc TEXT NOT NULL,
    updated_utc TEXT NOT NULL
);
CREATE TABLE IF NOT EXISTS investigation_findings (
    investigation_id TEXT NOT NULL,
    finding_id INTEGER NOT NULL,
    added_utc TEXT NOT NULL,
    PRIMARY KEY (investigation_id, finding_id)
);
CREATE TABLE IF NOT EXISTS monitoring_state (
    channel TEXT PRIMARY KEY,
    last_record_id INTEGER NOT NULL DEFAULT 0,
    last_time_utc TEXT NOT NULL
);
CREATE TABLE IF NOT EXISTS settings (
    key TEXT PRIMARY KEY,
    value TEXT NOT NULL
);
"),
        (2, @"
ALTER TABLE findings ADD COLUMN fingerprint TEXT NOT NULL DEFAULT '';
CREATE INDEX IF NOT EXISTS ix_findings_fingerprint ON findings(fingerprint);
CREATE INDEX IF NOT EXISTS ix_events_channel_time ON events(channel, time_created_utc);
CREATE INDEX IF NOT EXISTS ix_findings_scan ON findings(scan_id);
")
    };

    private readonly SqliteConnection _connection;
    private readonly object _gate = new();
    private bool _disposed;

    public string DatabasePath { get; }
    public int SchemaVersion { get; private set; }
    public string? MigrationBackupPath { get; private set; }

    public Database(string path)
    {
        DatabasePath = Path.GetFullPath(path);
        var dir = Path.GetDirectoryName(DatabasePath);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        _connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = DatabasePath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Cache = SqliteCacheMode.Private,
            Pooling = false
        }.ToString());
        _connection.Open();
        Execute("PRAGMA journal_mode=WAL;");
        Execute("PRAGMA synchronous=NORMAL;");
        Execute("PRAGMA foreign_keys=ON;");
        Migrate();
    }

    public static Database OpenDefault()
    {
        AppPaths.EnsureCreated();
        return new Database(AppPaths.DatabasePath);
    }

    /// <summary>Applies pending migrations in order. A backup copy of the previous database is kept.</summary>
    private void Migrate()
    {
        var current = GetUserVersion();
        if (current > LatestSchemaVersion)
        {
            throw new InvalidOperationException(
                $"The database schema (v{current}) is newer than this build supports (v{LatestSchemaVersion}). Update LogHunter or restore a backup.");
        }
        SchemaVersion = current;
        if (current == LatestSchemaVersion) return;

        if (current > 0 && File.Exists(DatabasePath))
        {
            var backup = $"{DatabasePath}.bak-v{current}";
            try
            {
                File.Copy(DatabasePath, backup, overwrite: true);
                MigrationBackupPath = backup;
            }
            catch (Exception ex)
            {
                Log.Warn("Could not create pre-migration backup: " + ex.Message);
            }
        }

        foreach (var migration in Migrations)
        {
            if (migration.Version <= current) continue;
            using var tx = _connection.BeginTransaction();
            using (var cmd = _connection.CreateCommand())
            {
                cmd.Transaction = tx;
                cmd.CommandText = migration.Sql;
                cmd.ExecuteNonQuery();
            }
            using (var cmd = _connection.CreateCommand())
            {
                cmd.Transaction = tx;
                cmd.CommandText = "INSERT OR REPLACE INTO schema_migrations(version, applied_utc) VALUES ($v, $t)";
                cmd.Parameters.AddWithValue("$v", migration.Version);
                cmd.Parameters.AddWithValue("$t", Iso(DateTime.UtcNow));
                cmd.ExecuteNonQuery();
            }
            using (var cmd = _connection.CreateCommand())
            {
                cmd.Transaction = tx;
                cmd.CommandText = $"PRAGMA user_version = {migration.Version};";
                cmd.ExecuteNonQuery();
            }
            tx.Commit();
            SchemaVersion = migration.Version;
            Log.Info($"Database migrated to schema v{migration.Version}");
        }
    }

    public int GetUserVersion()
    {
        lock (_gate)
        {
            using var cmd = _connection.CreateCommand();
            cmd.CommandText = "PRAGMA user_version;";
            return Convert.ToInt32(cmd.ExecuteScalar(), CultureInfo.InvariantCulture);
        }
    }

    private void Execute(string sql)
    {
        lock (_gate)
        {
            using var cmd = _connection.CreateCommand();
            cmd.CommandText = sql;
            cmd.ExecuteNonQuery();
        }
    }

    private static string Iso(DateTime dt) => dt.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture);

    private static DateTime ParseIso(string? text, DateTime fallback)
    {
        if (string.IsNullOrEmpty(text)) return fallback;
        return DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var dt)
            ? DateTime.SpecifyKind(dt, DateTimeKind.Utc)
            : fallback;
    }

    // ---------------------------------------------------------------- scans & events

    public void SaveScan(ScanResult scan)
    {
        lock (_gate)
        {
            using var cmd = _connection.CreateCommand();
            cmd.CommandText = @"INSERT OR REPLACE INTO scans(id, started_utc, completed_utc, channels, events_scanned, findings_count, pro_included, status, message)
VALUES ($id, $started, $completed, $channels, $events, $findings, $pro, $status, $message);";
            cmd.Parameters.AddWithValue("$id", scan.ScanId);
            cmd.Parameters.AddWithValue("$started", Iso(scan.StartedUtc));
            cmd.Parameters.AddWithValue("$completed", Iso(scan.CompletedUtc));
            cmd.Parameters.AddWithValue("$channels", string.Join(",", scan.Channels));
            cmd.Parameters.AddWithValue("$events", scan.EventsScanned);
            cmd.Parameters.AddWithValue("$findings", scan.FindingsCount);
            cmd.Parameters.AddWithValue("$pro", scan.ProFeaturesIncluded ? 1 : 0);
            cmd.Parameters.AddWithValue("$status", scan.Status);
            cmd.Parameters.AddWithValue("$message", scan.Warnings.Count > 0 ? string.Join(" | ", scan.Warnings) : (object)DBNull.Value);
            cmd.ExecuteNonQuery();
        }
    }

    public void UpdateScan(ScanResult scan)
    {
        lock (_gate)
        {
            using var cmd = _connection.CreateCommand();
            cmd.CommandText = @"UPDATE scans SET completed_utc=$completed, events_scanned=$events, findings_count=$findings, status=$status, message=$message WHERE id=$id;";
            cmd.Parameters.AddWithValue("$id", scan.ScanId);
            cmd.Parameters.AddWithValue("$completed", Iso(scan.CompletedUtc));
            cmd.Parameters.AddWithValue("$events", scan.EventsScanned);
            cmd.Parameters.AddWithValue("$findings", scan.FindingsCount);
            cmd.Parameters.AddWithValue("$status", scan.Status);
            cmd.Parameters.AddWithValue("$message", scan.Warnings.Count > 0 ? string.Join(" | ", scan.Warnings) : (object)DBNull.Value);
            cmd.ExecuteNonQuery();
        }
    }

    /// <summary>Stores events, ignoring records that were already captured (same channel + record id).</summary>
    public int SaveEvents(string scanId, IEnumerable<LogEvent> events)
    {
        var inserted = 0;
        lock (_gate)
        {
            using var tx = _connection.BeginTransaction();
            using var cmd = _connection.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandText = @"INSERT OR IGNORE INTO events(scan_id, channel, event_id, level, provider, time_created_utc, computer, record_id, user_name, message, properties_json, raw_xml)
VALUES ($scan, $channel, $event, $level, $provider, $time, $computer, $record, $user, $message, $props, $xml);";
            var pScan = cmd.Parameters.Add("$scan", SqliteType.Text);
            var pChannel = cmd.Parameters.Add("$channel", SqliteType.Text);
            var pEvent = cmd.Parameters.Add("$event", SqliteType.Integer);
            var pLevel = cmd.Parameters.Add("$level", SqliteType.Integer);
            var pProvider = cmd.Parameters.Add("$provider", SqliteType.Text);
            var pTime = cmd.Parameters.Add("$time", SqliteType.Text);
            var pComputer = cmd.Parameters.Add("$computer", SqliteType.Text);
            var pRecord = cmd.Parameters.Add("$record", SqliteType.Integer);
            var pUser = cmd.Parameters.Add("$user", SqliteType.Text);
            var pMessage = cmd.Parameters.Add("$message", SqliteType.Text);
            var pProps = cmd.Parameters.Add("$props", SqliteType.Text);
            var pXml = cmd.Parameters.Add("$xml", SqliteType.Text);
            foreach (var e in events)
            {
                pScan.Value = scanId;
                pChannel.Value = e.Channel;
                pEvent.Value = e.EventId;
                pLevel.Value = e.Level;
                pProvider.Value = e.Provider;
                pTime.Value = Iso(e.TimeCreatedUtc);
                pComputer.Value = e.Computer;
                pRecord.Value = e.RecordId;
                pUser.Value = (object?)e.UserName ?? DBNull.Value;
                pMessage.Value = e.Message;
                pProps.Value = JsonSerializer.Serialize(e.Properties, Json.Options);
                pXml.Value = e.RawXml ?? "";
                inserted += cmd.ExecuteNonQuery();
            }
            tx.Commit();
        }
        return inserted;
    }

    public List<LogEvent> QueryEvents(EventQuery q)
    {
        lock (_gate)
        {
            using var cmd = _connection.CreateCommand();
            var sql = "SELECT id, channel, event_id, level, provider, time_created_utc, computer, record_id, user_name, message, properties_json, raw_xml FROM events WHERE 1=1";
            if (!string.IsNullOrWhiteSpace(q.Channel)) { sql += " AND channel = $channel"; cmd.Parameters.AddWithValue("$channel", q.Channel); }
            if (q.EventId.HasValue) { sql += " AND event_id = $event"; cmd.Parameters.AddWithValue("$event", q.EventId.Value); }
            if (q.MinSeverityLevel.HasValue) { sql += " AND level = $level"; cmd.Parameters.AddWithValue("$level", q.MinSeverityLevel.Value); }
            if (q.FromUtc.HasValue) { sql += " AND time_created_utc >= $from"; cmd.Parameters.AddWithValue("$from", Iso(q.FromUtc.Value)); }
            if (q.ToUtc.HasValue) { sql += " AND time_created_utc <= $to"; cmd.Parameters.AddWithValue("$to", Iso(q.ToUtc.Value)); }
            if (!string.IsNullOrWhiteSpace(q.Text))
            {
                sql += " AND (message LIKE $text OR provider LIKE $text OR user_name LIKE $text OR CAST(event_id AS TEXT) = $exact)";
                cmd.Parameters.AddWithValue("$text", "%" + q.Text.Trim() + "%");
                cmd.Parameters.AddWithValue("$exact", q.Text.Trim());
            }
            sql += " ORDER BY time_created_utc DESC, id DESC LIMIT $limit";
            cmd.Parameters.AddWithValue("$limit", Math.Clamp(q.Limit, 1, 20000));
            cmd.CommandText = sql;
            var list = new List<LogEvent>();
            using var r = cmd.ExecuteReader();
            while (r.Read()) list.Add(MapEvent(r));
            return list;
        }
    }

    public List<string> GetEventChannels()
    {
        lock (_gate)
        {
            using var cmd = _connection.CreateCommand();
            cmd.CommandText = "SELECT DISTINCT channel FROM events ORDER BY channel;";
            var list = new List<string>();
            using var r = cmd.ExecuteReader();
            while (r.Read()) list.Add(r.GetString(0));
            return list;
        }
    }

    public int CountEvents(EventQuery q)
    {
        lock (_gate)
        {
            using var cmd = _connection.CreateCommand();
            var sql = "SELECT COUNT(*) FROM events WHERE 1=1";
            if (!string.IsNullOrWhiteSpace(q.Channel)) { sql += " AND channel = $channel"; cmd.Parameters.AddWithValue("$channel", q.Channel); }
            if (q.EventId.HasValue) { sql += " AND event_id = $event"; cmd.Parameters.AddWithValue("$event", q.EventId.Value); }
            if (q.MinSeverityLevel.HasValue) { sql += " AND level = $level"; cmd.Parameters.AddWithValue("$level", q.MinSeverityLevel.Value); }
            if (q.FromUtc.HasValue) { sql += " AND time_created_utc >= $from"; cmd.Parameters.AddWithValue("$from", Iso(q.FromUtc.Value)); }
            if (q.ToUtc.HasValue) { sql += " AND time_created_utc <= $to"; cmd.Parameters.AddWithValue("$to", Iso(q.ToUtc.Value)); }
            if (!string.IsNullOrWhiteSpace(q.Text))
            {
                sql += " AND (message LIKE $text OR provider LIKE $text OR user_name LIKE $text OR CAST(event_id AS TEXT) = $exact)";
                cmd.Parameters.AddWithValue("$text", "%" + q.Text.Trim() + "%");
                cmd.Parameters.AddWithValue("$exact", q.Text.Trim());
            }
            cmd.CommandText = sql;
            return Convert.ToInt32(cmd.ExecuteScalar(), CultureInfo.InvariantCulture);
        }
    }

    private static LogEvent MapEvent(SqliteDataReader r)
    {
        var props = new List<string>();
        var propsJson = r.IsDBNull(10) ? null : r.GetString(10);
        if (!string.IsNullOrEmpty(propsJson))
        {
            try { props = JsonSerializer.Deserialize<List<string>>(propsJson, Json.Options) ?? new List<string>(); }
            catch { props = new List<string>(); }
        }
        return new LogEvent
        {
            Id = r.GetInt64(0),
            Channel = r.GetString(1),
            EventId = r.GetInt32(2),
            Level = r.GetInt32(3),
            Provider = r.IsDBNull(4) ? "" : r.GetString(4),
            TimeCreatedUtc = ParseIso(r.IsDBNull(5) ? null : r.GetString(5), DateTime.UnixEpoch),
            Computer = r.IsDBNull(6) ? "" : r.GetString(6),
            RecordId = r.IsDBNull(7) ? 0 : r.GetInt64(7),
            UserName = r.IsDBNull(8) ? null : r.GetString(8),
            Message = r.IsDBNull(9) ? "" : r.GetString(9),
            Properties = props,
            RawXml = r.IsDBNull(11) ? null : r.GetString(11)
        };
    }

    // ---------------------------------------------------------------- findings

    public long SaveFinding(Finding f)
    {
        lock (_gate)
        {
            using var cmd = _connection.CreateCommand();
            cmd.CommandText = @"INSERT INTO findings(scan_id, kind, rule_id, rule_name, severity, category, title, description, recommendation, mitre_json,
first_seen_utc, last_seen_utc, event_count, group_key, evidence_json, investigation_id, acknowledged, created_utc, fingerprint)
VALUES ($scan, $kind, $rule, $ruleName, $sev, $cat, $title, $desc, $rec, $mitre, $first, $last, $count, $group, $evidence, $inv, $ack, $created, $fp);
SELECT last_insert_rowid();";
            BindFinding(cmd, f);
            var id = Convert.ToInt64(cmd.ExecuteScalar(), CultureInfo.InvariantCulture);
            f.Id = id;
            return id;
        }
    }

    public int SaveFindings(IEnumerable<Finding> findings)
    {
        var count = 0;
        lock (_gate)
        {
            using var tx = _connection.BeginTransaction();
            foreach (var f in findings)
            {
                if (string.IsNullOrEmpty(f.Fingerprint)) f.Fingerprint = "";
                using var cmd = _connection.CreateCommand();
                cmd.Transaction = tx;
                cmd.CommandText = @"INSERT INTO findings(scan_id, kind, rule_id, rule_name, severity, category, title, description, recommendation, mitre_json,
first_seen_utc, last_seen_utc, event_count, group_key, evidence_json, investigation_id, acknowledged, created_utc, fingerprint)
VALUES ($scan, $kind, $rule, $ruleName, $sev, $cat, $title, $desc, $rec, $mitre, $first, $last, $count, $group, $evidence, $inv, $ack, $created, $fp);
SELECT last_insert_rowid();";
                BindFinding(cmd, f);
                f.Id = Convert.ToInt64(cmd.ExecuteScalar(), CultureInfo.InvariantCulture);
                count++;
            }
            tx.Commit();
        }
        return count;
    }

    private static void BindFinding(SqliteCommand cmd, Finding f)
    {
        cmd.Parameters.AddWithValue("$scan", f.ScanId);
        cmd.Parameters.AddWithValue("$kind", f.Kind);
        cmd.Parameters.AddWithValue("$rule", f.RuleId);
        cmd.Parameters.AddWithValue("$ruleName", f.RuleName);
        cmd.Parameters.AddWithValue("$sev", (int)f.Severity);
        cmd.Parameters.AddWithValue("$cat", f.Category);
        cmd.Parameters.AddWithValue("$title", f.Title);
        cmd.Parameters.AddWithValue("$desc", f.Description);
        cmd.Parameters.AddWithValue("$rec", f.Recommendation);
        cmd.Parameters.AddWithValue("$mitre", JsonSerializer.Serialize(f.Mitre, Json.Options));
        cmd.Parameters.AddWithValue("$first", Iso(f.FirstSeenUtc));
        cmd.Parameters.AddWithValue("$last", Iso(f.LastSeenUtc));
        cmd.Parameters.AddWithValue("$count", f.EventCount);
        cmd.Parameters.AddWithValue("$group", (object?)f.GroupKey ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$evidence", JsonSerializer.Serialize(f.Evidence, Json.Options));
        cmd.Parameters.AddWithValue("$inv", (object?)f.InvestigationId ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$ack", f.Acknowledged ? 1 : 0);
        cmd.Parameters.AddWithValue("$created", Iso(f.CreatedUtc));
        cmd.Parameters.AddWithValue("$fp", f.Fingerprint ?? "");
    }

    public bool FindingExistsByFingerprint(string fingerprint)
    {
        if (string.IsNullOrEmpty(fingerprint)) return false;
        lock (_gate)
        {
            using var cmd = _connection.CreateCommand();
            cmd.CommandText = "SELECT 1 FROM findings WHERE fingerprint = $fp LIMIT 1;";
            cmd.Parameters.AddWithValue("$fp", fingerprint);
            return cmd.ExecuteScalar() != null;
        }
    }

    public List<Finding> QueryFindings(FindingQuery q)
    {
        lock (_gate)
        {
            using var cmd = _connection.CreateCommand();
            var sql = "SELECT " + FindingColumns + " FROM findings WHERE 1=1";
            if (q.MinSeverity.HasValue) { sql += " AND severity >= $sev"; cmd.Parameters.AddWithValue("$sev", (int)q.MinSeverity.Value); }
            if (!string.IsNullOrWhiteSpace(q.Category)) { sql += " AND category = $cat"; cmd.Parameters.AddWithValue("$cat", q.Category); }
            if (!string.IsNullOrWhiteSpace(q.RuleId)) { sql += " AND rule_id = $rule"; cmd.Parameters.AddWithValue("$rule", q.RuleId); }
            if (!string.IsNullOrWhiteSpace(q.ScanId)) { sql += " AND scan_id = $scan"; cmd.Parameters.AddWithValue("$scan", q.ScanId); }
            if (!q.IncludeAcknowledged) { sql += " AND acknowledged = 0"; }
            if (!string.IsNullOrWhiteSpace(q.Text))
            {
                sql += " AND (title LIKE $text OR rule_name LIKE $text OR description LIKE $text OR group_key LIKE $text)";
                cmd.Parameters.AddWithValue("$text", "%" + q.Text.Trim() + "%");
            }
            sql += " ORDER BY severity DESC, last_seen_utc DESC, id DESC LIMIT $limit";
            cmd.Parameters.AddWithValue("$limit", Math.Clamp(q.Limit, 1, 5000));
            cmd.CommandText = sql;
            var list = new List<Finding>();
            using var r = cmd.ExecuteReader();
            while (r.Read()) list.Add(MapFinding(r));
            return list;
        }
    }

    public const string FindingColumns = "id, scan_id, kind, rule_id, rule_name, severity, category, title, description, recommendation, mitre_json, first_seen_utc, last_seen_utc, event_count, group_key, evidence_json, investigation_id, acknowledged, created_utc, fingerprint";

    private static Finding MapFinding(SqliteDataReader r)
    {
        var finding = new Finding
        {
            Id = r.GetInt64(0),
            ScanId = r.IsDBNull(1) ? "" : r.GetString(1),
            Kind = r.IsDBNull(2) ? "rule" : r.GetString(2),
            RuleId = r.GetString(3),
            RuleName = r.GetString(4),
            Severity = (Severity)r.GetInt32(5),
            Category = r.IsDBNull(6) ? "" : r.GetString(6),
            Title = r.GetString(7),
            Description = r.IsDBNull(8) ? "" : r.GetString(8),
            Recommendation = r.IsDBNull(9) ? "" : r.GetString(9),
            FirstSeenUtc = ParseIso(r.IsDBNull(11) ? null : r.GetString(11), DateTime.UnixEpoch),
            LastSeenUtc = ParseIso(r.IsDBNull(12) ? null : r.GetString(12), DateTime.UnixEpoch),
            EventCount = r.GetInt32(13),
            GroupKey = r.IsDBNull(14) ? null : r.GetString(14),
            InvestigationId = r.IsDBNull(16) ? null : r.GetString(16),
            Acknowledged = r.GetInt32(17) != 0,
            CreatedUtc = ParseIso(r.IsDBNull(18) ? null : r.GetString(18), DateTime.UnixEpoch),
            Fingerprint = r.IsDBNull(19) ? "" : r.GetString(19)
        };
        try { finding.Mitre = JsonSerializer.Deserialize<string[]>(r.IsDBNull(10) ? "[]" : r.GetString(10), Json.Options) ?? Array.Empty<string>(); }
        catch { finding.Mitre = Array.Empty<string>(); }
        try { finding.Evidence = JsonSerializer.Deserialize<List<EvidenceEvent>>(r.IsDBNull(15) ? "[]" : r.GetString(15), Json.Options) ?? new List<EvidenceEvent>(); }
        catch { finding.Evidence = new List<EvidenceEvent>(); }
        return finding;
    }

    public Finding? GetFinding(long id)
    {
        lock (_gate)
        {
            using var cmd = _connection.CreateCommand();
            cmd.CommandText = "SELECT " + FindingColumns + " FROM findings WHERE id = $id;";
            cmd.Parameters.AddWithValue("$id", id);
            using var r = cmd.ExecuteReader();
            return r.Read() ? MapFinding(r) : null;
        }
    }

    public void SetFindingAcknowledged(long id, bool acknowledged)
    {
        lock (_gate)
        {
            using var cmd = _connection.CreateCommand();
            cmd.CommandText = "UPDATE findings SET acknowledged = $ack WHERE id = $id;";
            cmd.Parameters.AddWithValue("$ack", acknowledged ? 1 : 0);
            cmd.Parameters.AddWithValue("$id", id);
            cmd.ExecuteNonQuery();
        }
    }

    // ---------------------------------------------------------------- investigations

    public List<Investigation> GetInvestigations()
    {
        lock (_gate)
        {
            using var cmd = _connection.CreateCommand();
            cmd.CommandText = "SELECT id, title, status, severity, notes, created_utc, updated_utc FROM investigations ORDER BY updated_utc DESC;";
            var list = new List<Investigation>();
            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                list.Add(new Investigation
                {
                    Id = r.GetString(0),
                    Title = r.GetString(1),
                    Status = r.GetString(2),
                    Severity = (Severity)r.GetInt32(3),
                    Notes = r.IsDBNull(4) ? "" : r.GetString(4),
                    CreatedUtc = ParseIso(r.GetString(5), DateTime.UnixEpoch),
                    UpdatedUtc = ParseIso(r.GetString(6), DateTime.UnixEpoch)
                });
            }
            return list;
        }
    }

    public Investigation CreateInvestigation(string title, Severity severity)
    {
        var inv = new Investigation
        {
            Id = "INV-" + DateTime.UtcNow.ToString("yyyyMMdd", CultureInfo.InvariantCulture) + "-" + Guid.NewGuid().ToString("N")[..6].ToUpperInvariant(),
            Title = title,
            Status = "Open",
            Severity = severity,
            Notes = "",
            CreatedUtc = DateTime.UtcNow,
            UpdatedUtc = DateTime.UtcNow
        };
        lock (_gate)
        {
            using var cmd = _connection.CreateCommand();
            cmd.CommandText = "INSERT INTO investigations(id, title, status, severity, notes, created_utc, updated_utc) VALUES ($id, $title, $status, $sev, $notes, $c, $u);";
            cmd.Parameters.AddWithValue("$id", inv.Id);
            cmd.Parameters.AddWithValue("$title", inv.Title);
            cmd.Parameters.AddWithValue("$status", inv.Status);
            cmd.Parameters.AddWithValue("$sev", (int)inv.Severity);
            cmd.Parameters.AddWithValue("$notes", inv.Notes);
            cmd.Parameters.AddWithValue("$c", Iso(inv.CreatedUtc));
            cmd.Parameters.AddWithValue("$u", Iso(inv.UpdatedUtc));
            cmd.ExecuteNonQuery();
        }
        return inv;
    }

    public void UpdateInvestigation(Investigation inv)
    {
        inv.UpdatedUtc = DateTime.UtcNow;
        lock (_gate)
        {
            using var cmd = _connection.CreateCommand();
            cmd.CommandText = "UPDATE investigations SET title=$title, status=$status, severity=$sev, notes=$notes, updated_utc=$u WHERE id=$id;";
            cmd.Parameters.AddWithValue("$id", inv.Id);
            cmd.Parameters.AddWithValue("$title", inv.Title);
            cmd.Parameters.AddWithValue("$status", inv.Status);
            cmd.Parameters.AddWithValue("$sev", (int)inv.Severity);
            cmd.Parameters.AddWithValue("$notes", inv.Notes);
            cmd.Parameters.AddWithValue("$u", Iso(inv.UpdatedUtc));
            cmd.ExecuteNonQuery();
        }
    }

    public void DeleteInvestigation(string id)
    {
        lock (_gate)
        {
            using var tx = _connection.BeginTransaction();
            using (var cmd = _connection.CreateCommand())
            {
                cmd.Transaction = tx;
                cmd.CommandText = "DELETE FROM investigation_findings WHERE investigation_id=$id; UPDATE findings SET investigation_id=NULL WHERE investigation_id=$id; DELETE FROM investigations WHERE id=$id;";
                cmd.Parameters.AddWithValue("$id", id);
                cmd.ExecuteNonQuery();
            }
            tx.Commit();
        }
    }

    public void AddFindingToInvestigation(string investigationId, long findingId)
    {
        lock (_gate)
        {
            using var tx = _connection.BeginTransaction();
            using (var cmd = _connection.CreateCommand())
            {
                cmd.Transaction = tx;
                cmd.CommandText = "INSERT OR IGNORE INTO investigation_findings(investigation_id, finding_id, added_utc) VALUES ($i, $f, $t);";
                cmd.Parameters.AddWithValue("$i", investigationId);
                cmd.Parameters.AddWithValue("$f", findingId);
                cmd.Parameters.AddWithValue("$t", Iso(DateTime.UtcNow));
                cmd.ExecuteNonQuery();
            }
            using (var cmd = _connection.CreateCommand())
            {
                cmd.Transaction = tx;
                cmd.CommandText = "UPDATE findings SET investigation_id=$i WHERE id=$f; UPDATE investigations SET updated_utc=$t WHERE id=$i;";
                cmd.Parameters.AddWithValue("$i", investigationId);
                cmd.Parameters.AddWithValue("$f", findingId);
                cmd.Parameters.AddWithValue("$t", Iso(DateTime.UtcNow));
                cmd.ExecuteNonQuery();
            }
            tx.Commit();
        }
    }

    public void RemoveFindingFromInvestigation(long findingId)
    {
        lock (_gate)
        {
            using var cmd = _connection.CreateCommand();
            cmd.CommandText = "UPDATE findings SET investigation_id = NULL WHERE id = $f; DELETE FROM investigation_findings WHERE finding_id = $f;";
            cmd.Parameters.AddWithValue("$f", findingId);
            cmd.ExecuteNonQuery();
        }
    }

    public List<Finding> GetInvestigationFindings(string investigationId)
    {
        lock (_gate)
        {
            using var cmd = _connection.CreateCommand();
            cmd.CommandText = "SELECT " + FindingColumns + " FROM findings WHERE investigation_id = $i ORDER BY severity DESC, last_seen_utc DESC;";
            cmd.Parameters.AddWithValue("$i", investigationId);
            var list = new List<Finding>();
            using var r = cmd.ExecuteReader();
            while (r.Read()) list.Add(MapFinding(r));
            return list;
        }
    }

    // ---------------------------------------------------------------- monitoring state & settings

    public Dictionary<string, (long LastRecordId, DateTime LastTimeUtc)> GetMonitoringState()
    {
        lock (_gate)
        {
            using var cmd = _connection.CreateCommand();
            cmd.CommandText = "SELECT channel, last_record_id, last_time_utc FROM monitoring_state;";
            var map = new Dictionary<string, (long, DateTime)>(StringComparer.OrdinalIgnoreCase);
            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                map[r.GetString(0)] = (r.GetInt64(1), ParseIso(r.GetString(2), DateTime.UnixEpoch));
            }
            return map;
        }
    }

    public void SetMonitoringState(string channel, long lastRecordId, DateTime lastTimeUtc)
    {
        lock (_gate)
        {
            using var cmd = _connection.CreateCommand();
            cmd.CommandText = "INSERT INTO monitoring_state(channel, last_record_id, last_time_utc) VALUES ($c, $r, $t) ON CONFLICT(channel) DO UPDATE SET last_record_id=$r, last_time_utc=$t;";
            cmd.Parameters.AddWithValue("$c", channel);
            cmd.Parameters.AddWithValue("$r", lastRecordId);
            cmd.Parameters.AddWithValue("$t", Iso(lastTimeUtc));
            cmd.ExecuteNonQuery();
        }
    }

    public string? GetSetting(string key)
    {
        lock (_gate)
        {
            using var cmd = _connection.CreateCommand();
            cmd.CommandText = "SELECT value FROM settings WHERE key = $k;";
            cmd.Parameters.AddWithValue("$k", key);
            return cmd.ExecuteScalar() as string;
        }
    }

    public void SetSetting(string key, string value)
    {
        lock (_gate)
        {
            using var cmd = _connection.CreateCommand();
            cmd.CommandText = "INSERT INTO settings(key, value) VALUES ($k, $v) ON CONFLICT(key) DO UPDATE SET value=$v;";
            cmd.Parameters.AddWithValue("$k", key);
            cmd.Parameters.AddWithValue("$v", value);
            cmd.ExecuteNonQuery();
        }
    }

    // ---------------------------------------------------------------- statistics & maintenance

    public DashboardStats GetStats()
    {
        lock (_gate)
        {
            var stats = new DashboardStats();
            using (var cmd = _connection.CreateCommand())
            {
                cmd.CommandText = @"SELECT
 (SELECT COUNT(*) FROM events),
 (SELECT COUNT(*) FROM findings),
 (SELECT COUNT(*) FROM findings WHERE severity = 4),
 (SELECT COUNT(*) FROM findings WHERE severity = 3),
 (SELECT COUNT(*) FROM findings WHERE severity = 2),
 (SELECT COUNT(*) FROM findings WHERE severity = 1),
 (SELECT COUNT(*) FROM findings WHERE severity = 0),
 (SELECT MAX(completed_utc) FROM scans),
 (SELECT COUNT(*) FROM scans),
 (SELECT COUNT(*) FROM investigations WHERE status <> 'Closed'),
 (SELECT COUNT(*) FROM events WHERE time_created_utc >= $day);";
                cmd.Parameters.AddWithValue("$day", Iso(DateTime.UtcNow.AddDays(-1)));
                using var r = cmd.ExecuteReader();
                if (r.Read())
                {
                    stats.TotalEvents = r.GetInt32(0);
                    stats.TotalFindings = r.GetInt32(1);
                    stats.Critical = r.GetInt32(2);
                    stats.High = r.GetInt32(3);
                    stats.Medium = r.GetInt32(4);
                    stats.Low = r.GetInt32(5);
                    stats.Info = r.GetInt32(6);
                    stats.LastScanUtc = r.IsDBNull(7) ? null : ParseIso(r.GetString(7), DateTime.UnixEpoch);
                    stats.ScanCount = r.GetInt32(8);
                    stats.OpenInvestigations = r.GetInt32(9);
                    stats.EventsLast24h = r.GetInt32(10);
                }
            }
            return stats;
        }
    }

    public sealed class ScanSummary
    {
        public string Id { get; set; } = "";
        public DateTime StartedUtc { get; set; }
        public DateTime CompletedUtc { get; set; }
        public string Channels { get; set; } = "";
        public int EventsScanned { get; set; }
        public int FindingsCount { get; set; }
        public bool ProIncluded { get; set; }
        public string Status { get; set; } = "";
        public string? Message { get; set; }
    }

    public ScanSummary? GetLastScan()
    {
        lock (_gate)
        {
            using var cmd = _connection.CreateCommand();
            cmd.CommandText = "SELECT id, started_utc, completed_utc, channels, events_scanned, findings_count, pro_included, status, message FROM scans ORDER BY completed_utc DESC LIMIT 1;";
            using var r = cmd.ExecuteReader();
            if (!r.Read()) return null;
            return new ScanSummary
            {
                Id = r.GetString(0),
                StartedUtc = ParseIso(r.GetString(1), DateTime.UnixEpoch),
                CompletedUtc = ParseIso(r.GetString(2), DateTime.UnixEpoch),
                Channels = r.IsDBNull(3) ? "" : r.GetString(3),
                EventsScanned = r.GetInt32(4),
                FindingsCount = r.GetInt32(5),
                ProIncluded = r.GetInt32(6) != 0,
                Status = r.GetString(7),
                Message = r.IsDBNull(8) ? null : r.GetString(8)
            };
        }
    }

    public int PruneOldEvents(DateTime cutoffUtc)
    {
        lock (_gate)
        {
            using var cmd = _connection.CreateCommand();
            cmd.CommandText = "DELETE FROM events WHERE time_created_utc < $cutoff;";
            cmd.Parameters.AddWithValue("$cutoff", Iso(cutoffUtc));
            return cmd.ExecuteNonQuery();
        }
    }

    public int PruneFindings(int keepDays)
    {
        lock (_gate)
        {
            using var cmd = _connection.CreateCommand();
            cmd.CommandText = "DELETE FROM findings WHERE created_utc < $cutoff AND investigation_id IS NULL;";
            cmd.Parameters.AddWithValue("$cutoff", Iso(DateTime.UtcNow.AddDays(-keepDays)));
            return cmd.ExecuteNonQuery();
        }
    }

    /// <summary>Removes all captured events, findings, investigations and scans (settings are kept).</summary>
    public void ClearCapturedData()
    {
        lock (_gate)
        {
            using var cmd = _connection.CreateCommand();
            cmd.CommandText = "DELETE FROM investigation_findings; DELETE FROM findings; DELETE FROM investigations; DELETE FROM events; DELETE FROM scans; DELETE FROM monitoring_state;";
            cmd.ExecuteNonQuery();
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        try { _connection.Close(); } catch { }
        _connection.Dispose();
    }
}
