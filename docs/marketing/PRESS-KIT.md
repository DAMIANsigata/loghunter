# LogHunter — Press kit and positioning

## Fact sheet

| | |
|---|---|
| Product | LogHunter 1.0.0 |
| Type | Windows desktop application (WPF, .NET 8, self-contained x64 exe) |
| Category | Windows event log analysis / system utilities / security utilities |
| Created by | Damian Gherman, Republic of Moldova |
| Links | GitHub https://github.com/DAMIANsigata · LinkedIn https://www.linkedin.com/in/gherman-damian · Discord `zwxde` |
| Price | Free edition €0; Pro Lifetime €29.99; Pro Monthly €5.99; Pro Annual €49.99 |
| Platforms | Windows 10 (1809+) and Windows 11, x64 |
| Privacy | Local-only analysis; no telemetry; network only for license, updates, price list |
| Release date | 21 December 2026 |
| Status | 1.0.0 binaries are not code-signed yet (SmartScreen "Unknown publisher" possible); Store/Gumroad/Paddle listings pending |

## Boilerplate (short)

LogHunter is a Windows desktop tool that reads Windows event logs locally, evaluates heuristic detection and correlation rules, and shows findings with plain-language explanations, evidence and suggested next steps. Free edition: Event Explorer and 21 standard rules. Pro adds 19 advanced rules, 10 correlation rules, continuous monitoring, PDF reports, investigations and custom rules. Created by Damian Gherman.

## Boilerplate (long)

LogHunter was built by Damian Gherman, a developer from Moldova, to make Windows event logs usable without being a log expert. It collects the channels you select (System, Application, Security, PowerShell, Task Scheduler, Defender), runs 40 detection rules (21 free, 19 Pro) and 10 correlation rules (Pro), and presents what matched as findings with an explanation, the events involved and a suggested next step. Everything is stored locally: no cloud, no account, no telemetry. The Free edition covers Event Explorer, the basic dashboard, standard rules and CSV export. Pro (€29.99 lifetime, €5.99/month, €49.99/year) adds advanced rules, correlation, continuous monitoring, investigations, PDF reports and a custom-rule editor. LogHunter is an analysis aid, not an antivirus, EDR or SIEM replacement.

## Key facts for articles

- 40 detection rules + 10 correlation rules, versioned (`rulesVersion 2026.12.1`).
- 100% local analysis; database in `%LOCALAPPDATA%\LogHunter`.
- Free edition needs no key and no account.
- Licensing: ECDSA P-256 signed tokens, 2 devices, offline grace (30 days lifetime; 14 days after subscription expiry).
- Pricing: Free, Pro Lifetime €29.99, Pro Monthly €5.99, Pro Annual €49.99.
- Team: one developer (Damian Gherman).

## Positioning statement

For IT pros and power users who administer Windows PCs and small networks, **LogHunter** is a local Windows event log analysis tool that turns raw event logs into a short list of findings with plain-language explanations and evidence. Unlike Event Viewer, it evaluates rules and tells you where to look next; unlike cloud SIEM platforms, it keeps your logs on your own computer and costs a fraction of the price.

## Claims we can make (and how to phrase them)

| Safe claim | Example wording |
|---|---|
| Local analysis | "LogHunter analyses event logs on the computer where it runs." |
| Heuristic detections | "It applies heuristic detection and correlation rules and reports indicators that deserve a look." |
| Rule counts | "21 standard rules in the Free edition; 19 advanced rules and 10 correlation rules in Pro." |
| Pricing | "Free edition; Pro Lifetime €29.99; Pro Monthly €5.99; Pro Annual €49.99." |
| Privacy | "No telemetry; event data is not uploaded." |
| Platforms | "Windows 10 (1809+) and Windows 11, x64." |
| Licensing | "One license, 2 devices, one-click deactivation, offline grace." |

## Claims to avoid

| Avoid | Why | Say instead |
|---|---|---|
| "Detects every attack" | Not measurable; heuristics miss things | "Reports heuristic indicators that deserve a look" |
| "Replaces your SIEM / EDR / antivirus" | It does not | "Complements antivirus, EDR and SIEM tools" |
| "Certified / Microsoft certified / 100% clean" | No certification has been awarded | "Prepared for Microsoft Store submission" until the listing is live |
| "AI-powered" | No AI/ML is used | "Rule-based heuristic detection" |
| "Real-time protection" | It monitors event logs while open; it blocks nothing | "Continuous event log monitoring while LogHunter is open" |
| "Works on Windows 7/8" | Not tested | "Windows 10 (1809+) and Windows 11" |
| "Published on Microsoft Store / Product Hunt" before it is | Platforms must confirm | "Submitted / pending" until confirmed |

## Assets in the release

| Asset | File |
|---|---|
| Logo (transparent) | `release/icons/logo-512.png` |
| Icon (multi-size .ico) | `release/icons/LogHunter.ico` |
| Promotional banner 1280×720 | `release/icons/banner-1280x720.png` |
| Store tiles | `release/icons/msix/` (44×44, 150×150, 310×150, 50×50 …) |
| Screenshots (real app) | `release/screenshots/01-…png` … `08-…png` |
| 30-second video storyboard | `release/marketing/VIDEO-STORYBOARD-30S.md` |

## Contact

Damian Gherman — GitHub: https://github.com/DAMIANsigata · LinkedIn: https://www.linkedin.com/in/gherman-damian · Discord: `zwxde`
