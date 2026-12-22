# LogHunter — publication status (22 December 2026, morning)

Everything below was done through the owner's own accounts. No paid services were bought.

## Live

| Channel | Status | Link |
|---|---|---|
| GitHub repository (public) | Code, docs, issues | https://github.com/DAMIANsigata/loghunter |
| GitHub Releases | **v1.0.1** (current): `LogHunter-Setup-1.0.1.exe`, `LogHunter-1.0.1.msix`, `SHA256SUMS.txt`, `RELEASE-NOTES.md` | https://github.com/DAMIANsigata/loghunter/releases/tag/v1.0.1 |
| Website (GitHub Pages) | Landing + privacy/terms/refund/checkout; download buttons point straight to the `.exe` installer | https://damiansigata.github.io/loghunter/ and https://damiansigata.github.io/ |
| Licensing server (Render, free plan, HTTPS) | **Live**: `/v1/health` 200, database restored from the GitHub state repo | https://loghunter-api.onrender.com |
| Gumroad — LogHunter Pro Lifetime €29.99 | Live, file = `LogHunter-Setup-1.0.1.exe` (installer), license key block, ping signing | https://zozowave.gumroad.com/l/mhspry |
| Paddle — subscriptions €5.99/mo, €49.99/yr | **Account live**, domain `damiansigata.github.io` approved, default payment link set, checkout loads (`checkout.loaded`); payout settings submitted (Wire transfer, USD, IBAN MD93ML022590000000008225, SWIFT MOLDMD2X) | https://damiansigata.github.io/loghunter/checkout.html |
| Microsoft Store — LogHunter | **Published** (1.0.0). Update **1.0.1 in certification** (submission 2) with the new licensing endpoint | https://apps.microsoft.com/detail/9pbtjhxx9pgp |
| SourceForge — `loghunter` | Live, v1.0.1 imported automatically (GitHub Releases integration), latest download = `LogHunter-Setup-1.0.1.exe`, 5 screenshots | https://sourceforge.net/projects/loghunter/ |
| Product Hunt | Launched / scheduled for 22 Dec 2026 12:01 AM PST | https://www.producthunt.com/products/loghunter |

## Waiting on a platform

| Channel | Status |
|---|---|
| Microsoft Store 1.0.1 update | In certification (submission 2) |
| Paddle payout details | Submitted — Paddle verifies the bank account before the first payout |
| AlternativeTo | In the review queue — https://alternativeto.net/software/loghunter/ |
| MajorGeeks | Submission e-mail sent to `mgnews@majorgeeks.com` |
| Softpedia | Cloudflare check blocks the submission page in Opera GX — try from another browser: https://www.softpedia.com/user/submit.shtml |

## Configuration notes

- App default API base URL: `https://loghunter-api.onrender.com` (built into 1.0.1; can still be overridden with `%LOCALAPPDATA%\LogHunter\config.json`).
- Render service `loghunter-api`: Docker, free instance; env vars include `PRIVATE_KEY_PEM`, `ADMIN_TOKEN`, Paddle keys/prices, Paddle webhook secret, Gumroad signing secret + product id, `GITHUB_BACKUP_REPO=DAMIANsigata/loghunter-state` and `GITHUB_BACKUP_TOKEN` (fine-grained token, Contents read/write on that private repo only).
- Persistence on Render's ephemeral disk: the SQLite DB is restored from / uploaded to `DAMIANsigata/loghunter-state` (`server/src/persistence.js`). GitHub Actions workflow `.github/workflows/keepalive.yml` pings `/v1/health` every 10 minutes so the free instance does not spin down.
- Paddle notification destination: `https://loghunter-api.onrender.com/webhooks/paddle` (58 events, Active); its secret is in the Render env (`PADDLE_WEBHOOK_SECRET`).
- Gumroad ping endpoint: `https://loghunter-api.onrender.com/webhooks/gumroad` (signing enabled).
- Microsoft Store packages: `scripts/build-store-msix.ps1` builds `LogHunter-<ver>-store.msix` with identity `ZWXDE.LogHunter`, publisher `CN=55981815-3A07-49EB-814F-5626B9C3E4C0`.
- Reviewer test license key (in the live database): `LH-PRO-29VY-STA8-81VJ-N2WB` (store-review@microsoft.com, lifetime, 2 devices).
- Checksums for 1.0.1: Setup `51238c36b93ff8efbedc037602fc729daac9125c7db82b493013ce8936b26d4c`, MSIX `693339e87a0c40eed64447447b6c8fb48844a13f8bf036b42d133fd41438416c`, exe `f08b23e5ec830d32f5d753626567275c0b3deb04d69e27f46da95da51529a2f0`.

## Installing (for users)

Double-click **LogHunter-Setup-1.0.1.exe** → Next → Install → Finish. No commands, no PowerShell. The Microsoft Store version installs with the Store's Install button.
