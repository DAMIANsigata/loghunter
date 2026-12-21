# Microsoft Store listing copy — LogHunter

## Product name
LogHunter

## Short description (≤ 270 characters)
LogHunter makes Windows event logs readable: local analysis, plain-language findings, evidence and next steps. Free edition includes Event Explorer and 21 rules. No cloud, no telemetry. Pro unlocks correlation, monitoring, PDF reports and custom rules.

## Description (Store limit 10,000 characters)

**Windows event logs, made readable — on your own PC.**

Your Windows logs already contain the story of what happened on the machine: failed logons, new services, cleared audit logs, Defender detections, crashes. LogHunter reads the channels you choose, evaluates lean detection rules and shows a short list of findings — each with a severity, a plain-language explanation, the events that matched and a suggested next step.

Everything stays on your computer. No account, no cloud, no telemetry.

**Free edition**
• Dashboard with an attention score and severity breakdown
• Event Explorer: filter by channel, event ID, level or text; read the full message, the numbered properties and the raw XML
• 21 standard detection rules: failed logons, account lockouts, new accounts, group membership changes, audit log cleared, new services, unexpected shutdowns, Defender detections, Defender protection disabled, audit policy and firewall changes, disk errors and more
• CSV export of findings and events

**Pro (license sold separately, activated in the app)**
• 19 advanced rules: brute-force thresholds per account or IP, RDP failures, suspicious service paths, suspicious command lines, PowerShell script-block patterns, scheduled-task persistence, Defender exclusions, off-hours logons and more
• 10 correlation rules that look for sequences: failed logons followed by a success, a new account added to a privileged group, an audit log cleared then a service installed, and others
• Continuous monitoring with notifications while the app is open
• Investigations: group findings, write notes, track status
• PDF reports with executive summary, attention score and finding details
• Custom rules with your own channels, event IDs, message or property patterns and thresholds

**Private by design**
Event logs, findings and notes are stored in %LOCALAPPDATA%\LogHunter on your PC. The only network traffic is license activation/validation, an update check and the public price list. Checkout happens in your browser at the merchant of record; LogHunter never sees card data.

**Honest about limits**
LogHunter is not an antivirus, EDR or a replacement for an enterprise SIEM. Findings are heuristic indicators — they can be false positives and no tool detects everything. Coverage depends on which channels you analyse and on your Windows audit settings (for example process creation auditing and PowerShell script block logging). LogHunter helps you decide where to look next.

**System requirements**
Windows 10 (version 1809 or later) or Windows 11, x64. Administrator rights are needed to read the Security event log. About 150 MB of disk space. The app is self-contained; no runtime needs to be installed.

Created by Damian Gherman — github.com/DAMIANsigata

## Features list (up to 20 bullets, Store "Features" field)
• Local Windows event log analysis — your data never leaves the PC
• Event Explorer with channel, event ID, level and text filters
• 21 standard detection rules in the Free edition
• Plain-language findings with evidence and a suggested next step
• CSV export of findings and events
• Dark, keyboard-friendly interface
• Automatic scan on start (optional)
• Pro: 19 advanced rules, 10 correlation rules
• Pro: continuous monitoring with notifications
• Pro: investigation management with notes and status
• Pro: PDF reports generated locally
• Pro: custom rules editor with a test button
• Licence activation with 2 devices, offline grace and one-click deactivation

## Screenshot order
1. Dashboard — attention score and severity breakdown (`screenshots/01-dashboard.png`)
2. Findings — severity chips and explanations (`screenshots/02-findings.png`)
3. Correlation — multi-event patterns (`screenshots/03-correlation.png`)
4. Monitoring — live checks and alerts (`screenshots/04-monitoring.png`)
5. Investigations — cases and notes (`screenshots/05-investigations.png`)
6. Reports — PDF report generation (`screenshots/06-reports.png`)
7. Event Explorer — raw event details (`screenshots/07-event-explorer.png`)
8. License — plans and activation (`screenshots/08-license.png`)

## "What's new in this version"
First release: dashboard, Event Explorer, 21 standard rules, findings with evidence, CSV export. Pro adds 19 advanced rules, 10 correlation rules, monitoring, investigations, PDF reports and custom rules. Local-only by design.

## Additional system requirements field
Windows 10 version 1809 or later / Windows 11, x64. Administrator rights are needed to read the Security event log and the PowerShell, Task Scheduler and Defender operational channels.

## Store categories / properties
Category: Utilities & tools → System & security (or the closest match). Age rating: utility, no mature content. "In-app purchases: no" (Pro is activated with a license key bought on the developer's site).

## Notes for certification (submission options)
LogHunter reads Windows event logs through the standard Windows Event Log API. It starts without elevation; the user can choose "Restart as administrator" to read the Security channel. The app works fully offline in the Free edition. The MSIX declares the runFullTrust restricted capability because it is a full-trust WPF desktop application. No personal data is transmitted except license activation (license key, hashed device id, app version) when the user activates Pro.

## Claims to avoid
- Do not say "detects every attack", "replaces SIEM/EDR", "certified", "100% detection" or "AI-powered" (no AI is used).
- Do say "heuristic", "helps you decide where to look next", "local", "no telemetry".
