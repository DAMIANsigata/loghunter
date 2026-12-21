# Payment setup for a Moldova-based seller (PayPal, Moldindconbank, Paynet)

This guide is for the LogHunter seller account: **Damian Gherman, Republic of Moldova**, with a PayPal account and bank cards at Moldindconbank and Paynet. It explains how money reaches you for each checkout option that LogHunter supports, and what to configure in the licensing server.

> Facts below were checked against official platform pages in **December 2026**. Platforms change their rules: re-check the linked pages before going live.

## 1. The short answer

| Checkout option | Fees (official, Dec 2026) | Can it pay you in Moldova? | What you need | Use it for |
|---|---|---|---|---|
| **Gumroad** (merchant of record) | 10% + $0.50 per direct sale (card processing 2.9% + $0.30 not included in Gumroad's fee), 30% flat for Discover marketplace sales | **Yes** – bank payout in **MDL**, minimum 500 MDL; effective threshold is the larger of $100 and the local minimum. Otherwise PayPal payout (2% fee, USD) | Gumroad account + payout details (Moldindconbank IBAN) | **Pro Lifetime** (one-time €29.99) – start here |
| **Paddle Billing** (merchant of record) | 5% + $0.50 per Checkout transaction, no monthly fee | **Likely yes** – Moldova is not on Paddle's unsupported-countries list; Paddle pays sellers by bank transfer / Payoneer. Confirm payout details during onboarding | Paddle seller account (KYC, individual or company), bank details | **Pro Monthly / Pro Annual** subscriptions |
| **PayPal** (you are the merchant) | PayPal's own merchant fees | **Yes** – Moldova is supported for send/receive/withdraw; MDL is not a PayPal balance currency (balances in USD/EUR), withdraw to your Moldindconbank card/account | PayPal Business account | Backup / manual orders; you handle VAT yourself |
| **Stripe** | – | **No** – Stripe does not list Moldova as a supported country | – | – |
| **Paynet card** | – | Local card/wallet: not a payout destination of Gumroad/Paddle | – | Use your **Moldindconbank** account (IBAN) as the payout account |

**Recommended path now:**
1. **Gumroad** for Pro Lifetime → payout to Moldindconbank in MDL (or PayPal if you prefer). Gumroad also generates license keys that LogHunter accepts directly (see §3).
2. **Paddle** for the monthly/annual subscriptions (it is a merchant of record, so VAT/sales tax worldwide is handled for you).
3. Keep **PayPal** as a fallback: for a manual sale, create a PayPal invoice or PayPal.Me link, and issue the license key with the admin CLI after the payment arrives.

## 2. Why a merchant of record (MoR) matters for Moldova

When you sell digital software to consumers in the EU, UK or other countries, someone must collect and remit VAT/sales tax. As a non-EU seller you would have to register for the **EU non-Union One-Stop-Shop (OSS)** in one EU member state (no €10,000 threshold applies to the non-Union scheme) and file returns there. Paddle and Gumroad are the merchant of record: **they** calculate, collect and remit the tax, and they pay you the net amount. That is the main reason to sell through them instead of a plain PayPal button.

If you do take a payment directly through PayPal, the tax responsibility is yours. For a handful of manual sales this is manageable, but document it with an accountant.

## 3. Gumroad – Pro Lifetime (do this first)

1. Create a Gumroad account and set your **payout method** in Settings → Payments. Choose the bank account at **Moldindconbank** (MDL) – expected threshold: max($100, 500 MDL). PayPal payout is also possible (2% fee, USD).
2. Create the product: **LogHunter Pro Lifetime**, price €29.99 (or USD equivalent).
3. In the product settings, enable **Generate license keys** (Settings → Generate a unique license key per sale). Each buyer then receives a key like `GR-XXXX-…` with their receipt.
4. Copy the product ID (shown in the license-key block / `GET /v2/products`) and set it as `GUMROAD_PRODUCT_LIFETIME` in `server/.env`.
5. Enable **Ping**: put your webhook URL `https://<your-api-domain>/webhooks/gumroad` in the Ping URL field. If Gumroad shows a signing secret for ping, copy it to `GUMROAD_SIGNING_SECRET`.
6. When a sale happens, Gumroad pings the server with the sale and its `license_key`. The server stores `sha256(license_key)` as the license → the buyer enters that exact key in LogHunter → **Activate**.
7. A refund or dispute sends another ping with `refunded=true` → the server revokes the license automatically.

Why this path fits your situation: it needs no company registration, pays to a Moldovan bank account in MDL, and Gumroad does the invoicing/tax.

## 4. Paddle – subscriptions (Pro Monthly €5.99 / Pro Annual €49.99)

1. Sign up at paddle.com as a seller (individual or company). Moldova is not on Paddle's unsupported list; complete KYC and add your payout details (bank transfer to Moldindconbank or Payoneer – whatever Paddle offers you during onboarding).
2. Create three prices in Paddle: lifetime (one-time), monthly (recurring), annual (recurring).
3. Set in `server/.env`: `PADDLE_API_KEY`, `PADDLE_WEBHOOK_SECRET`, `PADDLE_PRICE_LIFETIME`, `PADDLE_PRICE_MONTHLY`, `PADDLE_PRICE_ANNUAL`.
4. Add a notification destination: `https://<your-api-domain>/webhooks/paddle` with events `transaction.completed`, `subscription.activated`, `subscription.updated`, `subscription.canceled`, `subscription.paused`, `adjustment.created`.
5. Set `checkoutUrl` in `server/pricing.json` (and `src/LogHunter.Core/Resources/pricing.json` for the bundled fallback) to your Paddle checkout links, or call `POST /v1/checkout` with `{ "planId": "pro_monthly" }` to create a transaction and return Paddle's checkout URL.
6. Paddle Billing does not issue license keys itself (that was Paddle Classic). The server creates a LogHunter license on `transaction.completed` and hands the key to the delivery hook (`LICENSE_DELIVERY_WEBHOOK`) so your e-mail / automation sends it to the buyer. See `server/README.md`.
7. Paddle fee: **5% + $0.50** per transaction.

## 5. PayPal (direct)

- Use it for manual orders, sponsorships or as a Gumroad payout channel.
- **Never** ask buyers for card details; send a PayPal invoice or a PayPal.Me link in a browser window.
- After payment is confirmed in your PayPal account, issue a key from the server console:
  `node server/src/admin-cli.js create --plan lifetime --email buyer@example.com --note "PayPal order #123"`
- Mark the sale in your books; the PayPal e-mail receipt is your invoice. For EU consumers remember VAT (see §2).
- PayPal balances in Moldova are held in USD/EUR (MDL is not a balance currency). Withdraw to your Moldindconbank card/account.

## 6. Paynet

Paynet is a Moldovan payment network / card product. It is useful for local spending, but it is **not** a payout account of Gumroad/Paddle and it does not receive international bank payouts. Use your **Moldindconbank** bank account (IBAN) as the payout account everywhere, and keep the Paynet card as a personal card.

## 7. What to change in LogHunter's pricing

The app shows plans from `pricing.json` (bundled + server `/v1/pricing` + optional local override). Each paid plan has a `checkoutUrl`:

```json
{ "id": "pro_lifetime", "checkoutUrl": "https://damian.gumroad.com/l/loghunter-pro" },
{ "id": "pro_monthly",  "checkoutUrl": "https://damian.gumroad.com/l/loghunter-monthly" },
{ "id": "pro_annual",   "checkoutUrl": "https://damian.gumroad.com/l/loghunter-annual" }
```

Valid values: a Gumroad product URL, a Paddle payment-link URL, or your own landing page URL that routes to the right checkout. No rebuild is needed: update `server/pricing.json` (served at `/v1/pricing`) or put a `pricing.json` next to `loghunter.db` (override).

## 8. Checklist before you sell

- [ ] Gumroad product live, license keys enabled, Ping configured, payout verified.
- [ ] `GUMROAD_PRODUCT_LIFETIME` and `GUMROAD_SIGNING_SECRET` set on the server.
- [ ] Paddle (if used) approved, webhook destination verified, price IDs set.
- [ ] Test purchase made with a real card, license key received, activation verified in LogHunter.
- [ ] Refund tested (Gumroad/Paddle) → license revoked, app returns to Free edition after validation.
- [ ] `server/pricing.json` checkout URLs point to the live checkout pages.
- [ ] `PRIVACY-POLICY.md`, `TERMS-OF-SERVICE.md` and the refund policy are published at the URLs the app links to.
- [ ] Accountant informed about MoR payouts and VAT.

## 9. Sources (official, checked December 2026)

- Paddle pricing: https://www.paddle.com/pricing – "5% + 50¢ per transaction", no monthly fees.
- Paddle supported countries: https://www.paddle.com/help/start/intro-to-paddle/which-countries-are-supported-by-paddle – Moldova not on the unsupported list.
- Paddle webhook signatures: https://developer.paddle.com/webhooks/about/signature-verification/
- Gumroad fees: https://gumroad.com/help/article/66-gumroads-fees – 10% + $0.50 direct, 30% Discover, processing not included.
- Gumroad payouts by country: https://gumroad.com/help/article/13-getting-paid – Moldova: MDL (min 500), bank payout / PayPal 2%.
- Gumroad license keys API: https://gumroad.com/help/article/76-license-keys
- Gumroad Ping: https://gumroad.com/ping
- Stripe supported countries: https://stripe.com/global (Moldova not listed as a supported country).
- PayPal payout country table (Moldova: send, receive and withdraw): https://getpaidatlas.com/guides/paypal-receive-money-countries (mirrors PayPal's "Payouts: countries and supported features", updated 10 Sep 2026).
- EU OSS non-Union scheme: https://vat-one-stop-shop.ec.europa.eu/one-stop-shop/register-oss_en
