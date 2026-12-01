<#
.SYNOPSIS
  Builds the one-click installer (ObsidianMM-Setup-<version>-<commit>-win-x64[-unsigned].exe) from the folder that
  package-release.ps1 published (the same Release build as the zip and the MSI), and adds its SHA-256 to SHA256SUMS.txt.

.DESCRIPTION
  Builds with Inno Setup 6.7.4, pinned (S07, RISK-008; DECISIONS D-020). With -InstallInnoSetup (CI) the official
  installer is downloaded from jrsoftware's GitHub release, accepted only if its SHA-256 matches the pinned value and
  Windows reports a valid signature from Pyrsys B.V. (the publisher jrsoftware.org names), and installed per-user into a
  private folder. Without it, an Inno Setup 6 already on this PC is used, and the build says it is not the pinned one. The installer is per-user and needs no administrator rights. It is signed only
  if package-release.ps1 signed the build (signing.json) with an owner-provided certificate, and the result is checked.
  Nothing is uploaded or published.
#>
[CmdletBinding()]
param(
    [string] $ReleaseDirectory = (Join-Path $PSScriptRoot '..\..\artifacts\release'),
    [string] $Commit = '',
    [switch] $InstallInnoSetup
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$root = Resolve-Path (Join-Path $PSScriptRoot '..\..')
$ReleaseDirectory = [IO.Path]::GetFullPath($ReleaseDirectory)
$publish = Join-Path $ReleaseDirectory 'publish\ObsidianMM'
if (-not (Test-Path (Join-Path $publish 'ObsidianMM.exe'))) { throw "Run package-release.ps1 first: $publish has no ObsidianMM.exe." }
if (-not $Commit) { $Commit = (& git -C $root rev-parse --short=12 HEAD).Trim() }

[xml] $props = Get-Content (Join-Path $root 'Directory.Build.props') -Raw
$group = $props.Project.PropertyGroup | Where-Object { $_.PSObject.Properties['InformationalVersion'] } | Select-Object -First 1
$version = $group.InformationalVersion
$numeric = $group.Version
if (-not $version -or -not $numeric) { throw 'Version and InformationalVersion must be set in Directory.Build.props.' }

function Find-Iscc {
    $candidates = @(
        (Join-Path ${env:ProgramFiles(x86)} 'Inno Setup 6\ISCC.exe'),
        (Join-Path $env:ProgramFiles 'Inno Setup 6\ISCC.exe'),
        (Join-Path $env:LOCALAPPDATA 'Programs\Inno Setup 6\ISCC.exe')
    )
    $found = $candidates | Where-Object { $_ -and (Test-Path $_) } | Select-Object -First 1
    if (-not $found) { $found = (Get-Command ISCC.exe -ErrorAction SilentlyContinue).Source }
    return $found
}

# Pinned Inno Setup (RISK-008). The hash was taken from the official release download on 2026-12-02; jrsoftware.org
# publishes signatures, not hashes, so the signature is checked as well. To move to another version, change all four.
$PinnedInnoVersion = '6.7.4'
$PinnedInnoSha256 = 'a549929319f9120716677c685535ca4671e4b937b5fdc87e2585f32d8eb30e8c'
$PinnedInnoUrl = 'https://github.com/jrsoftware/issrc/releases/download/is-6_7_4/innosetup-6.7.4.exe'
$PinnedInnoPublisher = 'Pyrsys B.V.'
$innoDir = Join-Path ([IO.Path]::GetTempPath()) "obsidianmm-innosetup-$PinnedInnoVersion"
$innoMarker = Join-Path $innoDir 'obsidianmm-pinned.json'

function Install-PinnedInnoSetup {
    $download = Join-Path ([IO.Path]::GetTempPath()) "innosetup-$PinnedInnoVersion-$([guid]::NewGuid().ToString('N')).exe"
    try {
        Write-Host "Downloading Inno Setup $PinnedInnoVersion from $PinnedInnoUrl"
        Invoke-WebRequest -Uri $PinnedInnoUrl -OutFile $download -UseBasicParsing
        $actual = (Get-FileHash $download -Algorithm SHA256).Hash.ToLowerInvariant()
        if ($actual -ne $PinnedInnoSha256) { throw "The Inno Setup download has SHA-256 $actual, expected $PinnedInnoSha256. Not installed." }
        $signature = Get-AuthenticodeSignature $download
        if ($signature.Status -ne 'Valid' -or $signature.SignerCertificate.Subject -notlike "*$PinnedInnoPublisher*") {
            throw "The Inno Setup download is not validly signed by $PinnedInnoPublisher ($($signature.Status); $($signature.SignerCertificate.Subject)). Not installed."
        }
        $log = Join-Path ([IO.Path]::GetTempPath()) "innosetup-$PinnedInnoVersion-install.log"
        $p = Start-Process $download -ArgumentList '/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART', '/SP-', '/CURRENTUSER', '/NOICONS',
            "/DIR=`"$innoDir`"", "/LOG=`"$log`"" -PassThru -Wait
        if ($p.ExitCode -ne 0) { throw "The Inno Setup $PinnedInnoVersion installer failed (exit $($p.ExitCode)); see $log." }
        if (-not (Test-Path (Join-Path $innoDir 'ISCC.exe'))) { throw "Inno Setup $PinnedInnoVersion installed no ISCC.exe in $innoDir; see $log." }
        [ordered]@{ version = $PinnedInnoVersion; installerSha256 = $actual } | ConvertTo-Json | Set-Content -Path $innoMarker -Encoding utf8
        Write-Host "Installed Inno Setup $PinnedInnoVersion (SHA-256 $actual, signed by $PinnedInnoPublisher) into $innoDir"
    }
    finally {
        Remove-Item $download -Force -ErrorAction SilentlyContinue
    }
}

function Get-PinnedIscc {
    $iscc = Join-Path $innoDir 'ISCC.exe'
    if (-not (Test-Path $iscc) -or -not (Test-Path $innoMarker)) { return $null }
    $marker = Get-Content $innoMarker -Raw | ConvertFrom-Json
    if ($marker.version -ne $PinnedInnoVersion -or $marker.installerSha256 -ne $PinnedInnoSha256) { return $null }
    return $iscc
}

$pinned = $true
$iscc = Get-PinnedIscc
if (-not $iscc -and $InstallInnoSetup) {
    Install-PinnedInnoSetup
    $iscc = Get-PinnedIscc
}
if (-not $iscc) {
    $pinned = $false
    $iscc = Find-Iscc
    if (-not $iscc) { throw "Inno Setup 6 (ISCC.exe) was not found. Run with -InstallInnoSetup to install the pinned $PinnedInnoVersion, or install it from https://jrsoftware.org/isdl.php." }
    Write-Warning "Using an Inno Setup that is not the pinned $PinnedInnoVersion. Release builds come from CI, which uses the pinned one."
}

# Which Inno Setup built this setup (S07, RISK-008): recorded next to the setup and checked by test-installer.ps1.
function Get-InnoVersion([string] $IsccPath) {
    $dir = (Split-Path $IsccPath -Parent).TrimEnd('\')
    foreach ($hive in 'HKCU:', 'HKLM:', 'HKLM:\Software\WOW6432Node') {
        $key = "$hive\Software\Microsoft\Windows\CurrentVersion\Uninstall\Inno Setup 6_is1"
        $entry = Get-ItemProperty $key -ErrorAction SilentlyContinue
        if ($entry -and $entry.PSObject.Properties['InstallLocation'] -and "$($entry.InstallLocation)".TrimEnd('\') -eq $dir) { return "$($entry.DisplayVersion)" }
    }
    return "$((Get-Item $IsccPath).VersionInfo.FileVersion)"
}
$innoVersion = Get-InnoVersion $iscc
if ($pinned -and $innoVersion -ne $PinnedInnoVersion) { throw "The pinned Inno Setup folder reports version '$innoVersion', expected $PinnedInnoVersion." }
$innoRecord = [ordered]@{ iscc = $iscc; version = $innoVersion; pinned = $pinned; installerSha256 = $(if ($pinned) { $PinnedInnoSha256 } else { $null }) }
$innoRecord | ConvertTo-Json | Set-Content -Path (Join-Path $ReleaseDirectory 'inno-setup.json') -Encoding utf8
Write-Host "Using $iscc (Inno Setup $($innoRecord.version); pinned: $($innoRecord.pinned))"

. (Join-Path $PSScriptRoot 'signing.ps1')
$signingInfo = Get-Content (Join-Path $ReleaseDirectory 'signing.json') -Raw | ConvertFrom-Json
$icon = Join-Path $root 'src\ObsidianMM.Desktop\Assets\ObsidianMM.ico'
$isccArgs = @('/Qp', "/DSourceDir=$publish", "/DOutputDir=$ReleaseDirectory", "/DAppVersion=$version", "/DNumericVersion=$numeric",
    "/DCommit=$Commit", "/DIconFile=$icon", "/DSignedSuffix=$($signingInfo.suffix)")
$signing = $null
if ($signingInfo.signed) {
    $signing = Get-SigningConfig
    if (-not $signing) { throw 'The build was signed, but no signing certificate is configured for the installer.' }
    $isccArgs += @('/DUseSignTool', "/Sobsidianmm=$(Get-InnoSignCommand $signing)")
}

try {
    & $iscc @isccArgs (Join-Path $root 'installer\ObsidianMM.iss')
    if ($LASTEXITCODE -ne 0) { throw "ISCC failed with exit code $LASTEXITCODE." }
}
finally {
    Remove-SigningCertificate $signing
}

$setup = Join-Path $ReleaseDirectory "ObsidianMM-Setup-$version-$Commit-win-x64$($signingInfo.suffix).exe"
if (-not (Test-Path $setup)) { throw "The installer was not produced at $setup." }
if ($signingInfo.signed) { Assert-ReleaseSigned @($setup) }
$line = "{0}  {1}" -f (Get-FileHash $setup -Algorithm SHA256).Hash.ToLowerInvariant(), (Split-Path $setup -Leaf)
$sums = Join-Path $ReleaseDirectory 'SHA256SUMS.txt'
$existing = @(if (Test-Path $sums) { Get-Content $sums | Where-Object { $_ -notlike "*  $(Split-Path $setup -Leaf)" } })
@($existing) + $line | Set-Content -Path $sums -Encoding utf8
Write-Host ("Installer: {0} ({1:N1} MB)" -f (Split-Path $setup -Leaf), ((Get-Item $setup).Length / 1MB))
Write-Host "SHA256 $line"
