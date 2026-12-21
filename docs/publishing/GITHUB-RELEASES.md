# Publishing the Free Edition on GitHub Releases

Status: **prepared, not published.** Create the repository and release manually (nothing is pushed automatically).

Suggested repository: `https://github.com/DAMIANsigata/loghunter` (public, Issues enabled for the public issue tracker).

## 1. What goes into the repository

Only what you choose to publish. Do **not** publish:
- `server/.env`, `server/keys/license-private-key.pem`, `server/data/`, `_testdata/`, `_build-keys/`, `dist/`, `obj/`, `bin/`, `_tools/`.

Suggested `.gitignore` covers those (already in the repository). The server's private key must stay private; the public key is fine to publish (it is embedded in the app).

## 2. Release assets (built by `scripts/release.ps1`)

For tag `v1.0.0`, upload from `release/`:
- `installer/LogHunter-Setup-1.0.0.exe` — main download
- `installer/LogHunter-1.0.0.msix` (optional)
- `checksums/SHA256SUMS.txt`
- `RELEASE-NOTES.md`
- `documentation/*` (README, INSTALLATION-GUIDE, USER-MANUAL, CHANGELOG, LICENSE, PRIVACY-POLICY, TERMS-OF-SERVICE, SECURITY-DOCUMENTATION)
- `marketing/*` (descriptions, screenshots are optional on the release page)

## 3. Steps

1. Create the public repository `loghunter` under your GitHub account. Add the README, CHANGELOG, LICENSE, docs (the "Free Edition" repository — the Pro source and the licensing server can stay in a private repo or also be public).
2. Push the code for the version you release; tag it: `git tag -a v1.0.0 -m "LogHunter 1.0.0"` and `git push origin v1.0.0`.
3. GitHub → **Releases → Draft a new release** → choose tag `v1.0.0`, title "LogHunter 1.0.0".
4. Paste the content of `release/RELEASE-NOTES.md` into the description (includes highlights, installation instructions, SHA-256 checksums, known limitations, upgrade/rollback notes).
5. Attach the assets listed above and **Publish release**.
6. Verify: the download links work, `checksums/SHA256SUMS.txt` matches the assets, the release is not marked pre-release for `stable` (mark `v1.1.0-beta.1` as "pre-release" for the beta channel).
7. Update `server/releases.json` so the in-app update banner works:
   ```json
   "stable": { "version": "1.0.0", "published": true, "downloadUrl": "https://github.com/DAMIANsigata/loghunter/releases/download/v1.0.0/LogHunter-Setup-1.0.0.exe",
                "releaseUrl": "https://github.com/DAMIANsigata/loghunter/releases/tag/v1.0.0", "sha256": "<hash>", "publishedAt": "2026-12-21T00:00:00Z" }
   ```
   (the release script fills `sha256` and `version` into `server/releases.json` — keep `published: false` until the release is actually live, then flip it).

## 4. Public issue tracker

Enable **Issues** in the repository settings. Suggested labels: `bug`, `rule-request`, `false-positive`, `question`, `docs`. Pin an issue with the reporting template:

```markdown
**What happened**
**Windows version / LogHunter version**
**Which channel and event IDs are involved** (Event Explorer → select event → copy the Event ID and provider)
**Steps to reproduce**
LogHunter stores logs locally; paste only what you are comfortable sharing (event messages may contain user names and paths).
```

Do not ask users to upload their whole database publicly.

## 5. Version history

`CHANGELOG.md` is the version history; keep it updated with every release using the Keep a Changelog format. Each GitHub release description should be a copy of the matching changelog section plus the checksums.

## 6. Release channels

| Channel | Tag pattern | GitHub setting | `releases.json` |
|---|---|---|---|
| Stable | `v1.0.0`, `v1.0.1`, `v1.1.0` | normal release | `"stable"` |
| Beta | `v1.1.0-beta.1` | tick **Set as a pre-release** | `"beta"` |

The app checks `/v1/releases/latest?channel=stable|beta`; stable ignores pre-release versions even if they were placed in the stable slot.

## 7. Checklist

- [ ] Repository public, Issues enabled, README links to the release and to the Store/Gumroad pages.
- [ ] Tag, release notes and assets uploaded; `SHA256SUMS.txt` matches.
- [ ] Free Edition installer works on a clean VM (no key needed, Free rules active).
- [ ] `server/releases.json` updated with the real version, URL, SHA-256 and `published: true` only after the release is live.
- [ ] No secrets committed (`git secrets` / search for `ADMIN_TOKEN`, `PRIVATE KEY`).
