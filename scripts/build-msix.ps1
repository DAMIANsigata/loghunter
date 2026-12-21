param(
    [string]$Version = '1.0.0',
    [string]$PublishDir = '',
    [string]$OutputDir = '',
    [string]$SignPfx = '',
    [string]$SignPfxPassword = '',
    [switch]$SelfSignForTest
)

# Builds LogHunter.msix from installer/msix/layout using makeappx.exe from the Windows SDK BuildTools package.
# -Version: semantic version (X.Y.Z) -> manifest version X.Y.Z.0
# -SignPfx: optional PFX to sign the package (for Store uploads the Store re-signs; signing is only needed for sideloading)
# -SelfSignForTest: creates a self-signed test certificate in the current user store, signs the package and trusts it
#                   for the current user (development / installation test only -- never publish this certificate)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
if (-not $PublishDir) { $PublishDir = Join-Path $root 'dist\publish\win-x64' }
if (-not $OutputDir) { $OutputDir = Join-Path $root 'dist\installer' }

$makeappx = Get-ChildItem -Path (Join-Path $root '_tools\sdk') -Recurse -Filter makeappx.exe -ErrorAction SilentlyContinue |
    Where-Object { $_.Directory.Name -eq 'x64' } | Select-Object -First 1
$signtool = Get-ChildItem -Path (Join-Path $root '_tools\sdk') -Recurse -Filter signtool.exe -ErrorAction SilentlyContinue |
    Where-Object { $_.Directory.Name -eq 'x64' } | Select-Object -First 1
if (-not $makeappx) { throw 'makeappx.exe not found. Download Microsoft.Windows.SDK.BuildTools into _tools/sdk (see scripts/release.ps1).' }

$layout = Join-Path $root 'installer\msix\layout'
$exe = Join-Path $PublishDir 'LogHunter.exe'
if (-not (Test-Path $exe)) { throw "Published exe not found: $exe. Run the publish step first." }

Copy-Item $exe (Join-Path $layout 'LogHunter.exe') -Force

# Unqualified asset names (used by the manifest without a PRI resource index) = scale-100 copies
$assets = Join-Path $layout 'Assets'
foreach ($name in 'Square44x44Logo', 'Square150x150Logo', 'StoreLogo', 'Wide310x150Logo') {
    Copy-Item (Join-Path $assets "$name.scale-100.png") (Join-Path $assets "$name.png") -Force
}

python (Join-Path $root 'scripts\make-store-assets.py') | Out-Null
Copy-Item (Join-Path $assets 'Square150x150Logo.scale-400.png') (Join-Path $assets 'Square310x310Logo.png') -Force
Copy-Item (Join-Path $assets 'Wide310x150Logo.scale-200.png') (Join-Path $assets 'SplashScreen.png') -Force

$manifestPath = Join-Path $layout 'AppxManifest.xml'
$manifest = Get-Content $manifestPath -Raw
$fourPart = "$Version.0"
$manifest = [regex]::Replace($manifest, '<Identity Name="([^"]+)"\s+Publisher="([^"]+)"\s+Version="[^"]+"', '<Identity Name="$1" Publisher="$2" Version="' + $fourPart + '"')
Set-Content $manifestPath $manifest -Encoding UTF8

New-Item -ItemType Directory -Path $OutputDir -Force | Out-Null
$msix = Join-Path $OutputDir "LogHunter-$Version.msix"
if (Test-Path $msix) { Remove-Item $msix -Force }
& $makeappx.FullName pack /d $layout /p $msix /o | Out-Host
if ($LASTEXITCODE -ne 0) { throw "makeappx failed with exit code $LASTEXITCODE" }
Write-Output "Packed $msix ($([math]::Round((Get-Item $msix).Length / 1MB, 1)) MB)"

if ($SelfSignForTest) {
    $cert = New-SelfSignedCertificate -Type CodeSigningCert -Subject 'CN=Damian Gherman' -KeyAlgorithm RSA -KeyLength 3072 `
        -HashAlgorithm SHA256 -CertStoreLocation 'Cert:\CurrentUser\My' -NotAfter (Get-Date).AddYears(1) `
        -TextExtension @('2.5.29.37={text}1.3.6.1.5.5.7.3.3')
    $cerPath = Join-Path $OutputDir 'LogHunter-DevTestCert.cer'
    Export-Certificate -Cert $cert -FilePath $cerPath -Force | Out-Null
    Import-Certificate -FilePath $cerPath -CertStoreLocation 'Cert:\CurrentUser\TrustedPeople' | Out-Null
    & $signtool.FullName sign /fd SHA256 /sha1 $cert.Thumbprint /tr http://timestamp.digicert.com /td SHA256 $msix | Out-Host
    if ($LASTEXITCODE -ne 0) { throw "signtool failed with exit code $LASTEXITCODE" }
    Write-Output "Signed $msix with development certificate $($cert.Thumbprint) (trusted for the current user only)."
} elseif ($SignPfx) {
    if (-not $signtool) { throw 'signtool.exe not found in _tools/sdk.' }
    & $signtool.FullName sign /fd SHA256 /f $SignPfx /p $SignPfxPassword /tr http://timestamp.digicert.com /td SHA256 $msix | Out-Host
    if ($LASTEXITCODE -ne 0) { throw "signtool failed with exit code $LASTEXITCODE" }
    Write-Output "Signed $msix with $SignPfx"
}
