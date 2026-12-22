# LogHunter

**Windows event log analysis for IT pros and power users — local, private, affordable.**

Created by **Damian Gherman** · GitHub: [DAMIANsigata](https://github.com/DAMIANsigata) · LinkedIn: [gherman-damian](https://www.linkedin.com/in/gherman-damian) · Discord: `zwxde`

LogHunter reads the Windows event logs on your own computer, runs heuristic detection and correlation rules, and shows you what deserves a look — in plain language, with evidence and a suggested next step. Everything stays on your machine: no cloud, no account, no telemetry.

![LogHunter dashboard](docs/screenshots/01-dashboard.png)

## What it does

- **Event Explorer** – browse stored events from System, Application, Security, PowerShell, Task Scheduler and Microsoft Defender channels with filters and a full message/XML view.
- **Findings** – each rule hit comes with severity, an explanation, the matching events and a suggested next step.
- **Correlation (Pro)** – ordered patterns: five failed logons followed by a successful one, a new account added to a privileged group, an audit log cleared before a service installs, and more.
- **Monitoring (Pro)** – checks for new events on a schedule while LogHunter is open and alerts you on high findings.
- **Investigations (Pro)** – group findings into cases with notes and status.
- **Reports (Pro)** – one-click PDF report; CSV export is available in every edition.
- **Custom rules (Pro)** – describe your own detections with channels, event IDs, message/property patterns and thresholds.
- **Licensing** – Free works without any key; Pro is activated with a license key from Paddle or Gumroad, bound to 2 devices, with offline grace.

## Editions and pricing

| | Free | Pro Lifetime | Pro Monthly | Pro Annual |
|---|---|---|---|---|
| Price | €0 | **€29.99** one-time | **€5.99** / month | **€49.99** / year |
| Standard rules (21) | ✓ | ✓ | ✓ | ✓ |
| Event Explorer, CSV export, basic dashboard | ✓ | ✓ | ✓ | ✓ |
| Advanced rules (19) | – | ✓ | ✓ | ✓ |
| Correlation rules (10) | – | ✓ | ✓ | ✓ |
| Continuous monitoring | – | ✓ | ✓ | ✓ |
| PDF reporting | – | ✓ | ✓ | ✓ |
| Custom rules, investigations | – | ✓ | ✓ | ✓ |
| Rule updates, priority support | – | 1 year included | ✓ while subscribed | ✓ while subscribed |

Prices live in `pricing.json` (bundled + server `/v1/pricing` + optional local override) — **changing prices never requires rebuilding the app**.

## Install

1. Download **[LogHunter-Setup-1.0.1.exe](https://github.com/DAMIANsigata/loghunter/releases/download/v1.0.1/LogHunter-Setup-1.0.1.exe)** (double-click the `.exe` — the installer wizard opens: Next → Install → Finish; no commands or PowerShell needed).
2. Optional: verify the SHA-256: `certutil -hashfile LogHunter-Setup-1.0.1.exe SHA256` and compare with `checksums/SHA256SUMS.txt`.
3. The installer works per-user or all-users; no other software is bundled.
4. Start **LogHunter**. The Free edition works immediately, no key needed. For the Security log, use **Restart as administrator**.

Or install from the **Microsoft Store**: https://apps.microsoft.com/detail/9pbtjhxx9pgp.

Advanced: `LogHunter-1.0.1.msix` (sideload only — needs a certificate and `Add-AppxPackage`). Details and silent-install flags: [INSTALLATION-GUIDE.md](INSTALLATION-GUIDE.md).

## System requirements

- Windows 10 (1809+) or Windows 11, x64
- ~150 MB free disk space (the app is a self-contained .NET 8 single file; no runtime install needed)
- Administrator rights only to read the Security and some operational channels

## Quick start

1. **Dashboard → Scan now** (choose a time range). LogHunter collects events, evaluates rules and lists findings.
2. Open **Findings** and double-click one to see *what it means*, *suggested next step* and *evidence*.
3. Use **Event Explorer** to look at raw events around a finding.
4. With Pro: **Monitoring** watches for new events; **Correlation** shows multi-event patterns; **Investigations** keeps your notes; **Reports** produces a PDF.

More in [USER-MANUAL.md](USER-MANUAL.md).

## What LogHunter is not

LogHunter is a **local event log analysis tool**, not an antivirus, EDR or enterprise SIEM replacement. Findings are heuristic indicators — they can be false positives and no tool finds everything. Coverage depends on which channels you scan and on your Windows audit settings. Always verify a finding before acting. LogHunter does not claim any certification.

## Repository layout

```
src/LogHunter.Core     Detection engine, rules (rules.json, correlations.json), SQLite storage + migrations,
                       licensing client (token verification, DPAPI storage), PDF report writer, CSV export,
                       pricing & update clients
src/LogHunter.App      WPF desktop app (views, theme, Pro gates, monitoring timer, activation UI)
tests/                 xUnit tests for rules, correlation, licensing, storage, PDF, pricing, updates
server/                Node.js licensing backend (zero npm dependencies, node:sqlite, ECDSA tokens,
                       Paddle + Gumroad webhooks, admin API, pricing/release feed) + tests
installer/             Inno Setup script (LogHunter.iss) and MSIX layout (AppxManifest.xml + assets)
tools/LogHunter.Cli    Headless helper (lh.exe): status/activate/scan/report/updates/self-test
scripts/               release.ps1 (build → test → installer → checksums → release folder → checklist)
docs/marketing/        Product descriptions, tables, launch copy, storyboard, FAQ, press kit
docs/publishing/       Step-by-step publishing guides per platform + payment setup for Moldova
docs/screenshots/      Real screenshots of the application
assets/branding/       Icon (.ico), logo, promotional banner, store tiles
release/               Generated release folder (installer, msix, icons, screenshots, docs, marketing, checksums)
```

## Build from source

Requirements: .NET 8 SDK (or the local SDK in `C:\Users\Zozoz\dotnet-sdk`), Node.js 22.5+ for the server.

```powershell
dotnet test tests/LogHunter.Core.Tests/LogHunter.Core.Tests.csproj -c Release
dotnet publish src/LogHunter.App/LogHunter.App.csproj -c Release -r win-x64 --self-contained true `
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -o dist/publish/win-x64
cd server; npm test ; npm start
```

The release pipeline (tests → publish → installer → MSIX → checksums → release folder → checklist):

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/release.ps1 -Version 1.0.0 -Channel stable
```

Run the licensing server:

```bash
cd server
npm run init          # creates the ECDSA key pair + database (once)
cp .env.example .env  # fill ADMIN_TOKEN, PADDLE_*, GUMROAD_*
npm start             # http://127.0.0.1:8787
npm test
```

## Licensing backend in one paragraph

`server/` issues ECDSA P-256 signed license tokens. The desktop app only embeds the public key. Activation binds a key to a device hash, enforces 2 devices, `validate` refreshes the signed token (and the grace period), `deactivate` frees a slot. Paddle webhooks (`transaction.completed`, `subscription.*`, `adjustment.created`) and Gumroad pings create/extend/revoke licenses idempotently. Admin endpoints (bearer token) let you create, list, revoke, extend and deactivate licenses. See [server/README.md](server/README.md), [SECURITY-DOCUMENTATION.md](SECURITY-DOCUMENTATION.md) and [docs/publishing/PAYMENT-SETUP.md](docs/publishing/PAYMENT-SETUP.md).

## Documentation index

| Document | Content |
|---|---|
| [INSTALLATION-GUIDE.md](INSTALLATION-GUIDE.md) | Install, silent flags, verify checksums, uninstall, troubleshooting |
| [USER-MANUAL.md](USER-MANUAL.md) | Every screen, rules, licensing, settings, limitations |
| [SECURITY-DOCUMENTATION.md](SECURITY-DOCUMENTATION.md) | Licensing architecture, threat model, dependencies, reporting |
| [PRIVACY-POLICY.md](PRIVACY-POLICY.md) · [TERMS-OF-SERVICE.md](TERMS-OF-SERVICE.md) · [LICENSE.txt](LICENSE.txt) | Legal |
| [CHANGELOG.md](CHANGELOG.md) | Version history |
| [DISTRIBUTION-COSTS.md](DISTRIBUTION-COSTS.md) | Platform fees, Moldova payout eligibility, monthly costs |
| [docs/publishing/](docs/publishing/) | Microsoft Store, Gumroad, Paddle, GitHub Releases, Product Hunt, alternative platforms, payment setup, publishing checklist |
| [docs/marketing/](docs/marketing/) | Descriptions, comparison tables, launch copy, FAQ, press kit, 30-second video storyboard |

## Author

**Damian Gherman** — creator, developer and maintainer of LogHunter.
GitHub: <https://github.com/DAMIANsigata> · LinkedIn: <https://www.linkedin.com/in/gherman-damian> · Discord: `zwxde`

## License

Proprietary — see [LICENSE.txt](LICENSE.txt). Copyright (c) 2026 Damian Gherman. All rights reserved.
Third-party components: Microsoft.Data.Sqlite / SQLite (MIT / public domain), System.Diagnostics.EventLog (MIT).
