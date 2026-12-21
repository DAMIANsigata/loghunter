import crypto from 'node:crypto';

const ALPHABET = '0123456789ABCDEFGHJKMNPQRSTVWXYZ'; // Crockford-style: no I, L, O, U

/** Generates a LogHunter license key such as LH-PRO-7K2Q-9XMD-4BTV-R8WN. */
export function generateLicenseKey(kind = 'PRO', groups = 4) {
  const bytes = crypto.randomBytes(groups * 4);
  let key = `LH-${kind}`;
  for (let g = 0; g < groups; g++) {
    key += '-';
    for (let i = 0; i < 4; i++) key += ALPHABET[bytes[g * 4 + i] & 31];
  }
  return key;
}

/** Keys are compared ignoring case, spaces and dashes so users can type them however they like. */
export function normalizeKey(key) {
  return String(key ?? '').toUpperCase().replace(/[^A-Z0-9]/g, '');
}

/** The value stored in the database: a SHA-256 of the normalized key (never the raw lookup form). */
export function hashKey(key) {
  return crypto.createHash('sha256').update('loghunter-key|' + normalizeKey(key)).digest('hex');
}

/** Masked key shown in the app and in logs, e.g. LH-PRO-****-****-****-R8WN. */
export function maskKey(key) {
  const parts = String(key ?? '').toUpperCase().split('-').filter(Boolean);
  if (parts.length >= 4) {
    return `${parts.slice(0, 2).join('-')}-****-****-****-${parts[parts.length - 1]}`;
  }
  const compact = normalizeKey(key);
  if (compact.length < 8) return '****';
  return `${compact.slice(0, 4)}-****-${compact.slice(-4)}`;
}

export function sha256(text) {
  return crypto.createHash('sha256').update(text).digest('hex');
}

export function randomId(prefix = 'lic') {
  return `${prefix}_${crypto.randomBytes(8).toString('hex')}`;
}
