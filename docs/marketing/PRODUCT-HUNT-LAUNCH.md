# Product Hunt launch — LogHunter

**Name:** LogHunter
**Tagline:** Private Windows event log analysis for IT pros
**Topics:** Developer Tools · Security · Windows · Privacy · Productivity

## Description (use as the first comment / launch story)

Hi Product Hunt 👋

I'm Damian, a developer from Moldova. I built LogHunter because reading Windows event logs is still painful. Event Viewer shows you everything and tells you nothing — thousands of rows, cryptic IDs, and you still have to know that 4625 means "failed logon" and that five of them in ten minutes is worth a look.

**LogHunter is a Windows desktop app that reads your event logs locally and gives you a short list of findings instead of a wall of text.** Each finding has a severity, a plain-language explanation, the events that matched and a suggested next step.

What's inside:

🔍 **Event Explorer** — filter by channel, event ID, level or text; see the full message, the numbered properties and the raw XML.
🧠 **Detections** — 21 standard rules in the Free edition (failed logons, lockouts, new accounts, audit log cleared, new services, Defender detections…). Pro adds 19 advanced rules and 10 correlation rules such as "five failed logons then a successful one" or "audit log cleared and a service installed".
📈 **Pro extras** — continuous monitoring with notifications, investigations with notes, one-click PDF reports, and a custom-rules editor with a "test against stored events" button.
🔒 **Private by design** — your logs, findings and notes never leave your PC. No cloud, no account, no telemetry. The only network traffic is license validation, an update check and the public price list.
💶 **Honest pricing** — Free edition is free forever. Pro Lifetime is €29.99 once; Pro Monthly €5.99; Pro Annual €49.99.

What LogHunter is **not**: it's not an antivirus, EDR or a replacement for an enterprise SIEM. Findings are heuristics — they tell you where to look, and you decide what to do. Coverage depends on which channels you scan and on your Windows audit settings (process creation auditing and PowerShell script block logging help a lot).

Windows 10 (1809+) / Windows 11, x64. The installer is a single self-contained file; the Free edition works without a key.

I'd love your feedback — especially which detection rules you'd add and which event channels you'd want next. Thank you for taking a look! 🙏

— Damian Gherman
GitHub: github.com/DAMIANsigata · LinkedIn: linkedin.com/in/gherman-damian · Discord: zwxde

## First comment to pin (short version)

LogHunter reads Windows event logs **on your PC** and turns them into findings with plain-language explanations and evidence. Free: Event Explorer + 21 standard rules + CSV export. Pro: 19 advanced rules, 10 correlation rules, monitoring, PDF reports, investigations and custom rules. Not an antivirus/SIEM — a faster way to decide where to look next. Happy to answer anything!

## Gallery captions

1. **Dashboard** — the state of your logs at a glance: events stored, findings, attention score and severity breakdown.
2. **Findings** — every rule hit comes with severity and the events that matched.
3. **Finding details** — what it means, what to check next, and the evidence.
4. **Correlation (Pro)** — multi-event patterns like failed logons followed by a success.
5. **Monitoring (Pro)** — new events checked on a schedule with notifications.
6. **Investigations (Pro)** — group findings, keep notes and track status.
7. **PDF report (Pro)** — a shareable analysis report generated locally.
8. **Event Explorer** — full message, numbered properties and raw XML.

## Launch-day replies (copy/paste)

- **"Is it an antivirus?"** → No — it's an event log analysis tool. It doesn't block anything; it helps you see what happened and where to look next.
- **"Does it send my data anywhere?"** → No. Events, findings and notes are stored locally. Network traffic is only license activation/validation, an update check and the public price list.
- **"Why not just use Event Viewer?"** → Event Viewer shows everything; LogHunter evaluates rules and explains what matters, with evidence and next steps. Think of it as Event Viewer with an analyst's checklist.
- **"Does it work on Windows Server?"** → It's built and tested on Windows 10/11 x64. Windows Server 2022/2025 is the same event log API, but I haven't tested it yet — tell me if you try.
- **"Linux/Mac?"** → Not yet — the Windows Event Log API is Windows-specific. A cross-platform version would need a different data source.
- **"Is it signed?"** → The 1.0.0 build isn't code-signed yet; verify the SHA-256 from the release page (certutil -hashfile … SHA256).
- **"Pro price?"** → €29.99 lifetime, €5.99/month or €49.99/year, 2 devices, 14-day refund.

## Do / Don't

- **Do** answer every comment quickly and honestly; say "not yet" when true.
- **Do** invite specific feedback (rules, channels, wording).
- **Don't** claim "detects every attack", "replaces SIEM", "certified", or any benchmark you haven't measured.
- **Don't** ask for upvotes or use vote-exchange groups.
