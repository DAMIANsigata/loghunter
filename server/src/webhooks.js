import crypto from 'node:crypto';

const DAY = 86400;

function timingSafeEqualHex(a, b) {
  const left = Buffer.from(String(a), 'utf8');
  const right = Buffer.from(String(b), 'utf8');
  return left.length === right.length && crypto.timingSafeEqual(left, right);
}

/**
 * Paddle Billing signs webhooks with: Paddle-Signature: ts=<unix>;h1=<hex HMAC-SHA256(secret, "<ts>:<rawBody>")>
 * https://developer.paddle.com/webhooks/about/signature-verification
 */
export function verifyPaddleSignature(header, rawBody, secret, toleranceSeconds = 300, nowSeconds = Math.floor(Date.now() / 1000)) {
  if (!header || !secret) return false;
  let ts = null;
  const h1Values = [];
  for (const part of String(header).split(';')) {
    const i = part.indexOf('=');
    if (i < 0) continue;
    const k = part.slice(0, i).trim();
    const v = part.slice(i + 1).trim();
    if (k === 'ts') ts = v;
    if (k === 'h1') h1Values.push(v);
  }
  if (!ts || !Number.isFinite(Number(ts)) || h1Values.length === 0) return false;
  if (Math.abs(nowSeconds - Number(ts)) > toleranceSeconds) return false;
  const expected = crypto.createHmac('sha256', secret).update(`${ts}:${rawBody}`).digest('hex');
  return h1Values.some((value) => timingSafeEqualHex(expected, value));
}

/**
 * Gumroad signs pings with: X-Gumroad-Signature: t=<unix>,v1=<hex HMAC-SHA256(secret, "<t>.<rawBody>")>
 * https://gumroad.com/ping
 */
export function verifyGumroadSignature(header, rawBody, secret, toleranceSeconds = 300, nowSeconds = Math.floor(Date.now() / 1000)) {
  if (!header || !secret) return false;
  let t = null;
  const v1 = [];
  for (const part of String(header).split(',')) {
    const i = part.indexOf('=');
    if (i < 0) continue;
    const k = part.slice(0, i).trim();
    const v = part.slice(i + 1).trim();
    if (k === 't') t = v;
    if (k === 'v1') v1.push(v);
  }
  if (!t || !Number.isFinite(Number(t)) || v1.length === 0) return false;
  if (Math.abs(nowSeconds - Number(t)) > toleranceSeconds) return false;
  const expected = crypto.createHmac('sha256', secret).update(`${t}.${rawBody}`).digest('hex');
  return v1.some((value) => timingSafeEqualHex(expected, value));
}

const isoToUnix = (value) => {
  if (value == null) return null;
  if (typeof value === 'number') return Math.floor(value);
  const ms = Date.parse(value);
  return Number.isFinite(ms) ? Math.floor(ms / 1000) : null;
};

/** Maps a Paddle transaction to a LogHunter plan using configured price ids (or custom_data as fallback). */
export function paddlePlanFromTransaction(data, paddleConfig) {
  const priceIds = (data?.items ?? []).map((item) => item?.price?.id).filter(Boolean);
  const mapping = [
    [paddleConfig.priceLifetime, 'lifetime'],
    [paddleConfig.priceMonthly, 'subscription'],
    [paddleConfig.priceAnnual, 'subscription']
  ];
  for (const [priceId, plan] of mapping) {
    if (priceId && priceIds.includes(priceId)) return plan;
  }
  const custom = String(data?.custom_data?.plan ?? '').toLowerCase();
  if (custom === 'pro_lifetime' || custom === 'lifetime') return 'lifetime';
  if (custom === 'pro_monthly' || custom === 'pro_annual' || custom === 'monthly' || custom === 'annual' || custom === 'subscription') return 'subscription';
  if (data?.subscription_id) return 'subscription';
  return null;
}

export function createWebhookHandlers({ store, licensing, config, deliver = async () => {}, now = () => Math.floor(Date.now() / 1000) }) {
  async function paddle(event) {
    const type = event?.event_type;
    const data = event?.data ?? {};
    const eventId = event?.event_id ?? null;

    const licenseForSubscription = (subscriptionId) =>
      store.findLicenseBySubscription(subscriptionId) ?? store.findLicenseBySource('paddle', `sub:${subscriptionId}`);

    switch (type) {
      case 'transaction.completed': {
        const plan = paddlePlanFromTransaction(data, config.paddle);
        if (!plan) {
          store.logWebhook('paddle', eventId, type, 200, 'unknown_product');
          return { status: 200, body: { ok: true, ignored: 'unknown_product' } };
        }
        const email = data.customer?.email ?? data.billing_details?.email ?? null;
        const subscriptionId = data.subscription_id ?? null;
        const periodEnd = isoToUnix(data.billing_period?.ends_at);

        if (plan === 'lifetime') {
          const result = licensing.issueLicense({
            plan: 'lifetime', email, source: 'paddle', sourceRef: `tx:${data.id}`,
            note: `Paddle transaction ${data.id}`
          });
          if (result.created) await deliver({ email, licenseKey: result.plaintextKey, plan: 'lifetime', source: 'paddle' });
          store.logWebhook('paddle', eventId, type, 200, result.created ? 'issued_lifetime' : 'duplicate');
          return { status: 200, body: { ok: true, issued: result.created, licenseId: result.license.id } };
        }

        // Subscription: one license per subscription, renewals only extend the billing period.
        const existing = subscriptionId ? licenseForSubscription(subscriptionId) : null;
        if (existing) {
          if (periodEnd) store.setExpiry(existing.id, periodEnd);
          store.logWebhook('paddle', eventId, type, 200, 'subscription_renewal');
          return { status: 200, body: { ok: true, updated: true, licenseId: existing.id } };
        }
        const sourceRef = `sub:${subscriptionId ?? data.id}`;
        const result = licensing.issueLicense({
          plan: 'subscription', email, source: 'paddle', sourceRef, subscriptionId,
          expiresAt: periodEnd ?? now() + 31 * DAY, note: `Paddle subscription ${subscriptionId ?? data.id}`
        });
        if (result.created) await deliver({ email, licenseKey: result.plaintextKey, plan: 'subscription', source: 'paddle' });
        store.logWebhook('paddle', eventId, type, 200, result.created ? 'issued_subscription' : 'duplicate');
        return { status: 200, body: { ok: true, issued: result.created, licenseId: result.license.id } };
      }

      case 'subscription.activated':
      case 'subscription.updated':
      case 'subscription.resumed':
      case 'subscription.past_due': {
        const subscriptionId = data.id;
        if (!subscriptionId) return { status: 200, body: { ok: true, ignored: 'missing_subscription_id' } };
        const periodEnd = isoToUnix(data.current_billing_period?.ends_at);
        const email = data.customer?.email ?? null;
        let license = licenseForSubscription(subscriptionId);
        if (!license) {
          const result = licensing.issueLicense({
            plan: 'subscription', email, source: 'paddle', sourceRef: `sub:${subscriptionId}`, subscriptionId,
            expiresAt: periodEnd ?? now() + 31 * DAY, note: `Paddle subscription ${subscriptionId}`
          });
          license = result.license;
          if (result.created) await deliver({ email, licenseKey: result.plaintextKey, plan: 'subscription', source: 'paddle' });
        } else {
          store.setSubscription(license.id, subscriptionId, periodEnd ?? license.expires_at, 'active');
        }
        store.logWebhook('paddle', eventId, type, 200, 'subscription_synced');
        return { status: 200, body: { ok: true, licenseId: license.id } };
      }

      case 'subscription.canceled': {
        const license = data.id ? licenseForSubscription(data.id) : null;
        if (!license) return { status: 200, body: { ok: true, ignored: 'unknown_subscription' } };
        // Access continues until the end of the paid billing period.
        const periodEnd = isoToUnix(data.current_billing_period?.ends_at);
        store.setSubscription(license.id, data.id, periodEnd ?? license.expires_at, 'active');
        store.audit('subscription_canceled', license.id, { subscriptionId: data.id, effectiveAt: periodEnd });
        store.logWebhook('paddle', eventId, type, 200, 'canceled_at_period_end');
        return { status: 200, body: { ok: true, licenseId: license.id } };
      }

      case 'subscription.paused': {
        const license = data.id ? licenseForSubscription(data.id) : null;
        if (license) store.audit('subscription_paused', license.id, { subscriptionId: data.id });
        store.logWebhook('paddle', eventId, type, 200, 'paused');
        return { status: 200, body: { ok: true } };
      }

      case 'adjustment.created': {
        const action = String(data.action ?? '').toLowerCase();
        if (!['refund', 'chargeback', 'credit'].includes(action)) return { status: 200, body: { ok: true, ignored: 'action' } };
        const subscriptionId = data.subscription_id ?? null;
        const transactionId = data.transaction_id ?? null;
        let license = subscriptionId ? licenseForSubscription(subscriptionId) : null;
        if (!license && transactionId) license = store.findLicenseBySource('paddle', `tx:${transactionId}`);
        if (license) {
          store.setStatus(license.id, 'revoked', `Paddle ${action} (${data.id})`);
          store.audit('revoked_by_adjustment', license.id, { action, adjustmentId: data.id });
        }
        store.logWebhook('paddle', eventId, type, 200, `adjustment_${action}`);
        return { status: 200, body: { ok: true, revoked: Boolean(license) } };
      }

      default:
        store.logWebhook('paddle', eventId, type, 200, 'ignored');
        return { status: 200, body: { ok: true, ignored: 'event_type' } };
    }
  }

  function gumroad(params) {
    const saleId = params.sale_id ?? null;
    const email = params.email ?? null;
    if (!saleId) return { status: 400, body: { ok: false, error: 'missing_sale_id' } };

    const flag = (v) => String(v ?? '').toLowerCase() === 'true';
    const refunded = flag(params.refunded) || flag(params.disputed) || flag(params.chargebacked);
    const existing = store.findLicenseBySource('gumroad', saleId);

    if (refunded) {
      if (existing) {
        store.setStatus(existing.id, 'revoked', 'Gumroad refund / dispute');
        store.audit('gumroad_refund', existing.id, { saleId });
      }
      store.logWebhook('gumroad', saleId, 'refunded', 200, existing ? 'revoked' : 'no_license');
      return { status: 200, body: { ok: true, revoked: Boolean(existing) } };
    }

    const productId = params.product_id ?? params.product_permalink ?? '';
    if (config.gumroad.productLifetime && productId && productId !== config.gumroad.productLifetime) {
      store.logWebhook('gumroad', saleId, 'sale', 200, 'other_product');
      return { status: 200, body: { ok: true, ignored: 'other_product' } };
    }

    if (existing) {
      store.logWebhook('gumroad', saleId, 'sale', 200, 'duplicate');
      return { status: 200, body: { ok: true, licenseId: existing.id, created: false } };
    }

    const result = licensing.issueLicense({
      plan: 'lifetime', email, source: 'gumroad', sourceRef: saleId,
      licenseKey: params.license_key ?? null, note: `Gumroad sale ${saleId}`
    });
    if (result.created) {
      deliver({ email, licenseKey: result.plaintextKey, plan: 'lifetime', source: 'gumroad' }).catch(() => {});
    }
    store.logWebhook('gumroad', saleId, 'sale', 200, result.created ? 'issued_lifetime' : 'duplicate');
    return { status: 200, body: { ok: true, licenseId: result.license.id, created: result.created } };
  }

  return { paddle, gumroad };
}
