param(
    [string]$Version = '1.0.0',
    [string]$IdentityName = 'ZWXDE.LogHunter',
    [string]$Publisher = 'CN=55981815-3A07-49EB-814F-5626B9C3E4C0',
    [string]$PublisherDisplayName = 'ZWXDE',
    [string]$OutputDir = ''
)

# Builds the Microsoft Store variant of the MSIX: same payload as the sideload package but with the
# product identity reserved in Partner Center (Package/Identity/Name, Publisher, PublisherDisplayName).
# Upload the result to Partner Center > Packages. The Store re-signs the package; do not sign it here.

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
if (-not $OutputDir) { $OutputDir = Join-Path $root 'dist\installer' }

$makeappx = Get-ChildItem -Path (Join-Path $root '_tools\sdk') -Recurse -Filter makeappx.exe -ErrorAction SilentlyContinue |
    Where-Object { $_.Directory.Name -eq 'x64' } | Select-Object -First 1
if (-not $makeappx) { throw 'makeappx.exe not found. Download Microsoft.Windows.SDK.BuildTools into _tools/sdk (see scripts/release.ps1).' }

$srcLayout = Join-Path $root 'installer\msix\layout'
$storeLayout = Join-Path $root 'dist\msix-store-layout'
if (-not (Test-Path (Join-Path $srcLayout 'LogHunter.exe'))) { throw 'installer/msix/layout/LogHunter.exe missing - run scripts/build-msix.ps1 or scripts/release.ps1 first.' }

if (Test-Path $storeLayout) { Remove-Item $storeLayout -Recurse -Force }
New-Item -ItemType Directory -Path $storeLayout -Force | Out-Null
Copy-Item (Join-Path $srcLayout '*') $storeLayout -Recurse -Force

$manifestPath = Join-Path $storeLayout 'AppxManifest.xml'
$manifest = Get-Content $manifestPath -Raw
$fourPart = "$Version.0"
$manifest = [regex]::Replace($manifest, '<Identity Name="[^"]+"\s+Publisher="[^"]+"\s+Version="[^"]+"',
    '<Identity Name="' + $IdentityName + '" Publisher="' + $Publisher + '" Version="' + $fourPart + '"')
$manifest = [regex]::Replace($manifest, '<PublisherDisplayName>[^<]+</PublisherDisplayName>', '<PublisherDisplayName>' + $PublisherDisplayName + '</PublisherDisplayName>')
Set-Content $manifestPath $manifest -Encoding UTF8

New-Item -ItemType Directory -Path $OutputDir -Force | Out-Null
$msix = Join-Path $OutputDir "LogHunter-$Version-store.msix"
if (Test-Path $msix) { Remove-Item $msix -Force }
& $makeappx.FullName pack /d $storeLayout /p $msix /o | Out-Host
if ($LASTEXITCODE -ne 0) { throw "makeappx failed with exit code $LASTEXITCODE" }
Write-Output "Packed Store package $msix ($([math]::Round((Get-Item $msix).Length / 1MB, 1)) MB) identity=$IdentityName publisher=$Publisher"
