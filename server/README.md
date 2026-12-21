# LogHunter licensing server

Node.js (>= 22.5) backend with **zero npm dependencies** (`node:http`, `node:sqlite`, `node:crypto`).
It issues the signed license tokens the desktop app verifies, enforces device limits and subscription expiry, receives Paddle and Gumroad webhooks, and serves the pricing and release feeds.

Created by Damian Gherman · https://github.com/DAMIANsigata

## Quick start

```bash
cd server
npm run init                 # creates keys/license-private-key.pem (+ public key) and data/licenses.db
cp .env.example .env         # fill ADMIN_TOKEN, PADDLE_*, GUMROAD_*
npm start                    # http://127.0.0.1:8787
npm test                     # 17 tests (node --test)
```

The public key (`keys/license-public-key.pem`) must be identical to `src/LogHunter.Core/Resources/license-public-key.pem` in the app. If you generate new keys, copy the public key there, rebuild and republish the app.

## API

| Method & path | Auth | Purpose |
|---|---|---|
| `GET /v1/health` | – | liveness: `{ "ok": true }` |
| `GET /v1/pricing` | – | serves `pricing.json` (edit prices without rebuilding the app) |
| `GET /v1/releases/latest?channel=stable\|beta` | – | latest published release from `releases.json` (404 while `published:false`) |
| `POST /v1/activate` | – | `{ key, deviceId, deviceName, appVersion, os }` → `{ ok:true, token, license }` or `{ ok:false, error }` (`invalid_key`, `revoked`, `expired`, `device_limit`) |
| `POST /v1/validate` | – | `{ token, deviceId, appVersion }` → refreshed `{ token }`; `revoked` / `expired` / `device_mismatch` / `invalid_token` |
| `POST /v1/deactivate` | – | `{ token, deviceId }` → frees the device slot |
| `POST /v1/checkout` | – | `{ planId, email? }` → creates a Paddle transaction and returns `checkoutUrl` (needs `PADDLE_API_KEY` + price IDs) |
| `POST /v1/test/issue` | only if `ALLOW_TEST_ISSUE=1` | `{ plan, email?, ref? }` → `{ key }` for development/tests |
| `POST /webhooks/paddle` | `Paddle-Signature` HMAC | `transaction.completed`, `subscription.activated/updated/resumed/past_due/canceled/paused`, `adjustment.created` |
| `POST /webhooks/gumroad` | `X-Gumroad-Signature` HMAC or `?secret=` | sale → lifetime license bound to the Gumroad license key; refund/dispute → revoke |
| `GET /admin/stats` | Bearer | counts |
| `GET /admin/licenses?reveal=1` | Bearer | list licenses (keys masked unless `reveal=1`) |
| `POST /admin/licenses` | Bearer | `{ plan, email?, count?, expiresInDays?, maxDevices?, note? }` → create |
| `GET /admin/licenses/:id?reveal=1` | Bearer | license + activations |
| `POST /admin/licenses/:id/revoke` / `reinstate` | Bearer | change status |
| `POST /admin/licenses/:id/extend` | Bearer | `{ days }` |
| `POST /admin/licenses/:id/deactivate-all` | Bearer | free all device slots |

Errors are JSON: `{ "ok": false, "error": "code", "message": "human text" }`.

## Token format

`base64url(payload).base64url(signature)` — ECDSA P-256 / SHA-256 (DER). Payload claims:

```json
{ "v":1, "lid":"lic_…", "keyMask":"LH-PRO-****-****-****-7K2Q", "plan":"lifetime|subscription", "prod":"loghunter",
  "did":"<device hash>", "iat":1766000000, "nbf":1765999940, "exp":null, "grace":1768592000,
  "feats":["advanced_rules", "…"], "email":"buyer@example.com", "status":"active", "devicesActive":1, "maxDevices":2 }
```

- Lifetime: no `exp`; `grace = iat + LIFETIME_GRACE_DAYS` (30) → the app must validate online at least every 30 days to keep Pro.
- Subscription: `exp = end of paid period`; `grace = exp + SUBSCRIPTION_GRACE_DAYS` (14).
- Revocation: the app sees `revoked` at the next validation and clears its token.

## Environment (`.env`)

See `.env.example`. Key variables: `PORT`, `HOST`, `DB_PATH`, `PRIVATE_KEY_PATH`, `ADMIN_TOKEN`, `ALLOW_TEST_ISSUE`, `MAX_DEVICES_DEFAULT=2`, `LIFETIME_GRACE_DAYS=30`, `SUBSCRIPTION_GRACE_DAYS=14`, `WEBHOOK_TOLERANCE_SECONDS=300`, `PADDLE_ENVIRONMENT`, `PADDLE_API_KEY`, `PADDLE_WEBHOOK_SECRET`, `PADDLE_PRICE_LIFETIME`, `PADDLE_PRICE_MONTHLY`, `PADDLE_PRICE_ANNUAL`, `GUMROAD_SIGNING_SECRET`, `GUMROAD_PING_SECRET`, `GUMROAD_PRODUCT_LIFETIME`, `LICENSE_DELIVERY_WEBHOOK`, `LICENSE_DELIVERY_WEBHOOK_TOKEN`, `CORS_ORIGINS`.
`PRICING_PATH` and `RELEASES_PATH` let you point to the files served at `/v1/pricing` and `/v1/releases/latest`.

## Deploy (recommended)

A single small VPS (Hetzner CX22, 2 vCPU / 4 GB) is more than enough.

```bash
# on the server (Ubuntu 24.04, Node 22+ installed)
sudo useradd --system --home /opt/loghunter --shell /usr/sbin/nologin loghunter
sudo mkdir -p /opt/loghunter && sudo chown loghunter: /opt/loghunter
# copy the server/ folder to /opt/loghunter, then:
cd /opt/loghunter && sudo -u loghunter npm run init && sudo -u loghunter cp .env.example .env   # edit .env
sudo cp deploy/loghunter-license.service /etc/systemd/system/ && sudo systemctl enable --now loghunter-license
```

`deploy/Caddyfile` shows the HTTPS reverse proxy (Let's Encrypt). The server binds to `127.0.0.1`; do not expose port 8787 directly. Back up `data/licenses.db` (and `keys/license-private-key.pem` offline).

Docker: `docker build -t loghunter-license . && docker run -p 8787:8787 -v lhdata:/app/data -v lhkeys:/app/keys --env-file .env loghunter-license` (see `Dockerfile`).

## Admin CLI

```bash
node src/admin-cli.js list [--reveal]
node src/admin-cli.js create --plan lifetime --email buyer@example.com [--count 5] [--note "order #"]
node src/admin-cli.js create --plan subscription --days 365 --email buyer@example.com
node src/admin-cli.js show <licenseId> [--reveal]
node src/admin-cli.js revoke <licenseId> | reinstate <licenseId>
node src/admin-cli.js extend <licenseId> --days 30
node src/admin-cli.js deactivate-all <licenseId>
node src/admin-cli.js stats
```

## Security notes

- Only the public key is shipped in the app; the private key stays on the server (keep it out of git — `server/keys/*.pem` is git-ignored except the public key you choose to commit).
- `ADMIN_TOKEN` must be a long random string (`openssl rand -hex 32`); admin routes are disabled when it is empty.
- Webhook signatures are verified against the raw body with a timestamp tolerance; invalid signatures get HTTP 401.
- Rate limits: activate 20/min, validate 60/min, deactivate 20/min, checkout 20/min, test issue 10/min per IP.
- The server never receives or stores card data.

## Tests

`npm test` runs `test/server.test.js` with `node --test`: key format, token signing, activation lifecycle, device limits, deactivation, revocation, subscription expiry/grace, Paddle and Gumroad signature verification and event handling (issue, idempotency, renewal, update, cancel, refund), admin API, pricing/release endpoints.
