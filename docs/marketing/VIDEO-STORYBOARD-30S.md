# LogHunter — 30-second promotional video storyboard

**Format:** 1920×1080, 30 fps, 30 seconds. No voice-over needed (captions only) or a short VO read from the captions. Music: calm, low-key electronic bed. Record the footage from the real app (screenshots in `release/screenshots/` can be used as stills if screen recording is not available).

| # | Time | Visual | Caption (on screen) | Audio |
|---|---|---|---|---|
| 1 | 0:00–0:03 | Black → LogHunter logo animates in (scale/fade). Sidebar "Dashboard" appears. | **LogHunter** — Windows event logs, made readable | soft intro hit |
| 2 | 0:03–0:07 | Dashboard, slowly panning across the summary tiles and the severity bar chart. Cursor clicks **Scan now**. Progress bar in the status bar fills. | Your logs already tell the story. | bed music starts |
| 3 | 0:07–0:12 | Findings grid appears; the camera zooms into the top row (High). Double-click → Finding details: "What this means", "Suggested next step", "Evidence". | A short list of findings. Severity. Plain-English explanation. Evidence. A next step. | subtle click sounds |
| 4 | 0:12–0:17 | Cut to Event Explorer: filter `4625`, select an event, the details panel shows the message and properties. | Go from "something looks odd" to the actual event in one click. | typing sound |
| 5 | 0:17–0:22 | Correlation page: the list scrolls; a finding "Successful logon after repeated failures: alice" is highlighted. Cut to Monitoring: "Monitoring is running", a toast appears "1 new alert: …". | Pro: correlation rules, live monitoring and alerts. | rising tone |
| 6 | 0:22–0:26 | Investigations: the case "Suspicious RDP activity on FIN-PC-014" with notes. Cut to Reports: PDF report cover with severity tiles, then the finding page. | Group findings into a case. Export a PDF report. | neutral |
| 7 | 0:26–0:30 | End card: logo, "Free edition — no key needed", "Pro Lifetime €29.99 · Monthly €5.99 · Annual €49.99", "loghunter.app · github.com/DAMIANsigata". Small line: "Not an antivirus or SIEM. Heuristic analysis of local Windows event logs." | **Free to start. Private by design.** | music resolves, end hit |

## Shot notes

- Use a Windows 11 VM with the demo data from `scripts/dev/seed-demo-data.py` so the screenshots/video show realistic findings.
- Blur the computer name/user names if they are real; the demo data uses FIN-PC-014 / alice / 203.0.113.47.
- Keep the mouse movements slow and deliberate; use the dark title bar (already enabled in the app).
- Emphasise the sidebar switching between **Free edition** and **Pro Lifetime**.
- End card must include the honest disclaimer line (no "detects every attack" claims).

## Alternative shorter cut (15 s, for Product Hunt / X)

0:00 logo → 0:03 Dashboard scan → 0:06 Findings + detail → 0:10 Correlation + Monitoring → 0:13 "Free to start · Pro from €29.99 · github.com/DAMIANsigata".

## Voice-over script (optional, 30 s)

> "Your Windows logs already tell the story. LogHunter reads them on your PC and turns them into a short list of findings — what happened, why it matters, and what to check next. Event Explorer takes you to the exact event. Pro adds correlation, live monitoring, investigations and PDF reports. No cloud, no telemetry, your logs stay yours. Free to start at loghunter dot app."
