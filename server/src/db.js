import fs from 'node:fs';
import path from 'node:path';
import { DatabaseSync } from 'node:sqlite';

const MIGRATIONS = [
  `CREATE TABLE IF NOT EXISTS licenses (
    id TEXT PRIMARY KEY,
    key_hash TEXT NOT NULL UNIQUE,
    license_key TEXT NOT NULL,
    key_mask TEXT NOT NULL,
    plan TEXT NOT NULL,
    status TEXT NOT NULL DEFAULT 'active',
    email TEXT,
    source TEXT NOT NULL,
    source_ref TEXT,
    subscription_id TEXT,
    expires_at INTEGER,
    max_devices INTEGER NOT NULL DEFAULT 2,
    note TEXT,
    created_at INTEGER NOT NULL,
    updated_at INTEGER NOT NULL
  );
  CREATE UNIQUE INDEX IF NOT EXISTS ix_licenses_source ON licenses(source, source_ref) WHERE source_ref IS NOT NULL;
  CREATE INDEX IF NOT EXISTS ix_licenses_subscription ON licenses(subscription_id);
  CREATE TABLE IF NOT EXISTS activations (
    id INTEGER PRIMARY KEY AUTOINCREMENT,
    license_id TEXT NOT NULL,
    device_id TEXT NOT NULL,
    device_name TEXT,
    app_version TEXT,
    os TEXT,
    first_seen INTEGER NOT NULL,
    last_seen INTEGER NOT NULL,
    UNIQUE(license_id, device_id)
  );
  CREATE INDEX IF NOT EXISTS ix_activations_license ON activations(license_id);
  CREATE TABLE IF NOT EXISTS audit_log (
    id INTEGER PRIMARY KEY AUTOINCREMENT,
    at INTEGER NOT NULL,
    type TEXT NOT NULL,
    ref TEXT,
    detail TEXT
  );
  CREATE TABLE IF NOT EXISTS webhook_log (
    id INTEGER PRIMARY KEY AUTOINCREMENT,
    at INTEGER NOT NULL,
    provider TEXT NOT NULL,
    event_id TEXT,
    event_type TEXT,
    status INTEGER,
    note TEXT
  );
  CREATE TABLE IF NOT EXISTS schema_migrations (
    version INTEGER PRIMARY KEY,
    applied_at INTEGER NOT NULL
  );`
];

export function openDb(dbPath) {
  if (dbPath !== ':memory:') {
    fs.mkdirSync(path.dirname(dbPath), { recursive: true });
  }
  const db = new DatabaseSync(dbPath);
  db.exec('PRAGMA journal_mode = WAL;');
  db.exec('PRAGMA foreign_keys = ON;');
  db.exec('PRAGMA busy_timeout = 5000;');
  migrate(db);
  return db;
}

function migrate(db) {
  const current = db.prepare('PRAGMA user_version').get().user_version ?? 0;
  for (let i = 0; i < MIGRATIONS.length; i++) {
    const version = i + 1;
    if (version <= current) continue;
    db.exec('BEGIN');
    try {
      db.exec(MIGRATIONS[i]);
      db.prepare('INSERT OR REPLACE INTO schema_migrations(version, applied_at) VALUES (?, ?)').run(version, Math.floor(Date.now() / 1000));
      db.exec(`PRAGMA user_version = ${version}`);
      db.exec('COMMIT');
    } catch (err) {
      db.exec('ROLLBACK');
      throw err;
    }
  }
}

const now = () => Math.floor(Date.now() / 1000);

export function createStore(db) {
  const stmt = (sql) => db.prepare(sql);

  return {
    db,
    now,

    audit(type, ref, detail) {
      try {
        stmt('INSERT INTO audit_log(at, type, ref, detail) VALUES (?, ?, ?, ?)').run(now(), type, ref ?? null, detail ? JSON.stringify(detail) : null);
      } catch {
        // auditing must never break a request
      }
    },

    logWebhook(provider, eventId, eventType, status, note) {
      try {
        stmt('INSERT INTO webhook_log(at, provider, event_id, event_type, status, note) VALUES (?, ?, ?, ?, ?, ?)').run(now(), provider, eventId ?? null, eventType ?? null, status, note ?? null);
      } catch {
        // ignore
      }
    },

    findLicenseByKeyHash(hash) {
      return stmt('SELECT * FROM licenses WHERE key_hash = ?').get(hash) ?? null;
    },

    findLicenseById(id) {
      return stmt('SELECT * FROM licenses WHERE id = ?').get(id) ?? null;
    },

    findLicenseBySource(source, sourceRef) {
      return stmt('SELECT * FROM licenses WHERE source = ? AND source_ref = ?').get(source, sourceRef) ?? null;
    },

    findLicenseBySubscription(subscriptionId) {
      return stmt('SELECT * FROM licenses WHERE subscription_id = ? ORDER BY created_at ASC LIMIT 1').get(subscriptionId) ?? null;
    },

    insertLicense(l) {
      stmt(`INSERT INTO licenses(id, key_hash, license_key, key_mask, plan, status, email, source, source_ref, subscription_id, expires_at, max_devices, note, created_at, updated_at)
            VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?)`).run(
        l.id, l.keyHash, l.licenseKey, l.keyMask, l.plan, l.status ?? 'active', l.email ?? null, l.source, l.sourceRef ?? null,
        l.subscriptionId ?? null, l.expiresAt ?? null, l.maxDevices ?? 2, l.note ?? null, now(), now());
      return this.findLicenseById(l.id);
    },

    setStatus(id, status, note) {
      const license = this.findLicenseById(id);
      if (!license) return null;
      const newNote = note ? `${license.note ? license.note + ' | ' : ''}${note}` : license.note;
      stmt('UPDATE licenses SET status = ?, note = ?, updated_at = ? WHERE id = ?').run(status, newNote, now(), id);
      return this.findLicenseById(id);
    },

    setExpiry(id, expiresAt) {
      stmt('UPDATE licenses SET expires_at = ?, updated_at = ? WHERE id = ?').run(expiresAt, now(), id);
      return this.findLicenseById(id);
    },

    setSubscription(id, subscriptionId, expiresAt, status) {
      stmt('UPDATE licenses SET subscription_id = ?, expires_at = ?, status = ?, updated_at = ? WHERE id = ?').run(subscriptionId ?? null, expiresAt ?? null, status, now(), id);
      return this.findLicenseById(id);
    },

    listLicenses(limit = 200) {
      return stmt('SELECT * FROM licenses ORDER BY created_at DESC LIMIT ?').all(limit);
    },

    countLicenses() {
      return stmt('SELECT COUNT(*) AS c FROM licenses').get().c;
    },

    getActivations(licenseId) {
      return stmt('SELECT * FROM activations WHERE license_id = ? ORDER BY last_seen DESC').all(licenseId);
    },

    countActivations(licenseId) {
      return stmt('SELECT COUNT(*) AS c FROM activations WHERE license_id = ?').get(licenseId).c;
    },

    findActivation(licenseId, deviceId) {
      return stmt('SELECT * FROM activations WHERE license_id = ? AND device_id = ?').get(licenseId, deviceId) ?? null;
    },

    upsertActivation(licenseId, deviceId, deviceName, appVersion, os) {
      const existing = this.findActivation(licenseId, deviceId);
      if (existing) {
        stmt('UPDATE activations SET last_seen = ?, device_name = ?, app_version = ?, os = ? WHERE id = ?').run(now(), deviceName ?? existing.device_name, appVersion ?? existing.app_version, os ?? existing.os, existing.id);
      } else {
        stmt('INSERT INTO activations(license_id, device_id, device_name, app_version, os, first_seen, last_seen) VALUES (?, ?, ?, ?, ?, ?, ?)').run(licenseId, deviceId, deviceName ?? null, appVersion ?? null, os ?? null, now(), now());
      }
      return this.findActivation(licenseId, deviceId);
    },

    deleteActivation(licenseId, deviceId) {
      const result = stmt('DELETE FROM activations WHERE license_id = ? AND device_id = ?').run(licenseId, deviceId);
      return result.changes > 0;
    },

    deleteAllActivations(licenseId) {
      return stmt('DELETE FROM activations WHERE license_id = ?').run(licenseId).changes;
    },

    stats() {
      return {
        licenses: stmt('SELECT COUNT(*) AS c FROM licenses').get().c,
        active: stmt("SELECT COUNT(*) AS c FROM licenses WHERE status = 'active'").get().c,
        revoked: stmt("SELECT COUNT(*) AS c FROM licenses WHERE status = 'revoked'").get().c,
        activations: stmt('SELECT COUNT(*) AS c FROM activations').get().c,
        lifetime: stmt("SELECT COUNT(*) AS c FROM licenses WHERE plan = 'lifetime'").get().c,
        subscription: stmt("SELECT COUNT(*) AS c FROM licenses WHERE plan = 'subscription'").get().c
      };
    }
  };
}
