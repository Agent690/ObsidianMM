<#
.SYNOPSIS
  Writes release-manifest.json: every distributable with its SHA-256, size and the signature state Windows reports,
  and checks that SHA256SUMS.txt agrees with the files. Run after the zip, the setup and (optionally) the MSI are built.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)] [string] $ReleaseDirectory,
    [string] $Commit = ''
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
. (Join-Path $PSScriptRoot 'signing.ps1')

$root = Resolve-Path (Join-Path $PSScriptRoot '..\..')
if (-not $Commit) { $Commit = (& git -C $root rev-parse --short=12 HEAD).Trim() }
[xml] $props = Get-Content (Join-Path $root 'Directory.Build.props') -Raw
$group = $props.Project.PropertyGroup | Where-Object { $_.PSObject.Properties['InformationalVersion'] } | Select-Object -First 1
$signing = Get-Content (Join-Path $ReleaseDirectory 'signing.json') -Raw | ConvertFrom-Json

$sums = @{}
foreach ($line in Get-Content (Join-Path $ReleaseDirectory 'SHA256SUMS.txt')) {
    $hash, $name = $line -split '  ', 2
    $sums[$name] = $hash
}

$kinds = [ordered]@{
    'ObsidianMM-Setup-*-win-x64*.exe' = 'installer (Inno Setup, recommended)'
    'ObsidianMM-*-win-x64*.msi'       = 'installer (MSI, optional)'
    'ObsidianMM-*-win-x64*.zip'       = 'portable zip'
    'ObsidianMM.sbom.cdx.json'        = 'SBOM (CycloneDX 1.5)'
}
$artifacts = foreach ($pattern in $kinds.Keys) {
    foreach ($file in Get-ChildItem $ReleaseDirectory -Filter $pattern -File) {
        $hash = (Get-FileHash $file.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
        if ($sums[$file.Name] -ne $hash) { throw "SHA256SUMS.txt does not match $($file.Name)." }
        $state = if ($file.Extension -in '.exe', '.msi') { (Get-SignatureState $file.FullName).State } else { 'n/a' }
        if ($signing.signed -and $state -ne 'signed' -and $state -ne 'n/a') { throw "$($file.Name) is '$state' in a signed build." }
        if (-not $signing.signed -and $state -notin 'unsigned', 'n/a') { throw "$($file.Name) is '$state' in an unsigned build." }
        [ordered]@{ file = $file.Name; kind = $kinds[$pattern]; sha256 = $hash; bytes = $file.Length; signature = $state }
    }
}
foreach ($name in $sums.Keys) {
    if (-not ($artifacts | Where-Object { $_.file -eq $name })) { throw "SHA256SUMS.txt lists $name, which is not in the release folder." }
}

$manifest = [ordered]@{
    product   = 'ObsidianMM'
    version   = $group.InformationalVersion
    commit    = $Commit
    signed    = [bool] $signing.signed
    note      = if ($signing.signed) { 'Authenticode signatures verified as Valid by Windows.' } else { 'UNSIGNED build: no artifact carries a signature. Verify downloads with SHA256SUMS.txt.' }
    artifacts = @($artifacts)
}
$manifest | ConvertTo-Json -Depth 5 | Set-Content (Join-Path $ReleaseDirectory 'release-manifest.json') -Encoding utf8
foreach ($a in $artifacts) { Write-Host ("ARTIFACT {0}  {1}  {2:N1} MB  {3}" -f $a.file, $a.sha256, ($a.bytes / 1MB), $a.signature) }
