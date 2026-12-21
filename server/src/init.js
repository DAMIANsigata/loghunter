#!/usr/bin/env node
/**
 * One-time initialisation for a new deployment:
 *  - creates the ECDSA P-256 signing key pair if it does not exist
 *  - creates the SQLite database
 *  - prints the public key that must be embedded in the desktop app
 */
import fs from 'node:fs';
import path from 'node:path';
import crypto from 'node:crypto';
import { config } from './config.js';
import { openDb } from './db.js';

fs.mkdirSync(path.dirname(config.dbPath), { recursive: true });
fs.mkdirSync(path.dirname(config.privateKeyPath), { recursive: true });

let created = false;
if (!fs.existsSync(config.privateKeyPath)) {
  const { publicKey, privateKey } = crypto.generateKeyPairSync('ec', { namedCurve: 'prime256v1' });
  const privPem = privateKey.export({ type: 'pkcs8', format: 'pem' });
  const pubPem = publicKey.export({ type: 'spki', format: 'pem' });
  fs.writeFileSync(config.privateKeyPath, privPem, { mode: 0o600 });
  fs.writeFileSync(config.publicKeyPath, pubPem, { mode: 0o644 });
  created = true;
  console.log('Created a new signing key pair:');
  console.log('  private:', config.privateKeyPath, '(keep secret — never ship it with the app)');
  console.log('  public :', config.publicKeyPath, '(safe to publish; embed it in the desktop app)');
} else {
  console.log('Signing key already exists:', config.privateKeyPath);
  if (!fs.existsSync(config.publicKeyPath)) {
    const priv = fs.readFileSync(config.privateKeyPath, 'utf8');
    fs.writeFileSync(config.publicKeyPath, crypto.createPublicKey(priv).export({ type: 'spki', format: 'pem' }));
    console.log('Recreated the public key from the private key:', config.publicKeyPath);
  }
}

const db = openDb(config.dbPath);
db.close();
console.log('Database ready:', config.dbPath);
console.log('');
console.log('Next steps:');
console.log('  1. Put the public key into src/LogHunter.Core/Resources/license-public-key.pem (must match the server key).');
console.log('  2. Set ADMIN_TOKEN, PADDLE_* and GUMROAD_* in .env (see .env.example).');
console.log('  3. Start the server with: npm start');
if (created) console.log('  4. IMPORTANT: rebuild and republish the desktop app so it embeds the new public key.');
