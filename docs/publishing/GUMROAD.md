# Publishing LogHunter on Gumroad

Status: **prepared, not submitted.** No Gumroad account was created on your behalf.

Gumroad is the recommended channel for **Pro Lifetime (€29.99)** because it pays Moldova-based creators to a local bank account in MDL and can issue license keys that LogHunter accepts directly.

## 1. Prerequisites

- Gumroad account (free) with a verified payout method: Settings → Payments → choose **bank account** (Moldova is supported: payout currency **MDL**, local minimum **500 MDL**; threshold = larger of $100 and 500 MDL) or PayPal (2% fee, USD).
- The finished installer: `release/installer/LogHunter-Setup-1.0.0.exe` (+ checksum).
- Marketing copy: `release/marketing/GUMROAD-SALES-PAGE.md`, screenshots in `release/screenshots/`, logo and cover in `release/icons/` (Gumroad cover 1280×720 recommended).
- Licensing server deployed (§5) so keys activate.

## 2. Product setup

1. **Products → New product → Digital product**.
2. Name: **LogHunter Pro Lifetime**; price **€29.99** (or set the price in USD if Gumroad requires; keep the app's `pricing.json` consistent).
3. Description: copy from `release/marketing/GUMROAD-SALES-PAGE.md` ("Sales page copy").
4. **Content**: upload `LogHunter-Setup-1.0.0.exe` (and optionally a `README.txt` with installation notes).
5. **Settings → Generate a unique license key per sale** (this is what makes Gumroad send each buyer a key like `GR-…`; LogHunter accepts it).
6. Cover image and up to 5–8 gallery images from `release/screenshots/` and `release/icons/banner-1280x720.png`.
7. Refund policy: state the 14-day policy from `TERMS-OF-SERVICE.md`.
8. Optionally create a **second product "LogHunter Pro Monthly"** (€5.99/month membership) and **"Pro Annual"** (€49.99/year) — but subscriptions are better on Paddle because Gumroad subscriptions send different ping events; if you do it on Gumroad, handle `subscription_*` fields via the delivery webhook.
9. Publish the product **only after** the licensing server is live and the Ping is configured (§5).

## 3. Free package

Gumroad "Free" product: create a second product **LogHunter Free** at €0 with the same installer (or a "pay what you want" with €0 minimum). The Free edition needs no license key. This gives you a Gumroad-hosted download link you can also reference on GitHub/Product Hunt.

## 4. License key delivery integration

- In the product → **Advanced → Ping** (or Settings → Advanced):
  - Ping URL: `https://<your-licensing-api>/webhooks/gumroad`
  - If Gumroad shows a **signing secret**, copy it to `GUMROAD_SIGNING_SECRET` in `server/.env`. If signing is off, use the ping URL `https://…/webhooks/gumroad?secret=<GUMROAD_PING_SECRET>` and set the same value in `server/.env`.
- Set `GUMROAD_PRODUCT_LIFETIME=<product id>` in `server/.env` (Product ID is shown in the license key block / API `GET /v2/products`).
- Flow: sale → Gumroad pings the server with the sale + `license_key` → server stores `sha256(license_key)` as a lifetime license → buyer enters the key from the Gumroad receipt in LogHunter → **Activate**. Refund/dispute → ping with `refunded=true` → license revoked.
- If Gumroad licenses are not enabled, the server generates its own `LH-PRO-…` key; retrieve it with `node server/src/admin-cli.js list --reveal` and e-mail it manually (or set `LICENSE_DELIVERY_WEBHOOK`).

## 5. Licensing server (so the keys work)

1. Deploy `server/` to a small VPS (Node 22.5+) with HTTPS, e.g. Caddy → `127.0.0.1:8787`.
2. `npm run init`; copy `keys/license-public-key.pem` to `src/LogHunter.Core/Resources/license-public-key.pem`, rebuild and republish the app (it must embed the same public key).
3. `.env`: `ADMIN_TOKEN`, `GUMROAD_SIGNING_SECRET`, `GUMROAD_PRODUCT_LIFETIME`, `PORT`, `DB_PATH`.
4. Set the app's API URL: it is compiled in as `https://api.loghunter.app`. Either point that domain to the VPS, or put `%LOCALAPPDATA%\LogHunter\config.json` with `{ "apiBaseUrl": "https://your-domain" }` (configurable per install) or build with a different default.
5. Verify: `curl https://<api>/v1/health` → `{"ok":true,…}`.

## 6. Publishing checklist

- [ ] Payout method verified (Moldindconbank IBAN in MDL, or PayPal).
- [ ] Product live with installer file, cover, gallery images, description.
- [ ] "Generate a unique license key per sale" enabled.
- [ ] Ping URL + secret configured; a **test sale** (Gumroad test purchase or a 100%-off code) created a license (see `node server/src/admin-cli.js list`).
- [ ] The buyer's Gumroad license key activates in LogHunter and shows **Pro Lifetime**.
- [ ] A refund revokes the license (admin list shows `revoked`).
- [ ] Free product published (optional).
- [ ] Sales page mentions that LogHunter is heuristic, local and not an antivirus/SIEM replacement.
