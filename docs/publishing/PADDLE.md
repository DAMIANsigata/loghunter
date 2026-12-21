# Publishing LogHunter with Paddle (subscriptions and lifetime checkout)

Status: **integration implemented and tested with signed test webhooks; no Paddle account was created or submitted.**

Paddle Billing is the merchant of record: it handles checkout, cards/PayPal, VAT/sales tax worldwide, invoices and refunds. Fee: **5% + $0.50 per Checkout transaction**, no monthly fee. Moldova is not on Paddle's unsupported-seller list, but payout details for Moldova must be confirmed during onboarding (Paddle pays by bank transfer / Payoneer).

## 1. What the repository already implements

| Piece | Where |
|---|---|
| `POST /v1/checkout` → creates a Paddle transaction and returns the hosted checkout URL | `server/src/server.js` (`createPaddleCheckout`), needs `PADDLE_API_KEY` + price IDs |
| Webhook `POST /webhooks/paddle` with `Paddle-Signature` verification (`ts:rawBody` HMAC-SHA256, timestamp tolerance) | `server/src/webhooks.js` |
| `transaction.completed` → lifetime license for a one-time price; subscription license (one per subscription) for recurring prices | same |
| `subscription.activated / updated / resumed / past_due` → syncs `expires_at` from `current_billing_period.ends_at` | same |
| `subscription.canceled` → keeps access until the end of the paid period | same |
| `adjustment.created` (refund/chargeback) → revokes the license | same |
| License delivery hook (`LICENSE_DELIVERY_WEBHOOK`) to e-mail the key | `server/src/server.js` |

Paddle Billing **does not generate license keys** itself (that was Paddle Classic). The server creates the LogHunter key and hands it to your delivery hook. Options: a free automation (Zapier/Make/Google Apps Script) or a transactional email API. Set in `server/.env`:
```
LICENSE_DELIVERY_WEBHOOK=https://your-mailer.example/send-license
LICENSE_DELIVERY_WEBHOOK_TOKEN=...
```
The webhook receives `{ "product": "LogHunter", "email": "...", "licenseKey": "LH-PRO-…", "plan": "lifetime|subscription", "source": "paddle", "sentAt": "..." }`.

## 2. Paddle dashboard setup (manual)

1. Create a Paddle seller account (individual "Damian Gherman" or your Moldovan company), complete identity/KYC verification, add payout details.
2. **Products → New product** "LogHunter Pro". Create three **prices**:
   - one-time — €29.99 (Lifetime)
   - recurring monthly — €5.99
   - recurring yearly — €49.99
3. **Developer tools → Authentication → API keys**: create a key with read/write for transactions. Put it in `PADDLE_API_KEY`. Use `PADDLE_ENVIRONMENT=sandbox` for tests (the server then calls `sandbox-api.paddle.com`).
4. **Developer tools → Notifications → New destination**: type *URL*, URL `https://<your-api>/webhooks/paddle`. Subscribe to:
   `transaction.completed`, `subscription.activated`, `subscription.updated`, `subscription.canceled`, `subscription.paused`, `subscription.past_due`, `subscription.resumed`, `adjustment.created`.
   Copy the destination **secret key** into `PADDLE_WEBHOOK_SECRET`.
5. Set the price IDs in `server/.env`: `PADDLE_PRICE_LIFETIME`, `PADDLE_PRICE_MONTHLY`, `PADDLE_PRICE_ANNUAL`.
6. Checkout links: either use Paddle's **checkout links** (shareable URLs per price) and put them in `pricing.json` → `plans[].checkoutUrl`, or call `POST /v1/checkout {planId}` from your website and redirect to the returned `checkoutUrl`.
7. Default payment link / domain verification for your website if you use overlay checkout.

## 3. Testing without a live Paddle account

- `server/test/server.test.js` covers signature verification, lifetime issue (idempotent), subscription issue, renewal, update, cancellation, refund revocation and the "unknown product ignored" path with signed payloads.
- With sandbox credentials: run Paddle sandbox checkout, watch the server log for `transaction.completed`, then `node server/src/admin-cli.js list` and activate the revealed key in LogHunter.

## 4. Customer lifecycle (what the app shows)

- Active subscription → Pro (token `exp = period end`, `grace = exp + 14 days`).
- After period end, if validation is not possible (offline) → Pro during 14 days grace, then Free (`expired`).
- Cancellation → stays Pro until `current_billing_period.ends_at`.
- Refund/chargeback → next validation returns `revoked` → app clears the token and returns to Free.
- Renewal → `expires_at` moved forward; the app picks it up at the next validation (daily while Pro is active).

## 5. Checklist

- [ ] Paddle KYC approved; payout method/currency confirmed for Moldova.
- [ ] Three prices created; IDs in `.env`; `PADDLE_API_KEY`, `PADDLE_WEBHOOK_SECRET` set; `PADDLE_ENVIRONMENT=production`.
- [ ] Notification destination verified; Paddle shows successful test deliveries.
- [ ] Test purchase (Paddle sandbox or a real €5.99 with refund) → license issued, delivery hook received the key.
- [ ] `pricing.json` checkout URLs / `POST /v1/checkout` return working Paddle checkout URLs.
- [ ] Refund test → license revoked, app reverts to Free after Validate.
- [ ] `docs/publishing/PAYMENT-SETUP.md` §2 (VAT handled by MoR) noted in your accounts.
