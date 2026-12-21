import test from 'node:test';
import assert from 'node:assert/strict';
import crypto from 'node:crypto';
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

import { createApp } from '../src/server.js';
import { verifyPaddleSignature, verifyGumroadSignature, paddlePlanFromTransaction } from '../src/webhooks.js';
import { signToken, verifyToken } from '../src/tokens.js';
import * as keys from '../src/keys.js';

const serverRoot = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..');
const tmpDir = fs.mkdtempSync(path.join(os.tmpdir(), 'loghunter-server-test-'));
const { publicKey, privateKey } = crypto.generateKeyPairSync('ec', { namedCurve: 'prime256v1' });
const privateKeyPem = privateKey.export({ type: 'pkcs8', format: 'pem' });
const publicKeyPem = publicKey.export({ type: 'spki', format: 'pem' });

const PADDLE_SECRET = 'paddle-webhook-secret';
const GUMROAD_SECRET = 'gumroad-signing-secret';
const ADMIN_TOKEN = 'test-admin-token';

const cfg = {
  root: serverRoot,
  host: '127.0.0.1',
  port: 0,
  dbPath: path.join(tmpDir, 'licenses.db'),
  privateKeyPath: path.join(tmpDir, 'missing-private.pem'),
  publicKeyPath: path.join(tmpDir, 'missing-public.pem'),
  adminToken: ADMIN_TOKEN,
  allowTestIssue: true,
  pricingPath: path.join(serverRoot, 'pricing.json'),
  releasesPath: path.join(tmpDir, 'releases.json'),
  deliveryWebhookUrl: '',
  deliveryWebhookToken: '',
  maxDevicesDefault: 2,
  lifetimeGraceDays: 30,
  subscriptionGraceDays: 14,
  webhookToleranceSeconds: 300,
  adminOrigins: ['*'],
  paddle: { apiBase: 'https://sandbox-api.paddle.com', apiKey: '', webhookSecret: PADDLE_SECRET, priceLifetime: 'pri_lifetime', priceMonthly: 'pri_monthly', priceAnnual: 'pri_annual' },
  gumroad: { signingSecret: GUMROAD_SECRET, pingSecret: '', productLifetime: 'prod_lifetime', apiBase: 'https://api.gumroad.com/v2' }
};

fs.writeFileSync(cfg.releasesPath, JSON.stringify({
  stable: { version: '1.0.0', channel: 'stable', published: false },
  beta: { version: '1.1.0-beta.1', channel: 'beta', published: true, notes: 'beta' }
}));

const app = createApp({ cfg, privateKeyPem, publicKeyPem });
await new Promise((resolve) => app.server.listen(0, '127.0.0.1', resolve));
const base = `http://127.0.0.1:${app.server.address().port}`;

test.after(() => {
  app.server.close();
  try { fs.rmSync(tmpDir, { recursive: true, force: true }); } catch { /* ignore */ }
});

async function post(pathname, body, headers = {}) {
  const resp = await fetch(base + pathname, {
    method: 'POST',
    headers: { 'content-type': 'application/json', ...headers },
    body: typeof body === 'string' ? body : JSON.stringify(body)
  });
  return { status: resp.status, body: await resp.json().catch(() => null) };
}

async function get(pathname, headers = {}) {
  const resp = await fetch(base + pathname, { headers });
  return { status: resp.status, body: await resp.json().catch(() => null) };
}

const adminHeaders = { authorization: `Bearer ${ADMIN_TOKEN}` };

async function createLicense(plan = 'lifetime', extra = {}) {
  const res = await post('/admin/licenses', { plan, ...extra }, adminHeaders);
  assert.equal(res.status, 201, JSON.stringify(res.body));
  return res.body.created[0];
}

function paddleSignature(body, ts = Math.floor(Date.now() / 1000), secret = PADDLE_SECRET) {
  const h1 = crypto.createHmac('sha256', secret).update(`${ts}:${body}`).digest('hex');
  return `ts=${ts};h1=${h1}`;
}

function gumroadSignature(body, t = Math.floor(Date.now() / 1000), secret = GUMROAD_SECRET) {
  const v1 = crypto.createHmac('sha256', secret).update(`${t}.${body}`).digest('hex');
  return `t=${t},v1=${v1}`;
}

// ------------------------------------------------------------------ basics

test('license keys are generated in the documented format and normalized for lookup', () => {
  const key = keys.generateLicenseKey('PRO');
  assert.match(key, /^LH-PRO-[0-9A-HJKMNP-TV-Z]{4}-[0-9A-HJKMNP-TV-Z]{4}-[0-9A-HJKMNP-TV-Z]{4}-[0-9A-HJKMNP-TV-Z]{4}$/);
  assert.equal(keys.normalizeKey('lh-pro-abcd-efgh-jkmn-pqrs'), 'LHPROABCDEFGHJKMNPQRS');
  assert.equal(keys.hashKey('lh-pro-abcd-efgh-jkmn-pqrs'), keys.hashKey('LH-PRO-ABCD-EFGH-JKMN-PQRS'));
  assert.equal(keys.maskKey(key), `${key.split('-').slice(0, 2).join('-')}-****-****-****-${key.split('-').at(-1)}`);
  assert.notEqual(keys.hashKey(key), key);
});

test('tokens are signed with ECDSA and verified with the public key only', () => {
  const claims = { v: 1, prod: 'loghunter', lid: 'lic_x', did: 'dev-12345678', plan: 'lifetime', iat: 1, grace: 2, feats: [] };
  const token = signToken(claims, privateKeyPem);
  const parsed = verifyToken(token, publicKeyPem);
  assert.equal(parsed.lid, 'lic_x');
  const tampered = token.slice(0, -2) + (token.at(-2) === 'A' ? 'B' : 'A') + token.at(-1);
  assert.equal(verifyToken(tampered, publicKeyPem), null);
  assert.equal(verifyToken('garbage', publicKeyPem), null);
});

test('health, pricing and release feed endpoints', async () => {
  const health = await get('/v1/health');
  assert.equal(health.status, 200);
  assert.equal(health.body.ok, true);

  const pricing = await get('/v1/pricing');
  assert.equal(pricing.status, 200);
  assert.equal(pricing.body.currency, 'EUR');
  assert.equal(pricing.body.plans.length, 4);

  const stable = await get('/v1/releases/latest?channel=stable');
  assert.equal(stable.status, 404);
  const beta = await get('/v1/releases/latest?channel=beta');
  assert.equal(beta.status, 200);
  assert.equal(beta.body.version, '1.1.0-beta.1');
  assert.equal(beta.body.channel, 'beta');
});

// ------------------------------------------------------------------ activation lifecycle

test('admin API requires the bearer token', async () => {
  assert.equal((await get('/admin/stats')).status, 401);
  assert.equal((await get('/admin/stats', { authorization: 'Bearer wrong' })).status, 401);
  const ok = await get('/admin/stats', adminHeaders);
  assert.equal(ok.status, 200);
  assert.equal(typeof ok.body.stats.licenses, 'number');
});

test('activate, validate, device limit, deactivate and revocation', async () => {
  const created = await createLicense('lifetime');
  const key = created.key;
  assert.match(key, /^LH-PRO-/);

  const before = await get(`/admin/licenses/${created.license.id}`, adminHeaders);
  assert.equal(before.body.license.devicesActive, 0);

  const act1 = await post('/v1/activate', { key, deviceId: 'device-aaaa-1111', deviceName: 'PC-1', appVersion: '1.0.0', os: 'Windows 11' });
  assert.equal(act1.status, 200);
  assert.equal(act1.body.ok, true);
  const claims = verifyToken(act1.body.token, publicKeyPem);
  assert.equal(claims.plan, 'lifetime');
  assert.equal(claims.did, 'device-aaaa-1111');
  assert.equal(claims.lid, created.license.id);
  assert.ok(claims.grace > claims.iat);
  assert.equal(claims.exp, undefined);
  assert.ok(claims.feats.includes('advanced_rules'));
  assert.equal(claims.maxDevices, 2);

  const act2 = await post('/v1/activate', { key: key.toLowerCase(), deviceId: 'device-bbbb-2222', deviceName: 'PC-2' });
  assert.equal(act2.status, 200, 'the same key is accepted with different casing/spacing');

  const act3 = await post('/v1/activate', { key, deviceId: 'device-cccc-3333', deviceName: 'PC-3' });
  assert.equal(act3.status, 409);
  assert.equal(act3.body.error, 'device_limit');
  assert.equal(act3.body.maxDevices, 2);

  const reActivate = await post('/v1/activate', { key, deviceId: 'device-aaaa-1111', deviceName: 'PC-1 renamed' });
  assert.equal(reActivate.status, 200, 're-activating an existing device does not consume another slot');

  const valid = await post('/v1/validate', { token: act1.body.token, deviceId: 'device-aaaa-1111', appVersion: '1.0.0' });
  assert.equal(valid.status, 200);
  assert.ok(valid.body.token.length > 50);

  const wrongDevice = await post('/v1/validate', { token: act1.body.token, deviceId: 'device-bbbb-2222' });
  assert.equal(wrongDevice.status, 409);
  assert.equal(wrongDevice.body.error, 'device_mismatch');

  const deact = await post('/v1/deactivate', { token: act1.body.token, deviceId: 'device-aaaa-1111' });
  assert.equal(deact.status, 200);
  assert.equal(deact.body.deactivated, true);

  const afterDeact = await post('/v1/validate', { token: act1.body.token, deviceId: 'device-aaaa-1111' });
  assert.equal(afterDeact.status, 409);
  assert.equal(afterDeact.body.error, 'device_mismatch');

  const freed = await post('/v1/activate', { key, deviceId: 'device-cccc-3333' });
  assert.equal(freed.status, 200, 'deactivating a device frees the slot');

  const revoke = await post(`/admin/licenses/${created.license.id}/revoke`, {}, adminHeaders);
  assert.equal(revoke.status, 200);
  assert.equal(revoke.body.license.status, 'revoked');

  const afterRevoke = await post('/v1/validate', { token: freed.body.token, deviceId: 'device-cccc-3333' });
  assert.equal(afterRevoke.status, 403);
  assert.equal(afterRevoke.body.error, 'revoked');

  const activateRevoked = await post('/v1/activate', { key, deviceId: 'device-dddd-4444' });
  assert.equal(activateRevoked.status, 403);
  assert.equal(activateRevoked.body.error, 'revoked');

  const reinstate = await post(`/admin/licenses/${created.license.id}/reinstate`, {}, adminHeaders);
  assert.equal(reinstate.body.license.status, 'active');
});

test('unknown keys, malformed requests and missing devices are rejected cleanly', async () => {
  const unknown = await post('/v1/activate', { key: 'LH-PRO-AAAA-BBBB-CCCC-DDDD', deviceId: 'device-xxxx-9999' });
  assert.equal(unknown.status, 404);
  assert.equal(unknown.body.error, 'invalid_key');

  const noKey = await post('/v1/activate', { deviceId: 'device-xxxx-9999' });
  assert.equal(noKey.status, 400);
  assert.equal(noKey.body.error, 'missing_key');

  const noDevice = await post('/v1/activate', { key: 'LH-PRO-AAAA-BBBB-CCCC-DDDD' });
  assert.equal(noDevice.status, 400);

  const badJson = await post('/v1/activate', 'not json');
  assert.equal(badJson.status, 400);

  const badToken = await post('/v1/validate', { token: 'abc.def', deviceId: 'device-xxxx-9999' });
  assert.equal(badToken.status, 401);
});

test('subscription expiry and grace period are enforced by the server', async () => {
  const created = await createLicense('subscription', { expiresInDays: 30 });
  const key = created.key;
  assert.match(key, /^LH-SUB-/);
  assert.ok(created.license.expiresAt > Math.floor(Date.now() / 1000));

  const act = await post('/v1/activate', { key, deviceId: 'device-sub-0001' });
  assert.equal(act.status, 200);
  const claims = verifyToken(act.body.token, publicKeyPem);
  assert.equal(claims.plan, 'subscription');
  assert.equal(claims.exp, created.license.expiresAt);
  assert.equal(claims.grace, created.license.expiresAt + 14 * 86400);

  // Expire the license but stay inside the grace period.
  const now = Math.floor(Date.now() / 1000);
  app.store.setExpiry(created.license.id, now - 86400);
  const inGrace = await post('/v1/validate', { token: act.body.token, deviceId: 'device-sub-0001' });
  assert.equal(inGrace.status, 200);

  // Beyond the grace period the license stops granting Pro.
  app.store.setExpiry(created.license.id, now - 20 * 86400);
  const expired = await post('/v1/validate', { token: act.body.token, deviceId: 'device-sub-0001' });
  assert.equal(expired.status, 403);
  assert.equal(expired.body.error, 'expired');

  const activateExpired = await post('/v1/activate', { key, deviceId: 'device-sub-0002' });
  assert.equal(activateExpired.status, 403);

  // Extending the license makes it work again.
  const extended = await post(`/admin/licenses/${created.license.id}/extend`, { days: 30 }, adminHeaders);
  assert.equal(extended.status, 200);
  const afterExtend = await post('/v1/activate', { key, deviceId: 'device-sub-0002' });
  assert.equal(afterExtend.status, 200);
});

test('test-issue endpoint creates a usable license when enabled', async () => {
  const issued = await post('/v1/test/issue', { plan: 'lifetime', email: 'dev@example.com' });
  assert.equal(issued.status, 200);
  assert.match(issued.body.key, /^LH-PRO-/);
  const act = await post('/v1/activate', { key: issued.body.key, deviceId: 'device-test-0001' });
  assert.equal(act.status, 200);
});

// ------------------------------------------------------------------ Paddle webhooks

test('paddle signature verification follows the documented ts:body HMAC scheme', () => {
  const body = '{"event_type":"transaction.completed"}';
  const ts = Math.floor(Date.now() / 1000);
  assert.equal(verifyPaddleSignature(paddleSignature(body, ts), body, PADDLE_SECRET), true);
  assert.equal(verifyPaddleSignature(paddleSignature(body, ts), body + ' ', PADDLE_SECRET), false);
  assert.equal(verifyPaddleSignature(paddleSignature(body, ts), body, 'other-secret'), false);
  assert.equal(verifyPaddleSignature(paddleSignature(body, ts - 3600), body, PADDLE_SECRET), false, 'stale timestamp is rejected');
  assert.equal(verifyPaddleSignature(null, body, PADDLE_SECRET), false);
  assert.equal(paddlePlanFromTransaction({ items: [{ price: { id: 'pri_lifetime' } }] }, cfg.paddle), 'lifetime');
  assert.equal(paddlePlanFromTransaction({ items: [{ price: { id: 'pri_monthly' } }] }, cfg.paddle), 'subscription');
  assert.equal(paddlePlanFromTransaction({ items: [], custom_data: { plan: 'pro_lifetime' } }, cfg.paddle), 'lifetime');
  assert.equal(paddlePlanFromTransaction({ items: [], subscription_id: 'sub_1' }, cfg.paddle), 'subscription');
  assert.equal(paddlePlanFromTransaction({ items: [] }, cfg.paddle), null);
});

test('paddle transaction.completed issues a lifetime license exactly once', async () => {
  const event = {
    event_id: 'evt_lifetime_1',
    event_type: 'transaction.completed',
    data: {
      id: 'txn_lifetime_1',
      customer: { email: 'buyer@example.com' },
      items: [{ price: { id: 'pri_lifetime' } }],
      billing_period: null
    }
  };
  const body = JSON.stringify(event);
  const first = await post('/webhooks/paddle', body, { 'paddle-signature': paddleSignature(body) });
  assert.equal(first.status, 200);
  assert.equal(first.body.issued, true);

  const second = await post('/webhooks/paddle', body, { 'paddle-signature': paddleSignature(body) });
  assert.equal(second.status, 200);
  assert.equal(second.body.issued, false, 'the same transaction must not issue a second license');

  const licenseId = first.body.licenseId;
  const revealed = await get(`/admin/licenses/${licenseId}?reveal=1`, adminHeaders);
  assert.equal(revealed.body.license.plan, 'lifetime');
  assert.equal(revealed.body.license.email, 'buyer@example.com');
  assert.match(revealed.body.license.key, /^LH-PRO-/);

  const act = await post('/v1/activate', { key: revealed.body.license.key, deviceId: 'device-paddle-0001' });
  assert.equal(act.status, 200);

  const badSig = await post('/webhooks/paddle', body, { 'paddle-signature': 'ts=1;h1=deadbeef' });
  assert.equal(badSig.status, 401);
});

test('paddle subscription events create, extend and refund licenses', async () => {
  const startsAt = new Date().toISOString();
  const endsAt = new Date(Date.now() + 30 * 86400 * 1000).toISOString();
  const completed = {
    event_id: 'evt_sub_tx_1',
    event_type: 'transaction.completed',
    data: {
      id: 'txn_sub_1', subscription_id: 'sub_abc',
      customer: { email: 'subscriber@example.com' },
      items: [{ price: { id: 'pri_monthly' } }],
      billing_period: { starts_at: startsAt, ends_at: endsAt }
    }
  };
  const body1 = JSON.stringify(completed);
  const first = await post('/webhooks/paddle', body1, { 'paddle-signature': paddleSignature(body1) });
  assert.equal(first.status, 200);
  assert.equal(first.body.issued, true);

  const licenseId = first.body.licenseId;
  const license = app.store.findLicenseById(licenseId);
  assert.equal(license.plan, 'subscription');
  assert.equal(license.subscription_id, 'sub_abc');
  assert.equal(license.expires_at, Math.floor(Date.parse(endsAt) / 1000));

  const revealed = await get(`/admin/licenses/${licenseId}?reveal=1`, adminHeaders);
  const act = await post('/v1/activate', { key: revealed.body.license.key, deviceId: 'device-paddle-0002' });
  assert.equal(act.status, 200);
  assert.equal(verifyToken(act.body.token, publicKeyPem).plan, 'subscription');

  // A renewal with the same subscription must extend the existing license rather than create a new one.
  const renewedEnd = new Date(Date.now() + 60 * 86400 * 1000).toISOString();
  const renewal = {
    event_id: 'evt_sub_tx_2',
    event_type: 'transaction.completed',
    data: { id: 'txn_sub_2', subscription_id: 'sub_abc', origin: 'subscription_recurring', customer: { email: 'subscriber@example.com' }, items: [{ price: { id: 'pri_monthly' } }], billing_period: { starts_at: startsAt, ends_at: renewedEnd } }
  };
  const body2 = JSON.stringify(renewal);
  const second = await post('/webhooks/paddle', body2, { 'paddle-signature': paddleSignature(body2) });
  assert.equal(second.status, 200);
  assert.equal(second.body.updated, true);
  assert.equal(app.store.findLicenseById(licenseId).expires_at, Math.floor(Date.parse(renewedEnd) / 1000));
  assert.equal(app.store.findLicenseBySubscription('sub_abc').id, licenseId);

  // subscription.updated keeps the period in sync.
  const laterEnd = new Date(Date.now() + 90 * 86400 * 1000).toISOString();
  const updated = {
    event_id: 'evt_sub_upd_1', event_type: 'subscription.updated',
    data: { id: 'sub_abc', customer: { email: 'subscriber@example.com' }, current_billing_period: { starts_at: startsAt, ends_at: laterEnd } }
  };
  const body3 = JSON.stringify(updated);
  const upd = await post('/webhooks/paddle', body3, { 'paddle-signature': paddleSignature(body3) });
  assert.equal(upd.status, 200);
  assert.equal(app.store.findLicenseById(licenseId).expires_at, Math.floor(Date.parse(laterEnd) / 1000));

  // Cancellation keeps access until the end of the paid period.
  const canceled = {
    event_id: 'evt_sub_cancel_1', event_type: 'subscription.canceled',
    data: { id: 'sub_abc', current_billing_period: { starts_at: startsAt, ends_at: laterEnd } }
  };
  const body4 = JSON.stringify(canceled);
  const cancel = await post('/webhooks/paddle', body4, { 'paddle-signature': paddleSignature(body4) });
  assert.equal(cancel.status, 200);
  assert.equal(app.store.findLicenseById(licenseId).status, 'active');

  // A refund revokes the license.
  const adjustment = {
    event_id: 'evt_adj_1', event_type: 'adjustment.created',
    data: { id: 'adj_1', action: 'refund', subscription_id: 'sub_abc', transaction_id: 'txn_sub_1' }
  };
  const body5 = JSON.stringify(adjustment);
  const refund = await post('/webhooks/paddle', body5, { 'paddle-signature': paddleSignature(body5) });
  assert.equal(refund.status, 200);
  assert.equal(refund.body.revoked, true);
  assert.equal(app.store.findLicenseById(licenseId).status, 'revoked');
});

test('paddle webhooks for unknown products are acknowledged but ignored', async () => {
  const event = { event_id: 'evt_other_1', event_type: 'transaction.completed', data: { id: 'txn_other_1', items: [{ price: { id: 'pri_unknown' } }], customer: { email: 'x@example.com' } } };
  const body = JSON.stringify(event);
  const res = await post('/webhooks/paddle', body, { 'paddle-signature': paddleSignature(body) });
  assert.equal(res.status, 200);
  assert.equal(res.body.ignored, 'unknown_product');
});

// ------------------------------------------------------------------ Gumroad webhooks

test('gumroad signature verification follows the documented t.body HMAC scheme', () => {
  const body = 'sale_id=123&email=a%40b.c';
  const t = Math.floor(Date.now() / 1000);
  assert.equal(verifyGumroadSignature(gumroadSignature(body, t), body, GUMROAD_SECRET), true);
  assert.equal(verifyGumroadSignature(gumroadSignature(body, t), body + 'x', GUMROAD_SECRET), false);
  assert.equal(verifyGumroadSignature(gumroadSignature(body, t), body, 'nope'), false);
  assert.equal(verifyGumroadSignature(gumroadSignature(body, t - 3600), body, GUMROAD_SECRET), false);
  assert.equal(verifyGumroadSignature(undefined, body, GUMROAD_SECRET), false);
});

test('gumroad ping issues a lifetime license tied to the Gumroad license key and revokes on refund', async () => {
  const form = new URLSearchParams({
    sale_id: 'sale_1', product_id: 'prod_lifetime', email: 'gum@example.com',
    license_key: 'GR-KEY-1234-5678-90AB', price: '2999', currency: 'usd', refunded: 'false'
  }).toString();
  const first = await fetch(`${base}/webhooks/gumroad`, { method: 'POST', headers: { 'content-type': 'application/x-www-form-urlencoded', 'x-gumroad-signature': gumroadSignature(form) }, body: form });
  const firstBody = await first.json();
  assert.equal(first.status, 200);
  assert.equal(firstBody.created, true);

  const license = app.store.findLicenseById(firstBody.licenseId);
  assert.equal(license.plan, 'lifetime');
  assert.equal(license.license_key, 'GR-KEY-1234-5678-90AB', 'the Gumroad license key is what the buyer enters in the app');
  assert.equal(license.email, 'gum@example.com');
  assert.equal(license.source, 'gumroad');

  // The buyer activates LogHunter with the key from their Gumroad receipt.
  const act = await post('/v1/activate', { key: 'gr-key-1234-5678-90ab', deviceId: 'device-gumroad-0001' });
  assert.equal(act.status, 200);

  // Duplicate ping is idempotent.
  const again = await fetch(`${base}/webhooks/gumroad`, { method: 'POST', headers: { 'content-type': 'application/x-www-form-urlencoded', 'x-gumroad-signature': gumroadSignature(form) }, body: form });
  assert.equal((await again.json()).created, false);

  // A different product is ignored.
  const otherForm = new URLSearchParams({ sale_id: 'sale_other', product_id: 'prod_other', email: 'o@example.com' }).toString();
  const other = await fetch(`${base}/webhooks/gumroad`, { method: 'POST', headers: { 'content-type': 'application/x-www-form-urlencoded', 'x-gumroad-signature': gumroadSignature(otherForm) }, body: otherForm });
  assert.equal((await other.json()).ignored, 'other_product');

  // Refund revokes it.
  const refundForm = new URLSearchParams({ sale_id: 'sale_1', refunded: 'true' }).toString();
  const refund = await fetch(`${base}/webhooks/gumroad`, { method: 'POST', headers: { 'content-type': 'application/x-www-form-urlencoded', 'x-gumroad-signature': gumroadSignature(refundForm) }, body: refundForm });
  assert.equal((await refund.json()).revoked, true);
  assert.equal(app.store.findLicenseById(firstBody.licenseId).status, 'revoked');

  const afterRefund = await post('/v1/validate', { token: act.body.token, deviceId: 'device-gumroad-0001' });
  assert.equal(afterRefund.status, 403);
});

test('gumroad pings with a bad signature are rejected', async () => {
  const form = new URLSearchParams({ sale_id: 'sale_bad', product_id: 'prod_lifetime', license_key: 'X-1234-5678' }).toString();
  const res = await fetch(`${base}/webhooks/gumroad`, { method: 'POST', headers: { 'content-type': 'application/x-www-form-urlencoded', 'x-gumroad-signature': gumroadSignature(form, Math.floor(Date.now() / 1000), 'wrong-secret') }, body: form });
  assert.equal(res.status, 401);
});

test('checkout endpoint reports when Paddle is not configured', async () => {
  const res = await post('/v1/checkout', { planId: 'pro_lifetime' });
  assert.equal(res.status, 503);
  assert.equal(res.body.error, 'checkout_not_configured');
});

test('admin can list licenses, view activations, deactivate all devices and extend', async () => {
  const created = await createLicense('lifetime', { email: 'list@example.com' });
  await post('/v1/activate', { key: created.key, deviceId: 'device-admin-0001' });
  const list = await get('/admin/licenses', adminHeaders);
  assert.equal(list.status, 200);
  const found = list.body.licenses.find((l) => l.id === created.license.id);
  assert.equal(found.devicesActive, 1);
  assert.equal(found.key, undefined, 'keys are masked unless reveal=1');
  const revealed = await get('/admin/licenses?reveal=1', adminHeaders);
  assert.equal(revealed.body.licenses.find((l) => l.id === created.license.id).key, created.key);

  const detail = await get(`/admin/licenses/${created.license.id}`, adminHeaders);
  assert.equal(detail.body.activations.length, 1);
  assert.equal(detail.body.activations[0].device_id, 'device-admin-0001');

  const deact = await post(`/admin/licenses/${created.license.id}/deactivate-all`, {}, adminHeaders);
  assert.equal(deact.body.removed, 1);

  const stats = await get('/admin/stats', adminHeaders);
  assert.ok(stats.body.stats.licenses >= 5);
  assert.ok(stats.body.stats.activations >= 0);
});
