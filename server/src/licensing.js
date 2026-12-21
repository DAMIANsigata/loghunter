import crypto from 'node:crypto';
import { PRO_FEATURES } from './config.js';
import * as keys from './keys.js';
import { signToken, verifyToken } from './tokens.js';

const DAY = 86400;

/**
 * Core licensing rules.
 * - License keys are random; only a SHA-256 hash is used for lookups.
 * - Activations are bound to a device id (a hash of the Windows MachineGuid).
 * - Tokens are signed with the server's private key; the client verifies them offline.
 * - The server enforces device limits, revocation, subscription expiry and grace periods.
 */
export function createLicensing({ store, settings, privateKeyPem, publicKeyPem, now = () => Math.floor(Date.now() / 1000) }) {
  const cfg = settings;

  function publicLicense(license) {
    return {
      id: license.id,
      plan: license.plan,
      status: license.status,
      email: license.email ?? null,
      expiresAt: license.expires_at ?? null,
      maxDevices: license.max_devices,
      devicesActive: store.countActivations(license.id),
      keyMask: license.key_mask
    };
  }

  /** Returns { ok, code?, message? } describing whether the license may grant Pro right now. */
  function effectiveStatus(license, at = now()) {
    if (!license) return { ok: false, code: 'not_found', message: 'This license no longer exists.' };
    if (license.status === 'revoked') return { ok: false, code: 'revoked', message: 'This license has been revoked.' };
    if (license.plan === 'subscription') {
      if (!license.expires_at) return { ok: false, code: 'expired', message: 'This subscription has no active billing period.' };
      if (at > license.expires_at + cfg.subscriptionGraceDays * DAY) {
        return { ok: false, code: 'expired', message: 'This subscription has expired. Renew it to re-enable Pro features.' };
      }
    }
    return { ok: true };
  }

  function tokenFor(license, deviceId) {
    const t = now();
    const isSubscription = license.plan === 'subscription';
    const claims = {
      v: 1,
      lid: license.id,
      keyMask: license.key_mask,
      plan: license.plan,
      prod: 'loghunter',
      did: deviceId,
      iat: t,
      nbf: t - 60,
      grace: isSubscription && license.expires_at ? license.expires_at + cfg.subscriptionGraceDays * DAY : t + cfg.lifetimeGraceDays * DAY,
      feats: PRO_FEATURES,
      status: license.status,
      devicesActive: store.countActivations(license.id),
      maxDevices: license.max_devices
    };
    if (isSubscription && license.expires_at) claims.exp = license.expires_at;
    if (license.email) claims.email = license.email;
    return signToken(claims, privateKeyPem);
  }

  function validateActivationInput(body) {
    const deviceId = typeof body?.deviceId === 'string' ? body.deviceId.trim() : '';
    if (!deviceId || deviceId.length < 8 || deviceId.length > 128) return null;
    return deviceId;
  }

  function activate(body) {
    const deviceId = validateActivationInput(body);
    if (!deviceId) return { status: 400, body: { ok: false, error: 'invalid_request', message: 'A valid deviceId is required.' } };
    const key = typeof body?.key === 'string' ? body.key.trim() : '';
    if (!key) return { status: 400, body: { ok: false, error: 'missing_key', message: 'Enter a license key.' } };

    const license = store.findLicenseByKeyHash(keys.hashKey(key));
    if (!license) return { status: 404, body: { ok: false, error: 'invalid_key', message: 'This license key was not found. Check the key and try again.' } };

    const eff = effectiveStatus(license);
    if (!eff.ok) return { status: 403, body: { ok: false, error: eff.code, message: eff.message } };

    const existing = store.findActivation(license.id, deviceId);
    const active = store.countActivations(license.id);
    if (!existing && active >= license.max_devices) {
      return {
        status: 409,
        body: {
          ok: false, error: 'device_limit',
          message: `This license is already activated on ${active} of ${license.max_devices} devices. Deactivate another device first.`,
          devicesActive: active, maxDevices: license.max_devices
        }
      };
    }

    store.upsertActivation(license.id, deviceId, body.deviceName, body.appVersion, body.os);
    store.audit('activate', license.id, { deviceId: deviceId.slice(0, 8) + '…', appVersion: body.appVersion ?? null });
    return { status: 200, body: { ok: true, token: tokenFor(license, deviceId), license: publicLicense(license) } };
  }

  function validate(body) {
    const deviceId = validateActivationInput(body);
    if (!deviceId) return { status: 400, body: { ok: false, error: 'invalid_request', message: 'A valid deviceId is required.' } };
    const claims = verifyToken(body?.token, publicKeyPem);
    if (!claims) return { status: 401, body: { ok: false, error: 'invalid_token', message: 'The license token is not valid.' } };
    if (claims.did !== deviceId) return { status: 409, body: { ok: false, error: 'device_mismatch', message: 'This license token belongs to another device.' } };

    const license = store.findLicenseById(claims.lid);
    if (!license) return { status: 404, body: { ok: false, error: 'not_found', message: 'This license no longer exists.' } };
    const eff = effectiveStatus(license);
    if (!eff.ok) return { status: 403, body: { ok: false, error: eff.code, message: eff.message } };

    const activation = store.findActivation(license.id, deviceId);
    if (!activation) return { status: 409, body: { ok: false, error: 'device_mismatch', message: 'This device is no longer activated for this license. Activate the key again.' } };

    store.upsertActivation(license.id, deviceId, activation.device_name, body.appVersion ?? activation.app_version, activation.os);
    return { status: 200, body: { ok: true, token: tokenFor(license, deviceId), license: publicLicense(license) } };
  }

  function deactivate(body) {
    const deviceId = validateActivationInput(body);
    if (!deviceId) return { status: 400, body: { ok: false, error: 'invalid_request', message: 'A valid deviceId is required.' } };
    const claims = verifyToken(body?.token, publicKeyPem);
    if (!claims) return { status: 401, body: { ok: false, error: 'invalid_token', message: 'The license token is not valid.' } };
    if (claims.did !== deviceId) return { status: 409, body: { ok: false, error: 'device_mismatch', message: 'This license token belongs to another device.' } };

    const deleted = store.deleteActivation(claims.lid, deviceId);
    store.audit('deactivate', claims.lid, { deviceId: deviceId.slice(0, 8) + '…', deleted });
    return { status: 200, body: { ok: true, deactivated: deleted } };
  }

  /**
   * Creates a license after a verified purchase (Paddle, Gumroad or admin).
   * Idempotent for the same (source, sourceRef) pair.
   */
  function issueLicense({ plan = 'lifetime', email = null, source, sourceRef = null, subscriptionId = null, expiresAt = null, licenseKey = null, maxDevices = null, note = null }) {
    if (sourceRef) {
      const existing = store.findLicenseBySource(source, sourceRef);
      if (existing) return { license: existing, created: false, plaintextKey: existing.license_key };
    }

    let key = licenseKey && String(licenseKey).trim().length >= 8 ? String(licenseKey).trim().toUpperCase() : keys.generateLicenseKey(plan === 'lifetime' ? 'PRO' : 'SUB');
    let hash = keys.hashKey(key);
    const clash = store.findLicenseByKeyHash(hash);
    if (clash) {
      if (sourceRef && clash.source === source && clash.source_ref === sourceRef) return { license: clash, created: false, plaintextKey: clash.license_key };
      if (source === 'gumroad' && licenseKey) {
        // The same Gumroad key was seen before (for example when a product is re-issued). Return the existing license.
        return { license: clash, created: false, plaintextKey: clash.license_key };
      }
      key = keys.generateLicenseKey(plan === 'lifetime' ? 'PRO' : 'SUB');
      hash = keys.hashKey(key);
    }

    const record = store.insertLicense({
      id: keys.randomId('lic'),
      keyHash: hash,
      licenseKey: key,
      keyMask: keys.maskKey(key),
      plan,
      email,
      source,
      sourceRef,
      subscriptionId,
      expiresAt,
      maxDevices: maxDevices ?? cfg.maxDevicesDefault,
      note,
      status: 'active'
    });
    store.audit('issue', record.id, { plan, source, ref: sourceRef });
    return { license: record, created: true, plaintextKey: key };
  }

  return { activate, validate, deactivate, issueLicense, tokenFor, effectiveStatus, publicLicense, now };
}
