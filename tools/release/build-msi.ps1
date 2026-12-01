<#
.SYNOPSIS
  Builds the optional per-user MSI (ObsidianMM-<version>-<commit>-win-x64[-unsigned].msi) from the folder that
  package-release.ps1 published: the same Release build as the zip and the Inno Setup installer.

.DESCRIPTION
  Uses the WiX Toolset .NET tool, pinned to 5.0.2 (WiX v6 and later add an "Open Source Maintenance Fee" licence
  requirement; see DECISIONS D-010). With -InstallWix it is installed into a private tool folder when missing.
  Signs the MSI only if the build was signed (signing.json) with an owner-provided certificate, and checks the result.
  -OutputDirectory with -NoChecksums builds an extra copy for upgrade tests without touching the release files.
#>
[CmdletBinding()]
param(
    [string] $ReleaseDirectory = (Join-Path $PSScriptRoot '..\..\artifacts\release'),
    [string] $Commit = '',
    [string] $OutputDirectory = '',
    [switch] $NoChecksums,
    [switch] $InstallWix
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$WixVersion = '5.0.2'

$root = Resolve-Path (Join-Path $PSScriptRoot '..\..')
$ReleaseDirectory = [IO.Path]::GetFullPath($ReleaseDirectory)
if (-not $OutputDirectory) { $OutputDirectory = $ReleaseDirectory }
$OutputDirectory = [IO.Path]::GetFullPath($OutputDirectory)
New-Item -ItemType Directory -Force -Path $OutputDirectory | Out-Null
$publish = Join-Path $ReleaseDirectory 'publish\ObsidianMM'
if (-not (Test-Path (Join-Path $publish 'ObsidianMM.exe'))) { throw "Run package-release.ps1 first: $publish has no ObsidianMM.exe." }
if (-not $Commit) { $Commit = (& git -C $root rev-parse --short=12 HEAD).Trim() }

[xml] $props = Get-Content (Join-Path $root 'Directory.Build.props') -Raw
$group = $props.Project.PropertyGroup | Where-Object { $_.PSObject.Properties['InformationalVersion'] } | Select-Object -First 1
$version = $group.InformationalVersion
$numeric = $group.Version

# WiX tool, pinned.
$toolDir = Join-Path ([IO.Path]::GetTempPath()) "obsidianmm-wix-$WixVersion"
$wix = Join-Path $toolDir 'wix.exe'
if (-not (Test-Path $wix)) {
    if (-not $InstallWix) { throw "WiX $WixVersion not found in $toolDir. Run with -InstallWix (CI) or install it: dotnet tool install wix --version $WixVersion --tool-path `"$toolDir`"" }
    & dotnet tool install wix --version $WixVersion --tool-path $toolDir
    if ($LASTEXITCODE -ne 0) { throw "Installing WiX $WixVersion failed ($LASTEXITCODE)." }
}
$reported = (& $wix --version | Select-Object -First 1)
if ($reported -notlike "$WixVersion*") { throw "Expected WiX $WixVersion, found '$reported'." }
Write-Host "Using WiX $reported"

. (Join-Path $PSScriptRoot 'signing.ps1')
$signingInfo = Get-Content (Join-Path $ReleaseDirectory 'signing.json') -Raw | ConvertFrom-Json
$msi = Join-Path $OutputDirectory "ObsidianMM-$version-$Commit-win-x64$($signingInfo.suffix).msi"
if (Test-Path $msi) { Remove-Item $msi -Force }

& $wix build (Join-Path $root 'installer\msi\ObsidianMM.wxs') -arch x64 `
    -d "Version=$numeric" -d "InformationalVersion=$version" -d "Commit=$Commit" `
    -d "SourceDir=$publish" -d "IconFile=$(Join-Path $root 'src\ObsidianMM.Desktop\Assets\ObsidianMM.ico')" `
    -o $msi
if ($LASTEXITCODE -ne 0) { throw "wix build failed with exit code $LASTEXITCODE." }
if (-not (Test-Path $msi)) { throw "The MSI was not produced at $msi." }

if ($signingInfo.signed) {
    $signing = Get-SigningConfig
    try {
        Invoke-Sign $signing @($msi)
        Assert-ReleaseSigned @($msi)
    }
    finally {
        Remove-SigningCertificate $signing
    }
}

Write-Host ("MSI: {0} ({1:N1} MB)" -f (Split-Path $msi -Leaf), ((Get-Item $msi).Length / 1MB))
if (-not $NoChecksums) {
    $line = "{0}  {1}" -f (Get-FileHash $msi -Algorithm SHA256).Hash.ToLowerInvariant(), (Split-Path $msi -Leaf)
    $sums = Join-Path $ReleaseDirectory 'SHA256SUMS.txt'
    $existing = @(if (Test-Path $sums) { Get-Content $sums | Where-Object { $_ -notlike "*  $(Split-Path $msi -Leaf)" } })
    @($existing) + $line | Set-Content -Path $sums -Encoding utf8
    Write-Host "SHA256 $line"
}
