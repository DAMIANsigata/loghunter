# Changelog

All notable changes to LogHunter are documented in this file.
The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the project uses [Semantic Versioning](https://semver.org/spec/v2.0.0.html) (`MAJOR.MINOR.PATCH`; pre-releases use `-beta.N`).

## [Unreleased]

_Nothing yet — see the roadmap in the release notes._

## [1.0.1] - 2026-12-22

Maintenance release — licensing endpoint.

### Changed

- The app now uses the live licensing service at `https://loghunter-api.onrender.com` (activation, validation, pricing feed, update feed).
- Pricing checkout links: Pro Lifetime → Gumroad; Pro Monthly / Pro Annual → the checkout page on the LogHunter site.

## [1.0.0] - 2026-12-21

First stable release. Created by Damian Gherman.

### Added

- **Desktop app (WPF, .NET 8, self-contained single-file exe, x64)** for Windows 10 1809+ / Windows 11.
  - **Dashboard**: events stored, findings, "needs attention" and attention score; severity bar chart; quick scan (1 hour → 7 days); most important findings.
  - **Event Explorer**: filter by channel, event ID, level and text; full message, numbered properties and raw XML; CSV export.
  - **Findings**: severity/category filters, search, acknowledge flag, evidence list, MITRE ATT&CK reference where applicable, explanation and suggested next step for every rule.
  - **Correlation (Pro)**: 10 ordered multi-event rules.
  - **Monitoring (Pro)**: background checks every 30 s – 15 min with toast notifications, persisted monitoring state and alerts list.
  - **Investigations (Pro)**: cases with title, status (Open / In review / Closed), severity, notes and linked findings.
  - **Reports (Pro)**: PDF report (cover with severity tiles and attention score, executive summary, most frequent rules, finding details with evidence, methodology) generated locally.
  - **Custom rules (Pro)**: rule editor with channel/event ID/message or property regex, threshold + window, group-by, test against stored events.
  - **License**: activate, validate, deactivate, device list, plan cards from live pricing, feature comparison.
  - **Settings**: channels (System, Application, Security, PowerShell, Task Scheduler, Defender), limits, monitoring interval, update channel (Stable/Beta), retention, data reset.
  - **About**: version, rule counts, disclaimers, author links.
  - Automatic scan at start (optional), automatic update check (optional), elevation prompt when the Security log is needed, dark Windows 11 title bar.
- **Detection rules v2026.12.1**: 21 standard (Free) rules, 19 advanced (Pro) rules, 10 correlation (Pro) rules, each with description, recommendation and MITRE ATT&CK references where applicable.
- **Local storage**: SQLite (`%LOCALAPPDATA%\LogHunter\loghunter.db`) with schema versioning (`PRAGMA user_version`) and transactional migrations; v1 → v2 migration with automatic backup; events deduplicated by channel + record id.
- **Licensing**:
  - ECDSA P-256 / SHA-256 signed license tokens, verified offline with an embedded public key.
  - Device binding (hashed MachineGuid), 2-device limit, deactivation, revocation, subscription expiry with 14-day grace, Pro Lifetime offline grace of 30 days, clock-rollback protection, DPAPI-encrypted token storage.
  - Free edition always works; Pro pauses gracefully and can be re-validated.
- **Licensing server (Node.js, zero npm dependencies)**:
  - `POST /v1/activate`, `/v1/validate`, `/v1/deactivate`, `/v1/checkout`, `/v1/test/issue` (dev), `GET /v1/health`, `/v1/pricing`, `/v1/releases/latest`.
  - Paddle Billing webhooks (signature verification, `transaction.completed`, `subscription.activated/updated/canceled/paused/past_due`, `adjustment.created` refunds) and Gumroad ping webhooks (HMAC signature, sale, refund, license key capture).
  - Admin API (bearer token): create/list/reveal licenses, revoke, reinstate, extend, deactivate all devices, stats.
  - In-memory rate limiting, idempotency by source reference, SQLite storage, audit log.
  - Admin CLI: `list`, `create`, `show`, `revoke`, `reinstate`, `extend`, `deactivate-all`, `stats`.
- **Pricing**: `pricing.json` (bundled, server-served and local-override) — plans Free / Pro Lifetime €29.99 / Pro Monthly €5.99 / Pro Annual €49.99, feature comparison; prices change without rebuilding.
- **Updates**: release feed per channel (stable/beta) with version, notes, download URL and SHA-256; semantic version comparison; update banner in the app.
- **Packaging**: Inno Setup installer `LogHunter-Setup-1.0.0.exe` (tested install/uninstall), MSIX package layout + `LogHunter.msix`, application icon (.ico), logo, store tile assets, SHA-256 checksums.
- **Documentation**: README, CHANGELOG, LICENSE, PRIVACY-POLICY, TERMS-OF-SERVICE, INSTALLATION-GUIDE, USER-MANUAL, SECURITY-DOCUMENTATION, DISTRIBUTION-COSTS, publishing guides for Microsoft Store, Gumroad, Paddle, GitHub Releases, Product Hunt, SourceForge/AlternativeTo/Softpedia/MajorGeeks, payment setup for Moldova, marketing copy, FAQ, 30-second storyboard.
- **Release automation**: `scripts/release.ps1` — tests, publish, installer, checksums, release notes, release folder, final checklist.
- **Tests**: 41 xUnit tests (rules, correlation, licensing state machine, storage & migrations, PDF structure, CSV, pricing, updates) and 17 Node tests (activation lifecycle, device limits, subscription expiry/grace, Paddle & Gumroad webhooks, admin API).

### Known limitations

- The 1.0.0 binaries are not code-signed; SmartScreen may show "Unknown publisher" until reputation is built.
- Rules that match message text assume English Windows event messages; rules that use numbered properties work on any display language.
- Monitoring runs while LogHunter is open (no Windows service).
- Store submission, Gumroad/Paddle onboarding and code-signing certificate are the seller's manual steps — see `docs/publishing/`.
