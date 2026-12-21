# LogHunter — Frequently asked questions

## Product

**What is LogHunter?**
A Windows desktop app that reads the Windows event logs on your own computer, evaluates heuristic detection and correlation rules and shows findings with an explanation, the matching events and a suggested next step. It includes an Event Explorer, monitoring (Pro), investigations (Pro), PDF reports (Pro) and custom rules (Pro).

**Is LogHunter an antivirus or a SIEM?**
No. It does not block anything and it is not an enterprise log platform. It is a local analysis tool that helps you decide where to look next. It complements antivirus/EDR/SIEM rather than replacing them.

**Does it detect every attack?**
No tool does. LogHunter's rules are heuristics: they find indicators that deserve a look. Some findings will be false positives (for example off-hours logons by backup jobs), and some activity will not be detected — especially if the relevant channel is not collected or Windows auditing is off. The Free edition has 21 standard rules; Pro adds 19 advanced rules and 10 correlation rules.

**Which Windows versions are supported?**
Windows 10 (version 1809 or later) and Windows 11, x64. Windows Server has the same event log API but 1.0.0 was tested on Windows 10/11 only.

**Is there a Mac or Linux version?**
Not yet — LogHunter reads the Windows Event Log API, which only exists on Windows.

**Does it need .NET installed?**
No. The app is a self-contained single file (about 65 MB). Nothing else is bundled.

**Does it work offline?**
Yes. The Free edition works fully offline. Pro needs internet once to activate; after that Pro works offline for 30 days (Lifetime) or until 14 days after the paid period (subscription). If the licensing server is unreachable, LogHunter keeps working in Free mode with all your data.

**Which event channels can it read?**
System, Application, Security, Microsoft-Windows-PowerShell/Operational, Microsoft-Windows-TaskScheduler/Operational and Microsoft-Windows-Windows Defender/Operational (choose in Settings). The Security, PowerShell, Task Scheduler and Defender channels need administrator rights.

**Why do I not see findings from the PowerShell or Defender rules?**
Those channels must be in your scan scope (Settings), the events must exist in the selected time range, and for PowerShell rules you need PowerShell script block logging enabled (event 4104). For command-line rules (4688) enable "Process Creation" auditing and "Include command line in process creation events".

## Licensing and payment

**What does the Free edition include?**
Basic Windows event analysis, Event Explorer, 21 standard detection rules, the basic dashboard and CSV export. No key, no account, unlimited PCs.

**What does Pro cost?**
Pro Lifetime €29.99 (one-time), Pro Monthly €5.99, Pro Annual €49.99 (saves ~30%). Prices include VAT where required; the merchant of record (Paddle or Gumroad) calculates tax at checkout.

**How many PCs can I use one license on?**
2 devices by default. On the License page press **Deactivate this device** to move the license to another PC.

**Where do I get my license key?**
From your purchase receipt: Gumroad shows it on the receipt/e-mail; Paddle delivers it through the licence delivery e-mail configured by the seller (or the seller sends it). Paste it into LogHunter → License → Activate.

**What happens when my subscription ends?**
Pro stays active until the end of the paid period and for 14 more days of grace. Then LogHunter returns to the Free edition — your data stays on your PC. Renewing re-enables Pro at the next validation.

**How do refunds work?**
14 days. Request through the merchant of record (Paddle/Gumroad) or the support contact. A refund revokes the license.

**Does LogHunter see my card details?**
No. Checkout runs in your browser at Paddle or Gumroad; LogHunter never receives card data.

**I got "already activated on 2 devices" — what now?**
On the other PC open License → Deactivate this device. If you no longer have that PC, use the merchant's customer portal or contact support to free the slot.

**What does "Validate now" do?**
It contacts the licensing server to refresh your signed license token and restart the offline grace period. Use it if Pro features are paused or after renewing.

## Privacy

**Where is my data stored?**
In `%LOCALAPPDATA%\LogHunter` on your PC: `loghunter.db` (events, findings, investigations, settings), `license.dat` (encrypted license token), `custom-rules.json`, `reports/` and `logs/`.

**What data leaves my computer?**
Only what is needed: license key and hashed device id for activation/validation, app version for update checks, and a plain GET for the price list. Event logs are never uploaded. No telemetry or analytics.

**Is there telemetry?**
No.

**How do I delete everything?**
Settings → Clear captured events and findings removes events, findings, investigations and scans (settings, license and custom rules stay). To remove everything, uninstall LogHunter and delete `%LOCALAPPDATA%\LogHunter`.

## Using the app

**Is it safe to run?**
It reads event logs through the standard Windows Event Log API, runs with your normal user rights (administrator only when you choose "Restart as administrator"), installs no service or driver, and stores its data in your user profile. The 1.0.0 binaries are not code-signed yet — verify the SHA-256 checksum from the release page.

**Why does Event Explorer show nothing?**
Events appear after a scan (Dashboard → Scan now). If the scan had a warning (for example access denied for the Security log) the channels it could read are still shown.

**Why are some findings in English event messages assumed?**
Rules that match message text (Defender configuration, scheduled task actions, some Defender detections) assume English Windows messages. Rules based on numbered event properties work in any Windows display language.

**How do I write my own rule?**
Pro → Custom rules. Choose channel(s), event IDs, optionally a message regex or a numbered property pattern (for example property 9 = logon type for 4625), set a severity and optionally a threshold and window, then use **Test against stored events**.

**Can I export?**
Yes: CSV in every edition (Findings, Event Explorer, Reports); PDF report in Pro.

**How do I get administrator rights for the Security log?**
Click **Restart as administrator** on the Dashboard banner or the title bar. The app restarts elevated; your data and license are unaffected.

**The app says a database from a newer version was found — what now?**
You installed an older build over a newer one. Install the newer version again, or restore the automatic backup `loghunter.db.bak-v<old>` (see INSTALLATION-GUIDE.md → Rollback).

## Support

GitHub: https://github.com/DAMIANsigata · LinkedIn: https://www.linkedin.com/in/gherman-damian · Discord: `zwxde`

Priority support is included with Pro (1 year with Pro Lifetime, while subscribed otherwise). Free users are supported through the public issue tracker.
