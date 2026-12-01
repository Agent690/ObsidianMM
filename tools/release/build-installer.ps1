<#
.SYNOPSIS
  Builds the one-click installer (ObsidianMM-Setup-<version>-<commit>-win-x64[-unsigned].exe) from the folder that
  package-release.ps1 published (the same Release build as the zip and the MSI), and adds its SHA-256 to SHA256SUMS.txt.

.DESCRIPTION
  Needs Inno Setup 6 (ISCC.exe). It is looked up in the usual install folders; with -InstallInnoSetup (CI only) it is
  installed with Chocolatey when missing. The installer is per-user and needs no administrator rights. It is signed only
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

$iscc = Find-Iscc
if (-not $iscc -and $InstallInnoSetup) {
    Write-Host 'Inno Setup not found; installing it with Chocolatey.'
    & choco install innosetup -y --no-progress
    if ($LASTEXITCODE -ne 0) { throw "Chocolatey could not install Inno Setup (exit $LASTEXITCODE)." }
    $iscc = Find-Iscc
}
if (-not $iscc) { throw 'Inno Setup 6 (ISCC.exe) was not found. Install it from https://jrsoftware.org/isdl.php or run with -InstallInnoSetup.' }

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
$innoRecord = [ordered]@{ iscc = $iscc; version = (Get-InnoVersion $iscc); pinned = $false; installerSha256 = $null }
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
