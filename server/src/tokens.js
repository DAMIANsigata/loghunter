import crypto from 'node:crypto';

/**
 * Signs a license token: base64url(payload JSON) + "." + base64url(ECDSA P-256 / SHA-256 DER signature).
 * The desktop app verifies the token with the embedded public key only.
 */
export function signToken(claims, privateKeyPem) {
  const payload = Buffer.from(JSON.stringify(claims), 'utf8').toString('base64url');
  const signature = crypto.sign('sha256', Buffer.from(payload, 'ascii'), crypto.createPrivateKey(privateKeyPem));
  return `${payload}.${signature.toString('base64url')}`;
}

export function verifyToken(token, publicKeyPem) {
  try {
    if (typeof token !== 'string') return null;
    const dot = token.indexOf('.');
    if (dot <= 0 || dot >= token.length - 1) return null;
    const payload = token.slice(0, dot);
    const signature = Buffer.from(token.slice(dot + 1), 'base64url');
    const ok = crypto.verify('sha256', Buffer.from(payload, 'ascii'), crypto.createPublicKey(publicKeyPem), signature);
    if (!ok) return null;
    const claims = JSON.parse(Buffer.from(payload, 'base64url').toString('utf8'));
    if (!claims || claims.v !== 1 || claims.prod !== 'loghunter') return null;
    return claims;
  } catch {
    return null;
  }
}
