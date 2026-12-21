# LogHunter Installation Guide

Version 1.0.0 · Created by Damian Gherman · Windows 10 (1809+) / Windows 11 · x64

## 1. What you download

| File | Purpose |
|---|---|
| `installer/LogHunter-Setup-1.0.0.exe` | Standard installer (Inno Setup). Recommended. |
| `installer/LogHunter.msix` | MSIX package for Microsoft Store or sideloading (requires a trusted signature for sideloading; the Store re-signs uploads). |
| `checksums/SHA256SUMS.txt` | SHA-256 of every release file. Verify before installing. |
| `documentation/` | This guide, the user manual, policies, security documentation. |

LogHunter is a **self-contained .NET 8 single file**: you do not need to install .NET, SQLite or any other runtime. The installer only copies LogHunter and its documentation; it bundles no third-party software.

## 2. Verify the download (recommended)

```powershell
certutil -hashfile LogHunter-Setup-1.0.0.exe SHA256
```

Compare the output with the line for the file in `checksums/SHA256SUMS.txt`. If they differ, do not install and download again.

## 3. Install with the installer

1. Double-click **LogHunter-Setup-1.0.0.exe**.
2. If Windows SmartScreen shows "Windows protected your PC" (the 1.0.0 build is not code-signed yet), choose **More info → Run anyway** — after verifying the checksum above.
3. Accept the license agreement (LICENSE.txt), choose the destination folder, optionally tick **Create a desktop shortcut**, and click **Install**.
4. By default the installer asks for administrator rights and installs to `C:\Program Files\LogHunter` (all users). If you choose "Install for me only", it installs to `%LOCALAPPDATA%\Programs\LogHunter` and needs no elevation.
5. Start **LogHunter** from the Start menu.

### Silent / scripted install

```powershell
# all users (default)
LogHunter-Setup-1.0.0.exe /VERYSILENT /SUPPRESSMSGBOXES /NORESTART /TASKS="desktopicon,startmenu"
# current user only, no desktop icon
LogHunter-Setup-1.0.0.exe /VERYSILENT /SUPPRESSMSGBOXES /NORESTART /CURRENTUSER
```

Uninstall: **Settings → Apps → Installed apps → LogHunter → Uninstall**, or `"C:\Program Files\LogHunter\unins000.exe" /VERYSILENT`.

## 4. Install from the Microsoft Store or MSIX

- **Microsoft Store**: search for LogHunter and press Install. Updates arrive through the Store.
- **MSIX sideload**: the package must be signed by a certificate your PC trusts, or by the Store when submitted. For a local test build, trust the supplied development certificate first (see `installer/msix/README.md`), then double-click the `.msix`.

The MSIX installs under `C:\Program Files\WindowsApps\…LogHunter…` and launches through the `LogHunter` app execution alias (`LogHunter.exe` on PATH).

## 5. First run

1. LogHunter opens on the **Dashboard**. The Free edition needs no license key and no account.
2. A scan starts automatically if the last scan is older than 15 minutes (you can turn this off in **Settings**).
3. To analyse the **Security** log (and the PowerShell / Task Scheduler / Defender operational channels), LogHunter needs administrator rights: click **Restart as administrator** on the Dashboard banner or in the title bar.
4. Results appear under **Findings** and **Event Explorer**.

## 6. Activate Pro

1. Buy a license at the checkout on the **License** page (Paddle or Gumroad).
2. Copy the key from your receipt (e.g. `LH-PRO-…` or the Gumroad license key).
3. **License → Activate a license key** → paste → **Activate**. One internet connection is needed.
4. The sidebar switches to **Pro Lifetime** or **Pro Subscription**. You can use Pro offline for 30 days (Lifetime) or 14 days after the paid period ends (subscription), then validate again.

## 7. Updates

- LogHunter checks `/v1/releases/latest` on the channel chosen in **Settings** (Stable or Beta) and shows a banner when a newer version exists.
- Install the new `LogHunter-Setup-<version>.exe` over the old one; settings, database and license are kept (`%LOCALAPPDATA%\LogHunter`).
- The database schema is migrated automatically with a backup copy (`loghunter.db.bak-v<old>`). If you have a problem after an update, see Rollback below.

## 8. Where your data lives

| Path | Content |
|---|---|
| `%LOCALAPPDATA%\LogHunter\loghunter.db` | events, findings, investigations, settings |
| `%LOCALAPPDATA%\LogHunter\license.dat` | your license token (DPAPI encrypted) |
| `%LOCALAPPDATA%\LogHunter\custom-rules.json` | custom rules (Pro) |
| `%LOCALAPPDATA%\LogHunter\reports\` | generated PDF reports |
| `%LOCALAPPDATA%\LogHunter\logs\loghunter.log` | diagnostic log |

Uninstalling keeps this folder (so your data and license survive a reinstall). Delete it manually to remove everything.

## 9. Rollback

1. Uninstall the current version (your data stays in `%LOCALAPPDATA%\LogHunter`).
2. Install the previous installer from your archive (`LogHunter-Setup-<old>.exe`).
3. If the new version already migrated the database, restore the automatic backup: close LogHunter, copy `%LOCALAPPDATA%\LogHunter\loghunter.db.bak-v<oldversion>` over `loghunter.db` (delete `loghunter.db-wal` / `-shm` as well), then start LogHunter.
4. If the new version cannot open a database created by a newer schema, it shows a clear message instead of changing it — go back to the newer version or restore the backup.

## 10. Troubleshooting

| Symptom | Solution |
|---|---|
| Security log shows "Access is denied" | Use **Restart as administrator**. |
| A channel returns "was not found" | That operational channel does not exist or is disabled on this PC (e.g. PowerShell script block logging is off). Enable it in Event Viewer or via `wevtutil`. |
| "Unknown publisher" in SmartScreen | Expected for unsigned 1.0.0 builds; verify the SHA-256 and continue. |
| Activation says the server cannot be reached | Check your internet connection / firewall. LogHunter keeps working in Free mode; try **Validate now** later. |
| Activation says "already activated on 2 devices" | On the other PC use **License → Deactivate this device**, or deactivate a device from the customer portal of the merchant. |
| Pro features paused after a long offline period | Connect to the internet and press **Validate now** on the License page. |
| Update banner never appears | The release feed (`/v1/releases/latest`) has no published release on your channel yet, or your firewall blocks the licensing API. |
| App does not start after an update | See Rollback; check `%LOCALAPPDATA%\LogHunter\logs\loghunter.log`. |

Support: GitHub <https://github.com/DAMIANsigata> · LinkedIn <https://www.linkedin.com/in/gherman-damian> · Discord `zwxde`
