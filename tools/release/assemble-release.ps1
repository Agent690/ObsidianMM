<#
.SYNOPSIS
  Assembles the final release folder from packages that CI has already built and tested:

    ObsidianMM/
    |-- ObsidianMM-Setup-x64.exe      setup (Inno Setup, recommended)
    |-- ObsidianMM-Setup-x64.msi      per-user MSI (optional)
    |-- ObsidianMM-x64.zip            portable zip
    |-- SHA256SUMS.txt                SHA-256 of the three packages and the SBOM
    |-- ObsidianMM.sbom.cdx.json      CycloneDX 1.5 SBOM
    |-- README.txt                    version, commit, signature state, how to install, verify and remove
    |-- LICENSE                       GPL-3.0-or-later
    `-- THIRD-PARTY-NOTICES.md

.DESCRIPTION
  Nothing is rebuilt: every package is a byte-for-byte copy of the tested one, checked by SHA-256. The plain names carry
  no version and no "-unsigned"; README.txt states both, generated from signing.json, so an unsigned build is never
  presented as signed (DECISIONS D-012). The folder must contain exactly the files above, or the script fails.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)] [string] $ReleaseDirectory,
    [Parameter(Mandatory)] [string] $OutputDirectory,
    [string] $Commit = ''
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
. (Join-Path $PSScriptRoot 'signing.ps1')

$root = Resolve-Path (Join-Path $PSScriptRoot '..\..')
if (-not $Commit) { $Commit = (& git -C $root rev-parse --short=12 HEAD).Trim() }
[xml] $props = Get-Content (Join-Path $root 'Directory.Build.props') -Raw
$version = $props.Project.PropertyGroup.InformationalVersion | Where-Object { $_ } | Select-Object -First 1
$signing = Get-Content (Join-Path $ReleaseDirectory 'signing.json') -Raw | ConvertFrom-Json

function Find-One([string] $pattern) {
    $found = @(Get-ChildItem $ReleaseDirectory -Filter $pattern -File)
    if ($found.Count -ne 1) { throw "Expected exactly one '$pattern' in $ReleaseDirectory, found $($found.Count)." }
    $found[0]
}

$sources = [ordered]@{
    'ObsidianMM-Setup-x64.exe'    = Find-One 'ObsidianMM-Setup-*-win-x64*.exe'
    'ObsidianMM-Setup-x64.msi'    = Find-One 'ObsidianMM-*-win-x64*.msi'
    'ObsidianMM-x64.zip'          = Find-One 'ObsidianMM-*-win-x64*.zip'
    'ObsidianMM.sbom.cdx.json'    = Get-Item (Join-Path $ReleaseDirectory 'ObsidianMM.sbom.cdx.json')
    'THIRD-PARTY-NOTICES.md'      = Get-Item (Join-Path $ReleaseDirectory 'THIRD-PARTY-NOTICES.md')
    'LICENSE'                     = Get-Item (Join-Path $root 'LICENSE')
}

# The tested packages must still match the checksums CI recorded for them.
$tested = @{}
foreach ($line in Get-Content (Join-Path $ReleaseDirectory 'SHA256SUMS.txt')) { $h, $n = $line -split '  ', 2; $tested[$n] = $h }

$final = Join-Path ([IO.Path]::GetFullPath($OutputDirectory)) 'ObsidianMM'
if (Test-Path $final) { Remove-Item $final -Recurse -Force }
New-Item -ItemType Directory -Path $final | Out-Null

$hashes = [ordered]@{}
foreach ($name in $sources.Keys) {
    $src = $sources[$name]
    $hash = (Get-FileHash $src.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
    if ($tested.ContainsKey($src.Name) -and $tested[$src.Name] -ne $hash) { throw "$($src.Name) no longer matches the tested checksum." }
    Copy-Item $src.FullName (Join-Path $final $name)
    if ((Get-FileHash (Join-Path $final $name) -Algorithm SHA256).Hash.ToLowerInvariant() -ne $hash) { throw "Copy of $name differs from its source." }
    $hashes[$name] = $hash
}

foreach ($name in 'ObsidianMM-Setup-x64.exe', 'ObsidianMM-Setup-x64.msi') {
    $state = (Get-SignatureState (Join-Path $final $name)).State
    if ($signing.signed -and $state -ne 'signed') { throw "$name is '$state' in a signed build." }
    if (-not $signing.signed -and $state -ne 'unsigned') { throw "$name is '$state' in an unsigned build." }
}

$checksumNames = 'ObsidianMM-Setup-x64.exe', 'ObsidianMM-Setup-x64.msi', 'ObsidianMM-x64.zip', 'ObsidianMM.sbom.cdx.json'
$checksumNames | ForEach-Object { "{0}  {1}" -f $hashes[$_], $_ } | Set-Content (Join-Path $final 'SHA256SUMS.txt') -Encoding utf8

$signatureText = if ($signing.signed) {
    "SIGNED. The setup, the MSI and ObsidianMM's own program files carry an Authenticode signature with a timestamp.`r`nCheck: right-click the file > Properties > Digital Signatures."
} else {
    "UNSIGNED. These files are not code-signed. Windows SmartScreen will warn when you open them:`r`nchoose More info > Run anyway only if the SHA-256 below matches SHA256SUMS.txt."
}
@"
ObsidianMM $version  (build $Commit, Windows x64)
================================================================

Signature: $signatureText

WHICH FILE TO USE (use only one at a time)
  ObsidianMM-Setup-x64.exe   Recommended. Installs for your Windows user, with no administrator prompt, into
                             %LOCALAPPDATA%\Programs\ObsidianMM, with a Start menu entry. Run it again to repair or
                             update. Remove it from Settings > Apps.
  ObsidianMM-Setup-x64.msi   The same install as a Windows Installer package, for managed deployment:
                             msiexec /i ObsidianMM-Setup-x64.msi /qn      (repair: /fa, remove: /x)
  ObsidianMM-x64.zip         Portable. Unpack it to a folder you own, for example %USERPROFILE%\Apps\ObsidianMM, and
                             run ObsidianMM.exe. Remove it by deleting that folder.

  The setup and the MSI refuse to install over each other or over an unpacked copy in their folder: uninstall the
  other one first. Nothing is lost by doing that.

YOUR DATA
  Settings, the mod library and backups live in %LOCALAPPDATA%\ObsidianMM. No package ever deletes this folder,
  including on uninstall, because it holds backups you may still need. Delete it yourself when you no longer want it.
  ObsidianMM changes game folders only after its verification check and your approval.

CHECK A DOWNLOAD (PowerShell)
  Get-FileHash .\ObsidianMM-Setup-x64.exe -Algorithm SHA256
  Compare the result with SHA256SUMS.txt:
$(($checksumNames | ForEach-Object { "    {0}  {1}" -f $hashes[$_], $_ }) -join "`r`n")

ALSO IN THIS FOLDER
  ObsidianMM.sbom.cdx.json   Every component that ships, with versions and licences (CycloneDX 1.5).
  THIRD-PARTY-NOTICES.md     Licences of the components ObsidianMM includes.
  LICENSE                    ObsidianMM is free software under GPL-3.0-or-later.

This is pre-release software. Not affiliated with or endorsed by Nexus Mods or any game publisher.
"@ | Set-Content (Join-Path $final 'README.txt') -Encoding utf8

$expected = @('LICENSE', 'ObsidianMM-Setup-x64.exe', 'ObsidianMM-Setup-x64.msi', 'ObsidianMM-x64.zip', 'ObsidianMM.sbom.cdx.json',
    'README.txt', 'SHA256SUMS.txt', 'THIRD-PARTY-NOTICES.md') | Sort-Object
$actual = @(Get-ChildItem $final -Force | ForEach-Object Name | Sort-Object)
if (Compare-Object $expected $actual) { throw "Release folder contents differ from the agreed layout: $($actual -join ', ')" }

Write-Host "PASS final release folder $final has exactly the 8 agreed files; packages are byte-identical to the tested ones"
Get-ChildItem $final | ForEach-Object { Write-Host ("FINAL {0,-28} {1,10:N1} KB" -f $_.Name, ($_.Length / 1KB)) }
