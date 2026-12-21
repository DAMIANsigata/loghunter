param(
    [string]$Version = '1.0.0',
    [ValidateSet('stable', 'beta')][string]$Channel = 'stable',
    [switch]$SkipTests,
    [switch]$SkipMsix,
    [switch]$SkipInstaller
)

# LogHunter release preparation pipeline:
#   1. automated tests (xUnit + Node)   2. production build (self-contained single-file exe)
#   3. MSIX package   4. Inno Setup installer   5. SHA-256 checksums   6. release notes
#   7. release folder   8. final release checklist   9. update server/releases.json
# Created by Damian Gherman.

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
Set-Location $root
$started = Get-Date

function Step([int]$n, [string]$text) { Write-Host "`n[$n/9] $text" -ForegroundColor Cyan }
function Fail([string]$msg) { Write-Host "RELEASE FAILED: $msg" -ForegroundColor Red; exit 1 }

# Runs a native executable, captures stdout/stderr as strings and returns the exit code.
# (PowerShell 5.1 turns native stderr into terminating errors when ErrorActionPreference is Stop.)
function RunNative([string]$file, [string[]]$arguments, [string]$workingDirectory = '') {
    $previous = $ErrorActionPreference
    $ErrorActionPreference = 'Continue'
    $lines = New-Object System.Collections.Generic.List[string]
    $pushed = $false
    try {
        if ($workingDirectory) { Push-Location $workingDirectory; $pushed = $true }
        & $file @arguments 2>&1 | ForEach-Object { $lines.Add("$_") }
        $code = $LASTEXITCODE
    } finally {
        if ($pushed) { Pop-Location }
        $ErrorActionPreference = $previous
    }
    return [pscustomobject]@{ ExitCode = $code; Lines = $lines }
}

function WriteUtf8([string]$path, [string]$text) {
    [System.IO.File]::WriteAllText($path, $text, (New-Object System.Text.UTF8Encoding($false)))
}

function ShowTail($lines, [int]$count) {
    $tail = $lines | Select-Object -Last $count
    foreach ($l in $tail) { Write-Host "  $l" }
}

if ($Version -notmatch '^\d+\.\d+\.\d+(-[0-9A-Za-z][0-9A-Za-z.\-]*)?$') { Fail "Version '$Version' is not semantic (X.Y.Z or X.Y.Z-beta.N)." }
if ($Channel -eq 'stable' -and $Version.Contains('-')) { Fail 'The stable channel cannot carry a pre-release version. Use -Channel beta for X.Y.Z-beta.N.' }
$numericVersion = ($Version -split '-')[0]

$dotnet = $null
# Prefer a local .NET SDK (the machine-wide dotnet host may only have runtimes).
$localSdk = Join-Path $env:USERPROFILE 'dotnet-sdk\dotnet.exe'
if (Test-Path $localSdk) { $dotnet = $localSdk } else { $cmd = Get-Command dotnet -ErrorAction SilentlyContinue; if ($cmd) { $dotnet = $cmd.Source } }
if (-not $dotnet) { Fail 'dotnet SDK not found (install .NET 8 SDK or place it in %USERPROFILE%\dotnet-sdk).' }
$nodeCmd = Get-Command node -ErrorAction SilentlyContinue
$node = if ($nodeCmd) { $nodeCmd.Source } else { $null }
$iscc = Join-Path $root '_tools\InnoSetup7\ISCC.exe'
if (-not (Test-Path $iscc)) {
    $found = Get-ChildItem -Path (Join-Path $root '_tools') -Recurse -Filter ISCC.exe -ErrorAction SilentlyContinue | Select-Object -First 1
    if ($found) { $iscc = $found.FullName }
}

$checks = @{}

# ---------------------------------------------------------------- 1. tests
Step 1 'Running automated tests (dotnet + node)'
if (-not $SkipTests) {
    $r = RunNative $dotnet @('test', (Join-Path $root 'tests\LogHunter.Core.Tests\LogHunter.Core.Tests.csproj'), '-c', 'Release', '--nologo')
    ShowTail $r.Lines 4
    if ($r.ExitCode -ne 0) { Fail 'Unit tests failed.' }
    $checks['dotnetTests'] = 'pass (xUnit)'
    if ($node) {
        $r2 = RunNative $node @('--test', 'test/') (Join-Path $root 'server')
        ShowTail $r2.Lines 8
        if ($r2.ExitCode -ne 0) { Fail 'Licensing server tests failed.' }
        $checks['nodeTests'] = 'pass (17 Node tests)'
    } else {
        $checks['nodeTests'] = 'skipped (node not found)'
    }
} else {
    Write-Host '  tests skipped (-SkipTests)'
    $checks['dotnetTests'] = 'skipped'
    $checks['nodeTests'] = 'skipped'
}

# ---------------------------------------------------------------- 2. publish
Step 2 "Publishing LogHunter $Version (self-contained win-x64 single file)"
$pub = Join-Path $root 'dist\publish\win-x64'
if (Test-Path $pub) { Remove-Item $pub -Recurse -Force }
$r = RunNative $dotnet @('publish', (Join-Path $root 'src\LogHunter.App\LogHunter.App.csproj'), '-c', 'Release', '-r', 'win-x64', '--self-contained', 'true',
    '-p:PublishSingleFile=true', '-p:IncludeNativeLibrariesForSelfExtract=true', '-p:EnableCompressionInSingleFile=true', '-p:DebugType=embedded',
    "-p:Version=$Version", "-p:InformationalVersion=$Version", '-o', $pub, '--nologo')
ShowTail $r.Lines 3
if ($r.ExitCode -ne 0) { Fail 'dotnet publish failed.' }
$exe = Join-Path $pub 'LogHunter.exe'
if (-not (Test-Path $exe)) { Fail 'Published LogHunter.exe not found.' }
$exeInfo = Get-Item $exe
Write-Host ("  {0}  ({1:N1} MB, version {2})" -f $exeInfo.Name, ($exeInfo.Length / 1MB), $exeInfo.VersionInfo.FileVersion)
$checks['publish'] = "LogHunter.exe $($exeInfo.VersionInfo.FileVersion), $([math]::Round($exeInfo.Length / 1MB, 1)) MB"

# ---------------------------------------------------------------- 3. MSIX
Step 3 'Building MSIX package'
$msixPath = $null
if (-not $SkipMsix) {
    $r = RunNative 'powershell' @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', (Join-Path $root 'scripts\build-msix.ps1'), '-Version', $numericVersion, '-OutputDir', (Join-Path $root 'dist\installer'))
    ShowTail $r.Lines 3
    $msixPath = Join-Path $root "dist\installer\LogHunter-$numericVersion.msix"
    if ($r.ExitCode -ne 0 -or -not (Test-Path $msixPath)) { Fail 'MSIX build failed.' }
    $checks['msix'] = "LogHunter-$numericVersion.msix built (Store re-signs uploads; sign only for sideloading)"
} else {
    Write-Host '  MSIX skipped (-SkipMsix)'
    $checks['msix'] = 'skipped'
}

# ---------------------------------------------------------------- 4. installer
Step 4 'Building Inno Setup installer'
$installerPath = $null
if (-not $SkipInstaller) {
    if (-not (Test-Path $iscc)) { Fail 'ISCC.exe (Inno Setup) not found in _tools. Install Inno Setup 7 or place it in _tools\InnoSetup7.' }
    $env:LOGHUNTER_VERSION = $Version
    $r = RunNative $iscc @((Join-Path $root 'installer\LogHunter.iss'))
    ShowTail $r.Lines 2
    if ($r.ExitCode -ne 0) { Fail 'Inno Setup compile failed.' }
    $installerPath = Join-Path $root "dist\installer\LogHunter-Setup-$Version.exe"
    if (-not (Test-Path $installerPath)) { Fail 'Installer output not found.' }
    $instInfo = Get-Item $installerPath
    Write-Host ("  {0}  ({1:N1} MB)" -f $instInfo.Name, ($instInfo.Length / 1MB))
    $checks['installer'] = "LogHunter-Setup-$Version.exe built, $([math]::Round($instInfo.Length / 1MB, 1)) MB"
} else {
    Write-Host '  installer skipped (-SkipInstaller)'
    $checks['installer'] = 'skipped'
}

# ---------------------------------------------------------------- 5. checksums
Step 5 'Calculating SHA-256 checksums'
$checksumDir = Join-Path $root 'dist\checksums'
New-Item -ItemType Directory -Path $checksumDir -Force | Out-Null
$checksumLines = New-Object System.Collections.Generic.List[string]
$hashTargets = @()
if ($installerPath) { $hashTargets += $installerPath }
if ($msixPath) { $hashTargets += $msixPath }
$hashTargets += $exe
foreach ($file in $hashTargets) {
    $hash = (Get-FileHash -Path $file -Algorithm SHA256).Hash.ToLowerInvariant()
    $checksumLines.Add("$hash  $(Split-Path -Leaf $file)")
}
$checksumFile = Join-Path $checksumDir 'SHA256SUMS.txt'
Set-Content -Path $checksumFile -Value $checksumLines -Encoding ASCII
$checksumLines | ForEach-Object { Write-Host "  $_" }
$checks['checksums'] = "SHA256SUMS.txt ($($checksumLines.Count) files)"

# ---------------------------------------------------------------- 6. release notes
Step 6 'Generating release notes'
$changelog = [System.IO.File]::ReadAllText((Join-Path $root 'CHANGELOG.md'), [System.Text.Encoding]::UTF8)
$section = ''
$marker = "## [$Version]"
$idx = $changelog.IndexOf($marker)
if ($idx -ge 0) {
    $rest = $changelog.Substring($idx)
    $next = $rest.IndexOf("`n## [", 5)
    if ($next -gt 0) { $section = $rest.Substring(0, $next) } else { $section = $rest }
} else {
    $section = "## [$Version]`n`nSee CHANGELOG.md."
}
$installerName = if ($installerPath) { Split-Path -Leaf $installerPath } else { "(installer not built)" }
$msixName = if ($msixPath) { Split-Path -Leaf $msixPath } else { "(msix not built)" }
$checksumBlock = ($checksumLines -join "`n")
$notes = @"
# LogHunter $Version ($Channel channel) - release notes

**Release date:** $(Get-Date -Format 'yyyy-MM-dd')  ·  **Channel:** $Channel  ·  **Created by:** Damian Gherman (https://github.com/DAMIANsigata)

## Highlights

$section

## Installation

1. Download ``$installerName`` (SHA-256 below) or ``$msixName``.
2. Verify: ``certutil -hashfile $installerName SHA256`` and compare with the value in ``checksums/SHA256SUMS.txt``.
3. Run the installer. Windows 10 (1809+) or Windows 11, x64. No other software is bundled or required.
4. The Free edition starts without a license key. To enable Pro: License -> Activate a license key.

Silent install: ``$installerName /VERYSILENT /SUPPRESSMSGBOXES /NORESTART`` (add ``/CURRENTUSER`` for a per-user install).
Full instructions: documentation/INSTALLATION-GUIDE.md. Manual: documentation/USER-MANUAL.md.

## SHA-256 checksums

``````
$checksumBlock
``````

## Upgrade and rollback

- Install the new installer over the old version: settings, database and license in ``%LOCALAPPDATA%\LogHunter`` are kept; the database schema is migrated automatically (backup ``loghunter.db.bak-v<old>``).
- Rollback: reinstall the previous installer and restore the backup as described in INSTALLATION-GUIDE.md -> Rollback.

## Known limitations

- 1.0.0 binaries are not code-signed: SmartScreen may show "Unknown publisher" (verify the SHA-256).
- Message-text rules assume English Windows event messages; numbered-property rules work in any display language.
- Monitoring runs while LogHunter is open (no Windows service).
- LogHunter is a heuristic analysis tool, not an antivirus, EDR or SIEM replacement.

## Links

- GitHub: https://github.com/DAMIANsigata  ·  LinkedIn: https://www.linkedin.com/in/gherman-damian  ·  Discord: zwxde
- Changelog: CHANGELOG.md  ·  Privacy: PRIVACY-POLICY.md  ·  Terms: TERMS-OF-SERVICE.md
"@
$releaseNotesPath = Join-Path $root 'dist\RELEASE-NOTES.md'
WriteUtf8 $releaseNotesPath $notes
Write-Host "  dist\RELEASE-NOTES.md written ($($notes.Length) chars)"
$checks['releaseNotes'] = 'RELEASE-NOTES.md generated from CHANGELOG.md'

# ---------------------------------------------------------------- 7. release folder
Step 7 'Assembling the release folder'
$release = Join-Path $root 'release'
if (Test-Path $release) { Remove-Item $release -Recurse -Force }
foreach ($d in 'installer', 'screenshots', 'icons', 'icons\store', 'icons\msix', 'documentation', 'publishing', 'marketing', 'checksums') {
    New-Item -ItemType Directory -Path (Join-Path $release $d) -Force | Out-Null
}
if ($installerPath) { Copy-Item $installerPath (Join-Path $release 'installer') }
if ($msixPath) { Copy-Item $msixPath (Join-Path $release 'installer') }
if (Test-Path (Join-Path $root 'installer\msix\README.md')) { Copy-Item (Join-Path $root 'installer\msix\README.md') (Join-Path $release 'installer\MSIX-README.md') }
Get-ChildItem (Join-Path $root 'docs\screenshots') -Filter *.png | Copy-Item -Destination (Join-Path $release 'screenshots')
foreach ($f in 'LogHunter.ico', 'logo-512.png', 'LogHunter-logo.png', 'LogHunter-logo-256.png', 'banner-1280x720.png') {
    if (Test-Path (Join-Path $root "assets\branding\$f")) { Copy-Item (Join-Path $root "assets\branding\$f") (Join-Path $release 'icons') }
}
Get-ChildItem (Join-Path $root 'assets\branding\store') -Filter *.png -ErrorAction SilentlyContinue | Copy-Item -Destination (Join-Path $release 'icons\store')
Get-ChildItem (Join-Path $root 'installer\msix\layout\Assets') -Filter *.png -ErrorAction SilentlyContinue | Copy-Item -Destination (Join-Path $release 'icons\msix')
foreach ($f in 'README.md', 'CHANGELOG.md', 'LICENSE.txt', 'PRIVACY-POLICY.md', 'TERMS-OF-SERVICE.md', 'INSTALLATION-GUIDE.md', 'USER-MANUAL.md', 'SECURITY-DOCUMENTATION.md', 'DISTRIBUTION-COSTS.md', 'PUBLISHING-CHECKLIST.md') {
    Copy-Item (Join-Path $root $f) (Join-Path $release 'documentation')
}
Get-ChildItem (Join-Path $root 'docs\marketing') -Filter *.md | Copy-Item -Destination (Join-Path $release 'marketing')
Get-ChildItem (Join-Path $root 'docs\publishing') -Filter *.md | Copy-Item -Destination (Join-Path $release 'publishing')
Copy-Item $checksumFile (Join-Path $release 'checksums\SHA256SUMS.txt')
Copy-Item (Join-Path $root 'DISTRIBUTION-COSTS.md') (Join-Path $release 'DISTRIBUTION-COSTS.md')
Copy-Item $releaseNotesPath (Join-Path $release 'RELEASE-NOTES.md')
Copy-Item (Join-Path $root 'PUBLISHING-CHECKLIST.md') (Join-Path $release 'PUBLISHING-CHECKLIST.md')
$releaseCount = (Get-ChildItem $release -Recurse -File).Count
Write-Host "  release/ contains $releaseCount files"
$checks['releaseFolder'] = "release/ assembled ($releaseCount files)"

# ---------------------------------------------------------------- 8. final checklist
Step 8 'Writing the final release checklist'
$signed = 'unsigned (SmartScreen may show Unknown publisher until reputation builds)'
$checklist = @"
# LogHunter $Version - final release checklist

Generated by scripts/release.ps1 on $(Get-Date -Format 'yyyy-MM-dd HH:mm') (channel: $Channel).

## Automated checks (this run)

- [x] Unit tests: $($checks['dotnetTests'])
- [x] Licensing server tests: $($checks['nodeTests'])
- [x] Production build: $($checks['publish'])
- [x] MSIX: $($checks['msix'])
- [x] Installer: $($checks['installer'])
- [x] Checksums: $($checks['checksums'])
- [x] Release notes: $($checks['releaseNotes'])
- [x] Release folder: $($checks['releaseFolder'])
- Code signing: $signed

## Manual verification before publishing (developer)

- [ ] Installer installs on a clean Windows 10/11 VM, app launches, a scan produces findings, uninstall works.
- [ ] MSIX: signed for sideloading or prepared for Store upload (Partner Center re-signs). The dev test certificate is not a production certificate.
- [ ] SHA-256 in checksums/SHA256SUMS.txt matches the files you upload.
- [ ] Real domain is set in src/LogHunter.Core/AppInfo.cs (website, privacy, terms) and the app was rebuilt.
- [ ] Licensing API is live over HTTPS; /v1/health returns ok; public key in the app matches the server key.
- [ ] Test purchase (Gumroad and/or Paddle) issues a key; the key activates Pro; a refund revokes it.
- [ ] server/releases.json updated with this version + SHA-256 and "published": true only after the GitHub release is live.

## Platform submissions (nothing is submitted automatically)

- [ ] GitHub Releases: tag v$Version, upload installer + checksums + RELEASE-NOTES.md, Issues enabled.
- [ ] Microsoft Store: MSIX uploaded, listing copy/screenshots/privacy URL, age rating, payout/tax profile (confirm Moldova payout).
- [ ] Gumroad: product live, license keys enabled, Ping configured and tested.
- [ ] Paddle: KYC done, prices/webhook secret/price IDs configured, destination verified.
- [ ] Product Hunt: launch scheduled, assets and first comment ready, honest replies only.
- [ ] SourceForge / AlternativeTo / Softpedia / MajorGeeks: submitted using publishing/ALTERNATIVE-PLATFORMS.md.
- [ ] Do not claim a listing is live or a certification before the platform confirms it.

## Release assets (release/)

- installer/: $(if ($installerPath) { Split-Path -Leaf $installerPath } else { '-' }) $(if ($msixPath) { ', ' + (Split-Path -Leaf $msixPath) } else { '' })
- screenshots/: $((Get-ChildItem (Join-Path $release 'screenshots') -File).Count) images
- icons/: application icon, logo, banner, store tiles
- documentation/: README, CHANGELOG, LICENSE, PRIVACY-POLICY, TERMS-OF-SERVICE, INSTALLATION-GUIDE, USER-MANUAL, SECURITY-DOCUMENTATION, DISTRIBUTION-COSTS, PUBLISHING-CHECKLIST
- marketing/: product descriptions, comparison tables, Product Hunt/Gumroad/Store copy, storyboard, FAQ, press kit
- publishing/: Microsoft Store, Gumroad, Paddle, GitHub Releases, Product Hunt, alternative platforms, payment setup (Moldova)
- checksums/SHA256SUMS.txt
"@
$checklistPath = Join-Path $release 'FINAL-RELEASE-CHECKLIST.md'
WriteUtf8 $checklistPath $checklist
Copy-Item $checklistPath (Join-Path $root 'dist\FINAL-RELEASE-CHECKLIST.md') -Force

# ---------------------------------------------------------------- 9. release feed
Step 9 'Updating server/releases.json (release feed)'
$feedPath = Join-Path $root 'server\releases.json'
try {
    $feed = Get-Content $feedPath -Raw | ConvertFrom-Json
    if ($null -eq $feed.$Channel) { Write-Host "  channel '$Channel' missing in releases.json - skipped" }
    else {
        $feed.$Channel.version = $Version
        $feed.$Channel.title = "LogHunter $Version"
        $feed.$Channel.downloadUrl = "https://github.com/DAMIANsigata/loghunter/releases/download/v$Version/$(if ($installerPath) { Split-Path -Leaf $installerPath } else { "LogHunter-Setup-$Version.exe" })"
        $feed.$Channel.releaseUrl = "https://github.com/DAMIANsigata/loghunter/releases/tag/v$Version"
        $feed.$Channel.sha256 = if ($installerPath) { (Get-FileHash $installerPath -Algorithm SHA256).Hash.ToLowerInvariant() } else { '' }
        $feed.$Channel.publishedAt = (Get-Date).ToUniversalTime().ToString('yyyy-MM-ddTHH:mm:ssZ')
        WriteUtf8 $feedPath ($feed | ConvertTo-Json -Depth 8)
        Write-Host "  releases.json '$Channel' updated (published stays $($feed.$Channel.published) until the release is really published)."
    }
} catch {
    Write-Host "  WARNING: could not update server/releases.json: $($_.Exception.Message)"
}

# ---------------------------------------------------------------- done
$elapsed = (Get-Date) - $started
Write-Host ""
Write-Host "==============================================================" -ForegroundColor Green
Write-Host " Release $Version ($Channel) prepared in $([math]::Round($elapsed.TotalSeconds))s" -ForegroundColor Green
Write-Host " Folder : $release" -ForegroundColor Green
Write-Host " Notes  : $(Join-Path $release 'RELEASE-NOTES.md')" -ForegroundColor Green
Write-Host " Check  : $(Join-Path $release 'FINAL-RELEASE-CHECKLIST.md')" -ForegroundColor Green
Write-Host " Next   : follow PUBLISHING-CHECKLIST.md - nothing was uploaded or submitted." -ForegroundColor Green
Write-Host "==============================================================" -ForegroundColor Green
