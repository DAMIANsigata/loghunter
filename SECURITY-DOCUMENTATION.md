# LogHunter Security Documentation

**Version 1.0.0 · 21 December 2026 · Created by Damian Gherman**

This document describes how LogHunter protects its users, how licensing works, and what guarantees and limitations you should know about.

## 1. Overview

LogHunter is a local Windows desktop application (WPF, .NET 8) that reads Windows event logs on the machine where it runs. It has three parts:

| Part | Where it runs | What it does |
|---|---|---|
| Desktop app (`LogHunter.exe`) | User's PC | Reads event logs, evaluates rules, stores findings locally, shows results, verifies licenses offline |
| Licensing service (`server/`, Node.js) | Operator's server (EU) | Issues/validates signed license tokens, enforces device limits, receives payment webhooks, serves pricing and release feed |
| Documentation and release assets | Repository / release folder | Instructions, checksums, policies |

## 2. Security principles applied

1. **No secrets in the desktop executable.** The app contains only the *public* ECDSA key used to verify license tokens. API keys, webhook secrets and the signing private key live only on the server.
2. **Server-side entitlement.** The client can verify a token offline, but the server decides whether a license exists, is active, is revoked, is within its device limit and is within its subscription period.
3. **Least data on the network.** Event log content is never uploaded. The only outbound requests are license operations, update check and pricing fetch.
4. **Least privilege.** The app runs with `asInvoker`; elevated mode is optional and only needed to read the Security log or certain operational channels. No service, driver or scheduled task is installed.
5. **Fail to Free, not to locked.** If the licensing server is unreachable, the app keeps working with the Free edition rules; no data access is blocked.
6. **Payment data never touches the app.** Checkout happens in the browser at the merchant of record (Paddle or Gumroad).

## 3. Licensing architecture

### 3.1 License keys

- Keys are random strings generated server-side (`LH-PRO-XXXX-XXXX-XXXX-XXXX` for Pro Lifetime, `LH-SUB-…` for subscriptions, 16 symbols from a 32-symbol alphabet = 80 bits of entropy). Store-bought keys (Gumroad) are also accepted and stored as received.
- The server stores `sha256("loghunter-key|" + normalized_key)` for lookup and the key itself for support/redelivery. Keys are compared after removing spaces, dashes and case so buyers can type them freely.
- Key lookup is a hash index; the plaintext key is never used in URLs or logs.

### 3.2 Signed license tokens

- After a successful activation/validation the server returns a **license token**: `base64url(payload JSON) . base64url(signature)`.
- Signature: **ECDSA P-256 with SHA-256** (DER, RFC 3279) over the payload part. The app verifies it with the embedded public key using `ECDsa.VerifyData` (no custom crypto).
- Claims: `v` (version), `lid` (license id), `keyMask`, `plan` (`lifetime`/`subscription`), `prod` (`loghunter`), `did` (device binding), `iat`, `nbf`, `exp` (subscription end), `grace` (offline grace end), `feats`, `email`, `status`, `devicesActive`, `maxDevices`.
- A token is only accepted if: signature valid, `v == 1`, `prod == "loghunter"`, `did` equals this device's id, status is not `revoked`.

### 3.3 Device binding and limits

- Device id = first 32 hex characters of `SHA-256("loghunter-device|" + MachineGuid)` read from `HKLM\SOFTWARE\Microsoft\Cryptography`. It is stable per Windows installation and not reversible to the MachineGuid. If the registry value is missing, a hash of machine name and user name is used.
- Default limit: **2 active devices per key** (configurable per license). Re-activating an already active device does not consume a slot. `POST /v1/deactivate` removes the activation and frees the slot.
- The server enforces the limit on activation (HTTP 409 `device_limit`). Validation requires that the calling device still has an active slot.

### 3.4 Offline grace and expiry

| Plan | Token expiry (`exp`) | Offline grace (`grace`) | Behaviour after grace |
|---|---|---|---|
| Pro Lifetime | none | `iat + 30 days` (renewed at every validation) | Pro pauses; app falls back to Free and shows "Validate now" |
| Pro Subscription | end of paid period | `exp + 14 days` | Pro stays usable in grace after expiry, then falls back to Free (code `expired`) |
| Revoked | – | – | Next validation clears the local token → Free |

If the validation call fails because of the network, the state does not change while the token is still inside its grace period. If the system clock is moved backwards more than one hour, the app uses the highest wall-clock time it has seen (stored in the protected license file) so extending a grace period by changing the clock does not work.

### 3.5 Local storage of the license

- Stored at `%LOCALAPPDATA%\LogHunter\license.dat`, encrypted with **Windows DPAPI (CurrentUser)** → bound to the Windows user profile.
- Contains: token, email, last validation time, highest seen time, key mask.
- `Deactivate` calls the server first and clears the file only after the server confirms (or the server says the activation no longer exists).

### 3.6 Server-side controls

- **Admin API** (`/admin/*`) requires `Authorization: Bearer <ADMIN_TOKEN>`; if no token is configured the admin API is disabled (HTTP 503). Comparison is constant-time.
- **Webhooks**:
  - Paddle: `Paddle-Signature: ts=…;h1=HMAC-SHA256(secret, "<ts>:<raw body>")` verified against the raw body with a timestamp tolerance (default 300 s).
  - Gumroad: `X-Gumroad-Signature: t=…,v1=HMAC-SHA256(secret, "<t>.<raw body>")`, or a shared ping secret if signing is off.
  - Bad signatures → HTTP 401 and a `signature_invalid` log entry.
- **Idempotency**: licenses are keyed by `(source, source_ref)` (Paddle transaction/subscription id, Gumroad sale id) so retried webhooks never create duplicates; renewals extend the existing subscription license.
- **Refunds**: Paddle `adjustment.created` (refund/chargeback) and Gumroad `refunded=true` revoke the license.
- **Rate limiting**: in-memory sliding window per IP and route (activate 20/min, validate 60/min, deactivate 20/min, checkout 20/min). Behind a reverse proxy the proxy must set `X-Forwarded-For`.
- **Input validation**: JSON body shape and size checks (32 KB for license operations, 512 KB for Paddle webhooks), device id length 8–128.
- **Storage**: SQLite with no client-supplied SQL; all statements use bound parameters. `audit_log` and `webhook_log` tables record license lifecycle events.
- **Transport**: deploy behind HTTPS (Caddy/Nginx or a managed proxy). The app refuses nothing in plain HTTP only for local development (`LOGHUNTER_API_URL=http://127.0.0.1:…`); production must use TLS.
- **Test endpoint**: `POST /v1/test/issue` exists only when `ALLOW_TEST_ISSUE=1`.

### 3.7 Threat model (what the licensing stops — and what it does not)

| Threat | Mitigation |
|---|---|
| Copying the app to another PC without a key | Pro requires an activated, device-bound token; Free still works (by design) |
| Sharing one key with many people | 2-device limit enforced server-side; deactivation required to move |
| Editing the stored token | Signature verification with the public key fails |
| Using someone else's token file | `did` must match the device |
| Replaying an old token after revocation | Server validation returns `revoked`; token grace is bounded |
| Refund abuse | Refund webhook revokes the license |
| Reading the exe for API secrets | Only the public key is embedded |
| Clock rollback to extend grace | Highest-seen timestamp is used |
| Forged webhooks | HMAC signature verification with timestamp tolerance |

**Limits of client-side enforcement.** A determined user can patch a .NET application. LogHunter's checks raise the effort but are not DRM. The server is the source of truth for device limits, revocation and subscription status; the offline token is a signed statement valid for a bounded time.

## 4. Application security

- **Manifest**: `asInvoker`, PerMonitorV2 DPI, long-path aware. No `requireAdministrator`, no `uiAccess`.
- **Outbound endpoints** (all HTTPS, configurable via `%LOCALAPPDATA%\LogHunter\config.json` or `LOGHUNTER_API_URL`):
  - `POST /v1/activate`, `POST /v1/validate`, `POST /v1/deactivate`
  - `GET /v1/releases/latest?channel=stable|beta`
  - `GET /v1/pricing`
  - Browser only: checkout URL, policy pages, release download URL.
- **No telemetry**, no crash upload, no analytics SDKs.
- **Local database**: `%LOCALAPPDATA%\LogHunter\loghunter.db` (SQLite, WAL). Because event messages can contain sensitive data (user names, paths, IP addresses), the folder inherits the user profile's ACL. Schema migrations run in a transaction and create a `*.bak-v<old>` backup before altering the schema; a database from a newer schema version is refused with a clear message instead of being modified.
- **Log file**: `logs\loghunter.log` contains only diagnostic messages (no event content), rotates at 2 MB.
- **Dependencies** (only these):
  - `Microsoft.Data.Sqlite` 8.0.x + `SQLitePCLRaw` (MIT / public domain)
  - `System.Diagnostics.EventLog` 8.0.x (MIT)
  - `System.Security.Cryptography.ProtectedData` 8.0.x (MIT)
  - Server: Node.js standard library only (`node:http`, `node:sqlite`, `node:crypto`) — zero npm dependencies.
- **Input handling**: custom rule regexes are compiled with a 2-second match timeout; malformed rules are rejected with readable errors; a corrupt `custom-rules.json` is ignored instead of blocking startup.
- **PDF/CSV export**: data is escaped for the target format (WinAnsi + PDF string escaping, CSV quoting). Text that cannot be encoded in WinAnsi is replaced by `?`.

## 5. Update and release integrity

- Every release contains `SHA256SUMS.txt` (installer, MSIX, portable exe, source archive) generated by `scripts/release.ps1`.
- The update feed (`/v1/releases/latest`) carries the version, download URL and SHA-256 of the installer; the app shows the version and opens the official URL only.
- Release channels: **stable** and **beta**. Beta builds are excluded from the stable channel.
- Verify downloads: `certutil -hashfile LogHunter-Setup-1.0.0.exe SHA256` and compare with `checksums/SHA256SUMS.txt`.

## 6. Code signing

- 1.0.0 is **not code-signed** (no certificate has been purchased yet). Windows SmartScreen may show "Unknown publisher" until reputation builds.
- Options and costs are in `DISTRIBUTION-COSTS.md`: Azure Artifact Signing (formerly Trusted Signing) Basic $9.99/month, or an OV/EV code-signing certificate (~€289/year). Microsoft Store uploads do not need your own signature: the Store re-signs packages.
- When signing is enabled, sign the published `LogHunter.exe` before building the installer, and publish the certificate thumbprint in the release notes.

## 7. Reporting a vulnerability

Please report security issues privately to the developer (GitHub: https://github.com/DAMIANsigata, LinkedIn: https://www.linkedin.com/in/gherman-damian, Discord: `zwxde`) with steps to reproduce. Please do not open a public issue for vulnerabilities. You can expect an acknowledgement within a few days. Good-faith research on your own installation is welcome.

## 8. Compliance notes

- **GDPR**: see `PRIVACY-POLICY.md` (legal bases, retention, rights). The controller for license data is Damian Gherman.
- **No card data**: payments are processed by Paddle (MoR) or Gumroad (MoR); LogHunter never sees card numbers.
- **Accessibility**: standard WPF controls, keyboard navigation, system high-contrast colours are honoured for system dialogs; a full WCAG audit has not been performed.
- **Export control**: the app contains standard ECDSA/SHA-256 cryptography (via .NET). No encryption export licence has been obtained; check your local rules if you redistribute it.
