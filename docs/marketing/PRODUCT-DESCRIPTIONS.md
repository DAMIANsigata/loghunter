# LogHunter — product descriptions

## Tagline (≤ 60 characters)
- **Private Windows event log analysis for IT pros**

Alternatives: "See what your Windows logs are trying to tell you" · "Windows event logs, made readable — locally"

## One-liner (≤ 100 characters)
- **LogHunter reads your Windows event logs locally and tells you what deserves a look — privately.**

## Short description (~50 words)
LogHunter is a Windows desktop tool that reads your event logs locally and turns them into a short list of findings: what happened, why it matters and what to check next. Free edition covers the essentials; Pro adds correlation, continuous monitoring, PDF reports and custom rules. No cloud, no account, no telemetry.

## Blurb for directories (~190 characters)
LogHunter makes Windows event logs easy to read: local analysis with heuristic detection rules, plain-language findings and evidence. Free edition; Pro adds correlation, monitoring, PDF reports and custom rules. Windows 10/11.

## Full product description (~450 words)

**Windows event logs, made readable — on your own PC.**

Your Windows logs already contain the story of what happened on the machine: failed logons, new services, cleared audit logs, Defender detections, crashes. Reading them in Event Viewer works until you are staring at ten thousand entries with no idea which ones matter.

LogHunter does the reading for you. It collects the event channels you choose, evaluates a curated set of detection rules and shows a short list of **findings** — each with a severity, a plain-language explanation, the events that matched and a suggested next step. Results are stored locally so you can filter, search and come back later.

**What you get in the Free edition**
- **Dashboard** with the state of your logs, an attention score and severity breakdown
- **Event Explorer** with channel, event ID, level and text filters, full messages, numbered properties and raw XML
- **21 standard detection rules**: failed logons, account lockouts, new accounts and group changes, audit log cleared, new services, unexpected shutdowns, Defender detections, Defender protection disabled, firewall and audit policy changes, disk errors and more
- **CSV export** of findings and events

**What Pro adds**
- **19 advanced rules**: brute-force thresholds per account or source IP, RDP failures, services installed from unusual paths, suspicious command lines, PowerShell script-block patterns, scheduled-task persistence, Defender exclusions, off-hours logons, public-IP RDP logons and more
- **10 correlation rules**: failed logons followed by a success, a new account added to a privileged group, an audit log cleared right before a service is installed, and similar sequences
- **Continuous monitoring** with notifications while LogHunter is open
- **Investigations** to group findings and keep notes and status
- **PDF reports** with a summary, attention score, top rules and finding details
- **Custom rules** with your own channels, event IDs, message or property patterns and thresholds

**Private by design.** LogHunter reads the Windows Event Log on your computer. Your events, findings and notes never leave the machine: no cloud, no account, no telemetry. The only network traffic is license activation/validation, an update check and the public price list. Checkout runs in your browser at the merchant of record; LogHunter never sees card data.

**Affordable.** Free forever for the essential analysis. Pro Lifetime is €29.99 once; Pro Monthly is €5.99 and Pro Annual €49.99. One license works on 2 devices and can be moved with one click.

**What LogHunter is not.** It is not an antivirus, EDR or a replacement for an enterprise SIEM. Findings are heuristic indicators built from the events you collect — they can be false positives, and no tool finds everything. Coverage depends on which channels you scan and on your Windows audit settings. LogHunter helps you decide where to look next; you decide what to do about it.

*LogHunter 1.0.0 · Windows 10 (1809+) and Windows 11, x64 · Created by Damian Gherman · github.com/DAMIANsigata*
