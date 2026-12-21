#!/usr/bin/env node
/**
 * Local administration CLI for the LogHunter license server database.
 * Usage:
 *   node src/admin-cli.js list [--reveal]
 *   node src/admin-cli.js create --plan lifetime|subscription [--email a@b.c] [--count 5] [--days 365] [--max-devices 2] [--note "..."]
 *   node src/admin-cli.js show <licenseId> [--reveal]
 *   node src/admin-cli.js revoke <licenseId>
 *   node src/admin-cli.js reinstate <licenseId>
 *   node src/admin-cli.js extend <licenseId> --days 30
 *   node src/admin-cli.js deactivate-all <licenseId>
 *   node src/admin-cli.js stats
 */
import fs from 'node:fs';
import { config } from './config.js';
import { openDb, createStore } from './db.js';
import { createLicensing } from './licensing.js';

const args = process.argv.slice(2);
const command = args[0] ?? 'help';

function flag(name, fallback = null) {
  const i = args.indexOf(`--${name}`);
  return i >= 0 && i + 1 < args.length ? args[i + 1] : fallback;
}
function has(name) {
  return args.includes(`--${name}`);
}
function positional(index) {
  const rest = args.slice(1).filter((a) => !a.startsWith('--'));
  return rest[index] ?? null;
}

if (command === 'help' || command === '--help') {
  console.log(fs.readFileSync(new URL(import.meta.url), 'utf8').split('*/')[0].replace('#!/usr/bin/env node', '').replace('/**', '').replace(/^ \* ?/gm, ''));
  process.exit(0);
}

if (!fs.existsSync(config.privateKeyPath)) {
  console.error('No signing key found. Run "npm run init" first.');
  process.exit(1);
}

const store = createStore(openDb(config.dbPath));
const licensing = createLicensing({
  store,
  settings: config,
  privateKeyPem: fs.readFileSync(config.privateKeyPath, 'utf8'),
  publicKeyPem: fs.existsSync(config.publicKeyPath) ? fs.readFileSync(config.publicKeyPath, 'utf8') : undefined
});

const fmtDate = (unix) => (unix ? new Date(unix * 1000).toISOString().slice(0, 10) : '—');

switch (command) {
  case 'list': {
    const reveal = has('reveal');
    const rows = store.listLicenses(500);
    if (rows.length === 0) {
      console.log('No licenses yet. Create one with: node src/admin-cli.js create --plan lifetime');
      break;
    }
    for (const l of rows) {
      console.log(`${l.id}  ${l.plan.padEnd(12)} ${l.status.padEnd(9)} ${reveal ? l.license_key : l.key_mask}  devices=${store.countActivations(l.id)}/${l.max_devices}  expires=${fmtDate(l.expires_at)}  ${l.email ?? ''}  [${l.source}]`);
    }
    break;
  }
  case 'create': {
    const plan = flag('plan', 'lifetime') === 'subscription' ? 'subscription' : 'lifetime';
    const count = Math.min(Math.max(Number(flag('count', '1')), 1), 500);
    const days = Number(flag('days', plan === 'subscription' ? '365' : '0'));
    const expiresAt = plan === 'subscription' ? Math.floor(Date.now() / 1000) + (days > 0 ? days : 30) * 86400 : null;
    for (let i = 0; i < count; i++) {
      const result = licensing.issueLicense({
        plan,
        email: flag('email'),
        source: 'admin-cli',
        expiresAt,
        maxDevices: Number(flag('max-devices', String(config.maxDevicesDefault))),
        note: flag('note', 'created with admin CLI')
      });
      console.log(`${result.license.id}  ${plan}  key: ${result.plaintextKey}  (store this key now; the database keeps a copy)`);
    }
    break;
  }
  case 'show': {
    const id = positional(0);
    const license = id ? store.findLicenseById(id) : null;
    if (!license) { console.error('License not found. Use "list" to see ids.'); process.exit(1); }
    console.log(JSON.stringify({ ...license, key: has('reveal') ? license.license_key : license.key_mask, activations: store.getActivations(id) }, null, 2));
    break;
  }
  case 'revoke': {
    const id = positional(0);
    const updated = id ? store.setStatus(id, 'revoked', 'revoked with admin CLI') : null;
    console.log(updated ? `Revoked ${id}` : 'License not found.');
    if (!updated) process.exit(1);
    break;
  }
  case 'reinstate': {
    const id = positional(0);
    const updated = id ? store.setStatus(id, 'active', 'reinstated with admin CLI') : null;
    console.log(updated ? `Reinstated ${id}` : 'License not found.');
    if (!updated) process.exit(1);
    break;
  }
  case 'extend': {
    const id = positional(0);
    const license = id ? store.findLicenseById(id) : null;
    if (!license) { console.error('License not found.'); process.exit(1); }
    const days = Math.min(Math.max(Number(flag('days', '30')), 1), 3650);
    const base = Math.max(license.expires_at ?? Math.floor(Date.now() / 1000), Math.floor(Date.now() / 1000));
    store.setExpiry(id, base + days * 86400);
    console.log(`Extended ${id} by ${days} days → expires ${fmtDate(base + days * 86400)}`);
    break;
  }
  case 'deactivate-all': {
    const id = positional(0);
    console.log(`Removed ${store.deleteAllActivations(id)} activation(s) from ${id}`);
    break;
  }
  case 'stats': {
    console.log(JSON.stringify(store.stats(), null, 2));
    break;
  }
  default:
    console.error(`Unknown command "${command}". Run with --help for usage.`);
    process.exit(1);
}
