# LogHunter User Manual

Version 1.0.0 · Created by Damian Gherman

LogHunter turns Windows event logs into a short list of things worth looking at. This manual explains every screen, every rule and the limits of what LogHunter can tell you.

## 1. How LogHunter works

1. **Read** – LogHunter reads the event channels you selected through the Windows Event Log API.
2. **Store** – events are saved to a local SQLite database so you can browse and search them.
3. **Detect** – each event (or group of events) is compared with the detection rules. Rules match on channel, event ID, message text, numbered event properties, logon type, time of day or source IP.
4. **Explain** – every match becomes a *finding* with severity, explanation, evidence events and a suggested next step.
5. **Correlate (Pro)** – some rules need an ordered sequence of events (for example 5 failed logons then a success for the same account inside 15 minutes).

Nothing leaves your PC. No account is required for the Free edition.

## 2. First steps

- On the **Dashboard**, pick a time range and press **Scan now**. Start with *Last 24 hours*.
- Open **Findings**: the list is sorted by severity. Double-click a finding to open its details.
- In the detail window read *What this means*, *Suggested next step* and *Evidence*. Press **Mark as acknowledged** when you have reviewed it.
- Use **Event Explorer** to see the events around a finding (filter by event ID or text).

## 3. The screens

### 3.1 Dashboard
- **Events stored / Findings / Needs attention / Attention score** summary tiles.
- **Findings by severity** bar chart.
- **Run an analysis** card: range selector and scan button. The scan shows progress in the status bar.
- **Most important findings** table (double-click to open).
- When the Security log needs administrator rights a banner offers **Restart as administrator**.

The **attention score** starts at 100 and subtracts weights for every finding still in the list (Critical 15, High 8, Medium 3, Low 1). It is a quick orientation, not a risk score.

### 3.2 Event Explorer
Filters: channel, event ID, level, text. The grid shows time (local), channel, event ID, level, provider, user and message. Selecting a row shows the full message, the numbered properties (the same numbers the custom-rule editor uses) and the raw XML. **Export CSV** saves the current filter result.

### 3.3 Findings
Columns: severity, finding, rule, category, events, first/last seen, acknowledged. Filters: minimum severity, text search, hide acknowledged. Double-click opens the detail window where you can also add the finding to an investigation (Pro). **Export CSV** exports the list you see.

Severity meanings:
- **Critical** – high-confidence pattern that usually means immediate attention.
- **High** – strong indicator (for example a suspicious service path, a successful logon after a brute force).
- **Medium** – notable change or configuration issue.
- **Low** – informational indicator, often expected.
- **Info** – context (for example privileged logons).

### 3.4 Correlation (Pro)
Shows findings produced by the 10 correlation rules and lists the rules that were evaluated. Examples: *Successful logon after repeated failures*, *New account added to a privileged group*, *Audit log cleared and a service installed*.

### 3.5 Monitoring (Pro)
- **Start monitoring** checks new events every 30 seconds – 15 minutes (setting) while LogHunter is open.
- New findings appear in the alerts list and raise a notification when *Notify me* is enabled.
- Monitoring remembers the last record it saw per channel, so restarting LogHunter does not re-alert on old events.
- The Free edition shows the plan explanation page instead.

### 3.6 Investigations (Pro)
Create a case with a title and severity, write notes, set the status (Open, In review, Closed) and link findings to it (from a finding's detail window or with *Remove selected* here). Deleting an investigation keeps the findings.

### 3.7 Reports (Pro)
- **Generate PDF report** – choose how many findings to include and whether acknowledged findings count. The PDF contains a cover with severity tiles and the attention score, an executive summary with the most frequent rules, finding details with evidence, and an About/methodology page. Reports are saved to `%LOCALAPPDATA%\LogHunter\reports`.
- **CSV export** – all findings or stored events (available in every edition).

### 3.8 Custom rules (Pro)
Build a rule from: name, description, channels (`*` for all), event IDs, optional message regex, optional property index + regex (for example property 9 = logon type for event 4625), severity, threshold + window, optional group-by property, recommendation.

Common property indexes for Security events:
| Event | Property index → meaning |
|---|---|
| 4625 failed logon | 4 target user, 9 logon type, 18 source IP |
| 4624 successful logon | 5 target user, 8 logon type, 18 source IP |
| 4740 lockout / 4720 account created / 4728 / 4732 group change | 0 account |
| 7045 new service (System) | 0 service name, 1 image path, 4 account |
| 4688 process created | 5 new process name, 8 command line |
| 4104 PowerShell script block | 2 script block text |

**Test against stored events** evaluates the rule against the last 2,000 events already in the database and reports how many events match.

### 3.9 License
Shows your edition, key mask, licensed e-mail, devices, subscription expiry, grace period and last validation. **Validate now**, **Deactivate this device**, the activation box, the plans (loaded from the live price list) and the feature comparison table are here. **Buy now** opens the checkout page of the merchant of record in your browser.

### 3.10 Settings
Channels, max events per channel, default range, automatic scan on start, monitoring interval and notifications, release channel (Stable/Beta), automatic update check, retention days, data folder and **Clear captured events and findings** (keeps settings, license and custom rules).

### 3.11 About
Version, rule counts, disclaimers, author links (GitHub, LinkedIn, Discord) and legal links.

## 4. Rule reference (rules version 2026.12.1)

### 4.1 Standard rules (Free) – 21
| ID | Rule | Event(s) | Default severity |
|---|---|---|---|
| LH-F001 | Failed logon | 4625 | Low |
| LH-F002 | Account locked out | 4740 | Medium |
| LH-F003 | User account created | 4720 | Medium |
| LH-F004 | Member added to a security-enabled group | 4728 | Medium |
| LH-F005 | Member added to a local group | 4732 | Medium |
| LH-F006 | Security audit log cleared | 1102 | High |
| LH-F007 | New service installed | 7045 | Medium |
| LH-F008 | Service terminated unexpectedly | 7031, 7034 | Medium |
| LH-F009 | Unexpected system shutdown | 6008 | Medium |
| LH-F010 | System time changed | 4616 | Medium |
| LH-F011 | Application crash | 1000 | Low |
| LH-F012 | Malware or unwanted software detected | 1116, 1117 | High |
| LH-F013 | Real-time protection disabled | 5001 | High |
| LH-F014 | Windows Update installation failed | 20 | Low |
| LH-F015 | Audit policy changed | 4719 | Medium |
| LH-F016 | Windows Firewall rule changed | 4946–4948 | Medium |
| LH-F017 | Logon using explicit credentials | 4648 | Low |
| LH-F018 | Special privileges assigned to new logon | 4672 | Info |
| LH-F019 | Event log service started or stopped | 6005, 6006 | Info |
| LH-F020 | Disk error | 7, 11, 51, 153 | Low |
| LH-F021 | Application stopped responding | 1002 | Low |

### 4.2 Advanced rules (Pro) – 19
| ID | Rule | Logic |
|---|---|---|
| LH-P001 | Repeated failed logons for one account | ≥5 × 4625 for one account in 10 min |
| LH-P002 | Failed logons from one source address | ≥10 × 4625 from one IP in 10 min |
| LH-P003 | Remote logon failures | ≥5 × 4625 with logon type 3/10 from one IP in 10 min |
| LH-P004 | Service installed from an unusual location | 7045 with image path in Temp/AppData/Public/ProgramData or a script host |
| LH-P005 | Suspicious process command line | 4688 with encoded/hidden/download command lines |
| LH-P006 | PowerShell script block with suspicious expression | 4104 with base64/download/expression keywords |
| LH-P007 | Scheduled task created | 106 |
| LH-P008 | Scheduled task with suspicious action | 106 action uses script host or user-writable path |
| LH-P009 | Defender exclusion added | 5007 mentioning exclusion |
| LH-P010 | Defender protection setting changed | 5007 disabling a protection feature |
| LH-P011 | Successful logon outside business hours | 4624 type 2/10 between 22:00–06:00 (system accounts excluded) |
| LH-P012 | Remote Desktop logon from a public address | 4624 type 10 with a public IP |
| LH-P013 | Kerberos pre-authentication failures | ≥10 × 4771 for one account in 5 min |
| LH-P014 | Multiple accounts locked out | ≥3 × 4740 in 15 min |
| LH-P015 | Repeated malware detections | ≥3 × 1116 in 60 min |
| LH-P016 | Event Log service shut down | 1100 (Security) |
| LH-P017 | PowerShell referencing credential tools | 4104 with mimikatz/ntdsutil/vaultcmd keywords |
| LH-P018 | User account created outside business hours | 4720 between 22:00–06:00 |
| LH-P020 | Process started from a user-writable folder | 4688 new process path under AppData/Temp/ProgramData/Public |

### 4.3 Correlation rules (Pro) – 10
| ID | Pattern | Window |
|---|---|---|
| LH-C001 | ≥5 failed logons then a successful logon, same account | 15 min |
| LH-C002 | New account created then added to a group | 30 min |
| LH-C003 | Audit log cleared then a service installed | 10 min |
| LH-C004 | Account locked out then signed in | 30 min |
| LH-C005 | New service installed then terminated unexpectedly (same service) | 5 min |
| LH-C006 | Scheduled task created then a service installed | 60 min |
| LH-C007 | Group membership change then audit log cleared | 30 min |
| LH-C008 | Defender exclusion added then malware detected | 60 min |
| LH-C009 | PowerShell script block then a service installed | 15 min |
| LH-C010 | ≥3 failed logons then a success from the same IP | 20 min |

Rules that look at message text (LH-P008, LH-P009, LH-P010, LH-F012, LH-F013) assume English event messages; rules based on numbered properties work in any Windows display language.

## 5. Windows setup that improves coverage

- **Security log**: needs administrator rights.
- **Process creation auditing** (gives command lines for 4688): `auditpol /set /subcategory:"Process Creation" /success:enable` and enable *Include command line in process creation events* (Administrative Templates → System → Audit Process Creation).
- **PowerShell script block logging** (4104): enable *Turn on PowerShell Script Block Logging* in Administrative Templates → Windows Components → Windows PowerShell.
- The PowerShell, Task Scheduler and Defender operational channels must be enabled (they are on by default on Windows 10/11). Choose them in **Settings → Scan scope**.

## 6. Licensing and devices

- **Free** – no key, unlimited PCs.
- **Pro Lifetime** (€29.99) / **Pro Monthly** (€5.99) / **Pro Annual** (€49.99) – one key, **2 devices** by default; deactivate a device to move it.
- Offline use: 30 days for Pro Lifetime; subscriptions stay Pro until the paid period ends plus 14 days of grace.
- If the licensing server is unreachable, LogHunter continues in Free mode and keeps all data. Pro returns as soon as validation succeeds.
- Your license is stored encrypted for your Windows user (DPAPI). Never share your key publicly.

## 7. Data, privacy and maintenance

- Everything is stored in `%LOCALAPPDATA%\LogHunter`. Nothing is uploaded.
- **Settings → Clear captured events and findings** deletes events, findings, investigations and scan history; settings, license and custom rules stay.
- Retention: findings older than the retention setting (default 30 days) that are not linked to an investigation are removed when you prune; events older than 30 days can be removed on demand (Settings shows the size).
- Network traffic: license activation/validation, update check, price list. See PRIVACY-POLICY.md.

## 8. Limitations – please read

- LogHunter is **not** an antivirus, EDR or SIEM. It does not block anything and does not monitor in real time at the kernel level.
- Findings are **heuristics**. A finding means "this deserves a look", not "this is an attack". Expect false positives (for example off-hours logons by backup jobs).
- **No tool detects everything.** Coverage depends on which channels exist, how far back logs go (Windows overwrites old events), your audit settings and how the rules are written.
- Message-based rules assume English Windows messages; some events are localised.
- Monitoring runs while the app is open; there is no service, so no events are checked while LogHunter is closed (the next scan covers the gap if the logs still contain those events).
- Custom rules are regex-based and evaluated on your PC; a very broad rule (for example `.*`) will produce many findings.

## 9. Support

GitHub: <https://github.com/DAMIANsigata> · LinkedIn: <https://www.linkedin.com/in/gherman-damian> · Discord: `zwxde`
