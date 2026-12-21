import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const __dirname = path.dirname(fileURLToPath(import.meta.url));
export const SERVER_ROOT = path.resolve(__dirname, '..');

function loadDotEnv() {
  const file = path.join(SERVER_ROOT, '.env');
  if (!fs.existsSync(file)) return;
  for (const line of fs.readFileSync(file, 'utf8').split(/\r?\n/)) {
    const m = line.match(/^\s*([A-Za-z0-9_]+)\s*=\s*(.*)\s*$/);
    if (!m) continue;
    let value = m[2].trim();
    if ((value.startsWith('"') && value.endsWith('"')) || (value.startsWith("'") && value.endsWith("'"))) value = value.slice(1, -1);
    if (process.env[m[1]] === undefined) process.env[m[1]] = value;
  }
}

loadDotEnv();

const num = (v, fallback) => (Number.isFinite(Number(v)) && Number(v) > 0 ? Number(v) : fallback);

export const config = {
  root: SERVER_ROOT,
  host: process.env.HOST || '127.0.0.1',
  port: num(process.env.PORT, 8787),
  dbPath: process.env.DB_PATH || path.join(SERVER_ROOT, 'data', 'licenses.db'),
  privateKeyPath: process.env.PRIVATE_KEY_PATH || path.join(SERVER_ROOT, 'keys', 'license-private-key.pem'),
  publicKeyPath: process.env.PUBLIC_KEY_PATH || path.join(SERVER_ROOT, 'keys', 'license-public-key.pem'),
  adminToken: process.env.ADMIN_TOKEN || '',
  allowTestIssue: process.env.ALLOW_TEST_ISSUE === '1',
  pricingPath: process.env.PRICING_PATH || path.join(SERVER_ROOT, 'pricing.json'),
  releasesPath: process.env.RELEASES_PATH || path.join(SERVER_ROOT, 'releases.json'),
  deliveryWebhookUrl: process.env.LICENSE_DELIVERY_WEBHOOK || '',
  deliveryWebhookToken: process.env.LICENSE_DELIVERY_WEBHOOK_TOKEN || '',
  maxDevicesDefault: num(process.env.MAX_DEVICES_DEFAULT, 2),
  lifetimeGraceDays: num(process.env.LIFETIME_GRACE_DAYS, 30),
  subscriptionGraceDays: num(process.env.SUBSCRIPTION_GRACE_DAYS, 14),
  webhookToleranceSeconds: num(process.env.WEBHOOK_TOLERANCE_SECONDS, 300),
  adminOrigins: (process.env.CORS_ORIGINS || '*').split(',').map(s => s.trim()),
  paddle: {
    apiBase: process.env.PADDLE_ENVIRONMENT === 'sandbox' ? 'https://sandbox-api.paddle.com' : 'https://api.paddle.com',
    apiKey: process.env.PADDLE_API_KEY || '',
    webhookSecret: process.env.PADDLE_WEBHOOK_SECRET || '',
    priceLifetime: process.env.PADDLE_PRICE_LIFETIME || '',
    priceMonthly: process.env.PADDLE_PRICE_MONTHLY || '',
    priceAnnual: process.env.PADDLE_PRICE_ANNUAL || ''
  },
  gumroad: {
    signingSecret: process.env.GUMROAD_SIGNING_SECRET || '',
    pingSecret: process.env.GUMROAD_PING_SECRET || '',
    productLifetime: process.env.GUMROAD_PRODUCT_LIFETIME || '',
    apiBase: 'https://api.gumroad.com/v2'
  }
};

export const PRO_FEATURES = [
  'advanced_rules',
  'event_correlation',
  'continuous_monitoring',
  'pdf_reporting',
  'custom_rules',
  'investigations',
  'rule_updates',
  'priority_support'
];

export const PRODUCT_ID = 'loghunter';
