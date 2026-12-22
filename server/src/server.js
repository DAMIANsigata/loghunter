import http from 'node:http';
import fs from 'node:fs';
import crypto from 'node:crypto';
import { pathToFileURL } from 'node:url';
import { config as defaultConfig } from './config.js';
import { openDb, createStore } from './db.js';
import { createLicensing } from './licensing.js';
import { createWebhookHandlers, verifyPaddleSignature, verifyGumroadSignature } from './webhooks.js';
import { readBody, sendJson, sendText, applyCors, RateLimiter, clientIp, parseJson } from './http-utils.js';
import * as keys from './keys.js';
import { githubPersistenceFromEnv, createGitHubPersistence } from './persistence.js';

const DAY = 86400;

export function loadKeys(cfg = defaultConfig) {
  // PRIVATE_KEY_PEM lets hosts without secret files (e.g. free PaaS plans) supply the signing key as an env var.
  const envPem = process.env.PRIVATE_KEY_PEM;
  const privateKeyPem = envPem && envPem.trim()
    ? envPem.replace(/\\n/g, '\n')
    : fs.readFileSync(cfg.privateKeyPath, 'utf8');
  const publicKeyPem = fs.existsSync(cfg.publicKeyPath)
    ? fs.readFileSync(cfg.publicKeyPath, 'utf8')
    : crypto.createPublicKey(privateKeyPem).export({ type: 'spki', format: 'pem' });
  return { privateKeyPem, publicKeyPem };
}

function safeEqual(a, b) {
  const left = Buffer.from(String(a ?? ''), 'utf8');
  const right = Buffer.from(String(b ?? ''), 'utf8');
  return left.length === right.length && crypto.timingSafeEqual(left, right);
}

export function createApp({ cfg = defaultConfig, privateKeyPem, publicKeyPem } = {}) {
  const db = openDb(cfg.dbPath);
  const store = createStore(db);

function publicView(license, reveal = false) {
  if (!license) return null;
  const view = {
    id: license.id,
    keyMask: license.key_mask,
    plan: license.plan,
    status: license.status,
    email: license.email,
    source: license.source,
    sourceRef: license.source_ref,
    subscriptionId: license.subscription_id,
    expiresAt: license.expires_at,
    maxDevices: license.max_devices,
    note: license.note,
    createdAt: license.created_at,
    updatedAt: license.updated_at,
    devicesActive: store.countActivations(license.id)
  };
  if (reveal) view.key = license.license_key;
  return view;
}

  const licensing = createLicensing({ store, settings: cfg, privateKeyPem, publicKeyPem });
  const limiter = new RateLimiter({ windowMs: 60_000 });

  const deliver = async (payload) => {
    if (!cfg.deliveryWebhookUrl) return;
    try {
      await fetch(cfg.deliveryWebhookUrl, {
        method: 'POST',
        headers: {
          'content-type': 'application/json',
          ...(cfg.deliveryWebhookToken ? { authorization: `Bearer ${cfg.deliveryWebhookToken}` } : {})
        },
        body: JSON.stringify({ product: 'LogHunter', ...payload, sentAt: new Date().toISOString() }),
        signal: AbortSignal.timeout(8000)
      });
    } catch (err) {
      store.logWebhook('delivery', null, 'license_delivery', 0, String(err?.message ?? err));
    }
  };

  const webhooks = createWebhookHandlers({ store, licensing, config: cfg, deliver });

  function requireAdmin(req, res) {
    if (!cfg.adminToken) {
      sendJson(res, 503, { ok: false, error: 'admin_disabled', message: 'Set ADMIN_TOKEN on the server to enable the admin API.' });
      return false;
    }
    const header = req.headers.authorization ?? '';
    const token = header.replace(/^Bearer\s+/i, '').trim();
    if (!safeEqual(token, cfg.adminToken)) {
      sendJson(res, 401, { ok: false, error: 'unauthorized', message: 'A valid admin bearer token is required.' });
      return false;
    }
    return true;
  }

  async function createPaddleCheckout(planId, email) {
    const { apiKey, apiBase, priceLifetime, priceMonthly, priceAnnual } = cfg.paddle;
    const normalized = String(planId ?? '').toLowerCase();
    const priceId = ['pro_lifetime', 'lifetime', 'pro-lifetime'].includes(normalized) ? priceLifetime
      : ['pro_monthly', 'monthly'].includes(normalized) ? priceMonthly
        : ['pro_annual', 'annual'].includes(normalized) ? priceAnnual : '';
    if (!apiKey || !priceId) return { ok: false, error: 'checkout_not_configured', message: 'Paddle is not configured on this server.' };
    try {
      const body = { items: [{ price_id: priceId, quantity: 1 }], custom_data: { plan: planId, product: 'loghunter' } };
      if (email) body.customer = { email };
      const resp = await fetch(`${apiBase}/transactions`, {
        method: 'POST',
        headers: { 'content-type': 'application/json', authorization: `Bearer ${apiKey}`, 'paddle-version': '1' },
        body: JSON.stringify(body),
        signal: AbortSignal.timeout(10000)
      });
      const json = await resp.json().catch(() => null);
      if (!resp.ok) return { ok: false, error: 'paddle_error', message: json?.error?.detail ?? `Paddle returned HTTP ${resp.status}.` };
      return { ok: true, checkoutUrl: json?.data?.checkout?.url ?? null, transactionId: json?.data?.id ?? null };
    } catch (err) {
      return { ok: false, error: 'paddle_unreachable', message: String(err?.message ?? err) };
    }
  }

  async function route(req, res) {
    const url = new URL(req.url, 'http://localhost');
    const path = url.pathname.replace(/\/+$/, '') || '/';
    const method = req.method ?? 'GET';
    applyCors(req, res, cfg.adminOrigins);

    if (method === 'OPTIONS') {
      res.writeHead(204);
      res.end();
      return;
    }

    // ------------------------------------------------------------ public, read-only
    if (method === 'GET' && path === '/v1/health') {
      sendJson(res, 200, { ok: true, service: 'loghunter-license-server', version: '1.0.0', time: new Date().toISOString() });
      return;
    }

    if (method === 'GET' && path === '/v1/pricing') {
      try {
        const text = fs.readFileSync(cfg.pricingPath, 'utf8');
        sendText(res, 200, text, 'application/json; charset=utf-8');
      } catch {
        sendJson(res, 404, { ok: false, error: 'pricing_unavailable', message: 'pricing.json has not been deployed on this server.' });
      }
      return;
    }

    if (method === 'GET' && path === '/v1/releases/latest') {
      const channel = (url.searchParams.get('channel') ?? 'stable').toLowerCase() === 'beta' ? 'beta' : 'stable';
      try {
        const all = JSON.parse(fs.readFileSync(cfg.releasesPath, 'utf8'));
        const release = all?.[channel];
        if (!release || release.published === false) {
          sendJson(res, 404, { ok: false, error: 'no_release', message: `No published release on the ${channel} channel.` });
          return;
        }
        sendJson(res, 200, { ...release, channel });
      } catch {
        sendJson(res, 404, { ok: false, error: 'no_release', message: 'releases.json has not been deployed on this server.' });
      }
      return;
    }

    // ------------------------------------------------------------ license lifecycle
    if (method === 'POST' && ['/v1/activate', '/v1/validate', '/v1/deactivate', '/v1/checkout', '/v1/test/issue'].includes(path)) {
      const ip = clientIp(req);
      const limits = { '/v1/activate': 20, '/v1/validate': 60, '/v1/deactivate': 20, '/v1/checkout': 20, '/v1/test/issue': 10 };
      if (!limiter.allow(`${ip}|${path}`, limits[path])) {
        sendJson(res, 429, { ok: false, error: 'rate_limited', message: 'Too many requests. Try again in a minute.' });
        return;
      }
      let body;
      try {
        body = parseJson(await readBody(req, 32 * 1024));
      } catch (err) {
        if (err?.code === 'PAYLOAD_TOO_LARGE') return sendJson(res, 413, { ok: false, error: 'payload_too_large' });
        throw err;
      }
      if (body == null || typeof body !== 'object') {
        sendJson(res, 400, { ok: false, error: 'invalid_json', message: 'The request body must be a JSON object.' });
        return;
      }

      if (path === '/v1/activate') {
        const out = licensing.activate(body);
        sendJson(res, out.status, out.body);
        return;
      }
      if (path === '/v1/validate') {
        const out = licensing.validate(body);
        sendJson(res, out.status, out.body);
        return;
      }
      if (path === '/v1/deactivate') {
        const out = licensing.deactivate(body);
        sendJson(res, out.status, out.body);
        return;
      }
      if (path === '/v1/checkout') {
        const out = await createPaddleCheckout(body.planId, body.email);
        sendJson(res, out.ok ? 200 : 503, out);
        return;
      }
      if (path === '/v1/test/issue') {
        if (!cfg.allowTestIssue) {
          sendJson(res, 404, { ok: false, error: 'test_issue_disabled', message: 'Set ALLOW_TEST_ISSUE=1 to enable this endpoint (development only).' });
          return;
        }
        const plan = body.plan === 'subscription' ? 'subscription' : 'lifetime';
        const expiresAt = plan === 'subscription' ? Math.floor(Date.now() / 1000) + (Number(body.expiresInDays) > 0 ? Number(body.expiresInDays) : 30) * DAY : null;
        const issued = licensing.issueLicense({ plan, email: body.email ?? null, source: 'test', sourceRef: body.ref ?? `${Date.now()}-${Math.random()}`, expiresAt, note: 'test issue' });
        sendJson(res, 200, { ok: true, key: issued.plaintextKey, license: publicView(issued.license) });
        return;
      }
    }

    // ------------------------------------------------------------ webhooks (raw body required)
    if (method === 'POST' && path === '/webhooks/paddle') {
      const raw = await readBody(req, 512 * 1024);
      const signature = req.headers['paddle-signature'];
      if (!cfg.paddle.webhookSecret) {
        sendJson(res, 503, { ok: false, error: 'webhook_not_configured', message: 'Set PADDLE_WEBHOOK_SECRET on the server.' });
        return;
      }
      if (!verifyPaddleSignature(signature, raw.toString('utf8'), cfg.paddle.webhookSecret, cfg.webhookToleranceSeconds)) {
        store.logWebhook('paddle', null, 'signature_invalid', 401, null);
        sendJson(res, 401, { ok: false, error: 'invalid_signature', message: 'The Paddle-Signature header could not be verified.' });
        return;
      }
      const event = parseJson(raw);
      if (!event || !event.event_type) {
        sendJson(res, 400, { ok: false, error: 'invalid_payload' });
        return;
      }
      const out = await webhooks.paddle(event);
      sendJson(res, out.status, out.body);
      return;
    }

    if (method === 'POST' && path === '/webhooks/gumroad') {
      const raw = await readBody(req, 256 * 1024);
      const rawText = raw.toString('utf8');
      const params = Object.fromEntries(new URLSearchParams(rawText).entries());

      let verified = false;
      if (cfg.gumroad.signingSecret) {
        verified = verifyGumroadSignature(req.headers['x-gumroad-signature'], rawText, cfg.gumroad.signingSecret, cfg.webhookToleranceSeconds);
        if (!verified) {
          store.logWebhook('gumroad', params.sale_id ?? null, 'signature_invalid', 401, null);
          sendJson(res, 401, { ok: false, error: 'invalid_signature', message: 'The X-Gumroad-Signature header could not be verified.' });
          return;
        }
      } else if (cfg.gumroad.pingSecret) {
        verified = safeEqual(params.secret, cfg.gumroad.pingSecret);
        if (!verified) {
          sendJson(res, 401, { ok: false, error: 'invalid_secret', message: 'The Gumroad ping secret did not match.' });
          return;
        }
      } else {
        // Neither a signing secret nor a ping secret is configured: accept, but log it so misconfiguration is visible.
        store.logWebhook('gumroad', params.sale_id ?? null, 'unverified_ping', 200, 'configure GUMROAD_SIGNING_SECRET or GUMROAD_PING_SECRET');
      }

      const out = webhooks.gumroad(params);
      sendJson(res, out.status, out.body);
      return;
    }

    // ------------------------------------------------------------ admin API
    if (path === '/admin' || path.startsWith('/admin/')) {
      if (!requireAdmin(req, res)) return;

      if (method === 'GET' && path === '/admin/stats') {
        sendJson(res, 200, { ok: true, stats: store.stats(), now: Math.floor(Date.now() / 1000) });
        return;
      }
      if (method === 'GET' && path === '/admin/licenses') {
        const reveal = url.searchParams.get('reveal') === '1';
        const licenses = store.listLicenses(500).map((l) => ({ ...publicView(l, reveal), devicesActive: store.countActivations(l.id) }));
        sendJson(res, 200, { ok: true, licenses });
        return;
      }
      if (method === 'POST' && path === '/admin/licenses') {
        const body = parseJson(await readBody(req, 32 * 1024)) ?? {};
        const plan = body.plan === 'subscription' ? 'subscription' : 'lifetime';
        const count = Math.min(Math.max(Number(body.count ?? 1), 1), 100);
        const expiresAt = plan === 'subscription'
          ? Math.floor(Date.now() / 1000) + (Number(body.expiresInDays) > 0 ? Number(body.expiresInDays) : 30) * DAY
          : null;
        const created = [];
        for (let i = 0; i < count; i++) {
          const result = licensing.issueLicense({
            plan,
            email: body.email ?? null,
            source: 'admin',
            sourceRef: null,
            expiresAt,
            maxDevices: Number(body.maxDevices) > 0 ? Number(body.maxDevices) : null,
            note: body.note ?? 'issued by admin API'
          });
          created.push({ key: result.plaintextKey, license: publicView(result.license, true) });
        }
        sendJson(res, 201, { ok: true, created });
        return;
      }

      const match = path.match(/^\/admin\/licenses\/([A-Za-z0-9_\-]+)(?:\/(revoke|reinstate|extend|deactivate-all))?$/);
      if (match) {
        const id = match[1];
        const action = match[2] ?? '';
        const license = store.findLicenseById(id);
        if (!license) {
          sendJson(res, 404, { ok: false, error: 'not_found' });
          return;
        }
        if (method === 'GET' && action === '') {
          sendJson(res, 200, { ok: true, license: publicView(license, url.searchParams.get('reveal') === '1'), activations: store.getActivations(id) });
          return;
        }
        if (method === 'POST' && action === 'revoke') {
          const updated = store.setStatus(id, 'revoked', 'revoked by admin');
          store.audit('admin_revoke', id, null);
          sendJson(res, 200, { ok: true, license: publicView(updated) });
          return;
        }
        if (method === 'POST' && action === 'reinstate') {
          const updated = store.setStatus(id, 'active', 'reinstated by admin');
          store.audit('admin_reinstate', id, null);
          sendJson(res, 200, { ok: true, license: publicView(updated) });
          return;
        }
        if (method === 'POST' && action === 'extend') {
          const body = parseJson(await readBody(req, 8 * 1024)) ?? {};
          const days = Math.min(Math.max(Number(body.days ?? 30), 1), 3650);
          const base = Math.max(license.expires_at ?? Math.floor(Date.now() / 1000), Math.floor(Date.now() / 1000));
          const updated = store.setExpiry(id, base + days * DAY);
          store.audit('admin_extend', id, { days });
          sendJson(res, 200, { ok: true, license: publicView(updated) });
          return;
        }
        if (method === 'POST' && action === 'deactivate-all') {
          const removed = store.deleteAllActivations(id);
          store.audit('admin_deactivate_all', id, { removed });
          sendJson(res, 200, { ok: true, removed });
          return;
        }
      }
    }

    sendJson(res, 404, { ok: false, error: 'not_found', message: `No route for ${method} ${path}.` });
  }

  const server = http.createServer((req, res) => {
    route(req, res).catch((err) => {
      console.error('Unhandled error:', err);
      try {
        if (!res.headersSent) sendJson(res, 500, { ok: false, error: 'internal_error' });
        else res.end();
      } catch {
        // ignore
      }
    });
  });
  server.on('close', () => {
    try { db.close(); } catch { /* ignore */ }
  });

  return { server, store, licensing, db, deliver };
}

export async function start() {
  // On hosts with an ephemeral filesystem the database is restored from / uploaded to a GitHub backup repo.
  const backupCfg = githubPersistenceFromEnv(process.env);
  const backup = backupCfg ? createGitHubPersistence({ ...backupCfg, dbPath: defaultConfig.dbPath, log: console }) : null;
  if (backup) {
    try { await backup.restore(); } catch (err) { console.warn('[backup] restore failed: ' + (err?.message || err)); }
  }
  const { privateKeyPem, publicKeyPem } = loadKeys(defaultConfig);
  const { server, db } = createApp({ cfg: defaultConfig, privateKeyPem, publicKeyPem });
  if (backup) {
    backup.start(() => { try { db.exec('PRAGMA wal_checkpoint(TRUNCATE)'); } catch { /* ignore */ } });
    db.exec('PRAGMA wal_checkpoint(TRUNCATE)');
    backup.syncOnce().catch(() => {});
  }
  server.listen(defaultConfig.port, defaultConfig.host, () => {
    console.log(`LogHunter license server listening on http://${defaultConfig.host}:${defaultConfig.port}`);
    console.log(`Database: ${defaultConfig.dbPath}`);
    if (backup) console.log(`Backup: ${backup.repo}@${backup.branch}/${backup.remotePath}`);
  });
  const shutdown = () => { backup?.stop(); server.close(() => process.exit(0)); };
  process.on('SIGINT', shutdown);
  process.on('SIGTERM', shutdown);
  return server;
}

if (process.argv[1] && import.meta.url === pathToFileURL(process.argv[1]).href) {
  start();
}
