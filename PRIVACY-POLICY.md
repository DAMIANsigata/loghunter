# LogHunter Privacy Policy

**Last updated: 21 December 2026**

LogHunter is created and operated by **Damian Gherman** ("we", "the developer"). This policy explains what LogHunter does with your data. In short: your Windows event logs, findings and investigations stay on your computer; the only network traffic is license validation, update checks and the public price list.

Contact: [github.com/DAMIANsigata](https://github.com/DAMIANsigata) · [linkedin.com/in/gherman-damian](https://www.linkedin.com/in/gherman-damian) · Discord: `zwxde`

## 1. What LogHunter reads

To analyse your Windows event logs, LogHunter reads the event channels you select (for example System, Application, Security, PowerShell, Task Scheduler and Microsoft Defender operational logs) through the standard Windows Event Log API.

Collected event data is stored **locally** in a SQLite database:

- `%LOCALAPPDATA%\LogHunter\loghunter.db` – captured events (time, channel, event ID, level, provider, computer name, record ID, user name if the event contains one, message text, event properties, raw XML), findings, investigations, scan history and settings.
- `%LOCALAPPDATA%\LogHunter\license.dat` – your license token, encrypted with Windows DPAPI (current user).
- `%LOCALAPPDATA%\LogHunter\custom-rules.json` – your custom rules.
- `%LOCALAPPDATA%\LogHunter\reports\` – PDF reports you generate.
- `%LOCALAPPDATA%\LogHunter\logs\loghunter.log` – a small diagnostic log (no event content).
- `%LOCALAPPDATA%\LogHunter\pricing-cache.json`, `update-cache.json` – cached public data.

LogHunter does **not** upload any of this to us. There is no telemetry, no analytics and no crash reporting.

## 2. When LogHunter connects to the internet

| Purpose | What is sent | When |
|---|---|---|
| License activation | license key, device ID (a SHA-256 hash derived from the Windows MachineGuid, not reversible), device name, app version, OS version | when you press **Activate** |
| License validation | signed license token, device ID, app version | when you press **Validate now**, and at most once per day when Pro is active |
| License deactivation | signed license token, device ID | when you press **Deactivate this device** |
| Update check | app version, release channel (stable/beta) | at startup (if enabled) and when you press **Check now** |
| Price list | none (plain GET request) | at startup and when you open the License page |
| Purchase | your browser opens the checkout page of the merchant of record (Paddle or Gumroad) | when you press **Buy now** |

The licensing service is operated by the developer and is hosted in the European Union. Requests are sent over HTTPS. Server-side, the licensing service stores the license key (for lookup and support), license status, the last four visible characters of the key, e-mail address supplied at purchase, plan and expiry, the device identifiers/names you activated and a short audit record of activation events.

## 3. Payments

Purchases are processed by a **merchant of record** – Paddle.com (Paddle Billing) or Gumroad – depending on where you buy. They handle the payment and applicable taxes. **LogHunter never sees or stores your card details.** Their privacy policies apply to the payment data they collect: [paddle.com/privacy](https://www.paddle.com/legal/privacy) and [gumroad.com/privacy](https://gumroad.com/privacy).

We receive from them what is needed to issue your license: e-mail address, product/plan, order or subscription reference, and refund/cancellation status.

## 4. Legal bases (GDPR)

Where the GDPR applies, the processing is based on:
- **contract** – issuing and validating your license key and providing updates;
- **legitimate interest** – preventing license abuse (device limits, revocation of refunded orders);
- **consent** – when you contact us (for example by e-mail) you decide what to share.

## 5. Retention

- **On your computer:** you control the data. Settings offer "Clear captured events and findings"; uninstalling LogHunter keeps `%LOCALAPPDATA%\LogHunter` unless you delete it.
- **Licensing service:** license records are kept while the license is active and for up to 24 months afterwards (accounting and support), then deleted or anonymised. Device activations are deleted when you deactivate or when the license is removed.

## 6. Your rights

You may request access, correction or deletion of the license data we hold about you by contacting the address above. You also have the right to complain to the data protection authority in your country (in the Republic of Moldova, the National Center for Personal Data Protection).

## 7. Children

LogHunter is a tool for IT professionals and power users and is not directed at children.

## 8. Changes

If this policy changes, the updated version is published at the URL where you found it and its date is updated.

## 9. Cookies and tracking

The LogHunter website and documentation use no tracking cookies. The checkout pages of Paddle and Gumroad may use their own cookies under their policies.
