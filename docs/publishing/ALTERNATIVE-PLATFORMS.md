# Alternative distribution platforms

Status: **evaluated and prepared; nothing submitted.** Each platform below was checked in December 2026; requirements can change, so re-read the submission page before submitting.

Summary: all four are free basic listings, all require a stable build, screenshots, a description and a licence/privacy policy, and all review submissions manually.

| Platform | How to submit | Cost | What they want | Review | Country limits | Verdict |
|---|---|---|---|---|---|---|
| **SourceForge** | Register a vendor account (`sourceforge.net/user/registration_business`), then "Add a Commercial Product" at `sourceforge.net/software/vendors/new` | Free basic listing; paid promotion available (free status not stated on the form — verify) | Name, category, description, screenshots, icon, download URL, licence | Human review; queue possible | No known restriction | **Useful** for a second download mirror and SEO; submit the Free edition installer and link to the Pro page |
| **AlternativeTo** | Sign in (e-mail verified), "Suggest new application": platforms, licence, description, tags, icon, screenshots, official URL, pricing | Free; optional one-time fee for priority review (1–2 business days) | Product name + official URL, description, tags from their vocabulary, author record, screenshots, prices | Backlog review | No known restriction | **Good** — list LogHunter as an alternative to Event Viewer / EventLog Analyzer / FullEventLogView etc. |
| **Softpedia** | `softpedia.com/user/submit.shtml` — form or PAD file | Free | Stable build, name, version, changelog, description, screenshots, icon, download URL, developer website, support e-mail, EULA/privacy policy if data is collected | Editor review; Softpedia may add a "100% Clean" badge after scanning the installer (that badge is theirs to award — do not claim it yourself) | No known restriction | **Worth trying** for an older, high-traffic audience; expect strict editorial review |
| **MajorGeeks** | E-mail `mgnews@majorgeeks.com` (per their forum guidance) with the product details, download link and licence | Free | Must fit one of their categories, rated ≥ 4 stars by their reviewers, reasonably priced or free | Manual review, long queue | No known restriction | **Optional**; best after you have a signed installer and a few user reviews |

## Prepared submission kit (same for all four)

Use `release/marketing/SHORT-DESCRIPTION.md`, `release/marketing/FULL-DESCRIPTION.md`, `release/screenshots/` and `release/icons/logo-512.png`.

Standard blurb (190 chars) for directory forms:
> LogHunter makes Windows event logs easy to read: local analysis with heuristic detection rules, plain-language findings and evidence. Free edition; Pro adds correlation, monitoring, PDF reports and custom rules. Windows 10/11.

Category suggestions: *System Utilities → System Information / Security / Log analysis*; tags: `windows-event-log`, `event-viewer`, `log-analysis`, `security`, `sysadmin`, `windows`, `privacy`.

## Submission rules that apply everywhere

- Submit only the **released** build (v1.0.0 with checksums), never a draft.
- Do not claim a "certified" or "100% clean" status that a platform has not awarded you.
- Use your real developer identity: **Damian Gherman**, https://github.com/DAMIANsigata.
- Provide the privacy policy URL and support contact; LogHunter stores data locally, so state "no telemetry, no cloud".
- Include the SHA-256 of the installer in the submission notes if the form allows it.
- One listing per product; do not create duplicate entries.

## Tracking

Record where you submitted and when (keep a simple table in your notes): platform, date, listing URL (once live), status. Update the README "Available on" section with a link only after the listing is actually approved.

Sources: [SourceForge vendor form](https://sourceforge.net/software/vendors/new), [AlternativeTo FAQ](https://alternativeto.net/faq/), [Softpedia submission](https://www.softpedia.com/user/submit.shtml), [MajorGeeks submission thread](https://forums.majorgeeks.com/threads/can-i-submit-an-app.326463/).
