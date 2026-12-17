<#
.SYNOPSIS
  Builds the SBOM (CycloneDX 1.5 JSON) and THIRD-PARTY-NOTICES.md for a published ObsidianMM folder.

.DESCRIPTION
  The inventory is read from the published ObsidianMM.deps.json, which lists exactly what ships: NuGet packages, the .NET
  runtime packs (self-contained build) and ObsidianMM's own projects. Package licenses come from each package's .nuspec in
  the local NuGet folder. A shipped component whose license is missing or not on the allow-list stops the script, unless it
  has a reviewed entry in tools/release/license-review.json. Nothing is downloaded.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)] [string] $PublishDirectory,
    [Parameter(Mandatory)] [string] $OutputDirectory,
    [Parameter(Mandatory)] [string] $Version,
    [Parameter(Mandatory)] [string] $Commit
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

# Licenses that may be shipped inside a GPL-3.0-or-later program.
# 'blessing' is the SPDX id for SQLite's public-domain dedication (https://sqlite.org/copyright.html).
$allowed = @('MIT', 'Apache-2.0', 'BSD-2-Clause', 'BSD-3-Clause', 'Zlib', 'ISC', '0BSD', 'Unlicense', 'blessing', 'GPL-3.0-or-later')

$depsFile = Join-Path $PublishDirectory 'ObsidianMM.deps.json'
if (-not (Test-Path $depsFile)) { throw "ObsidianMM.deps.json not found in $PublishDirectory." }
$deps = Get-Content $depsFile -Raw | ConvertFrom-Json

$reviewFile = Join-Path $PSScriptRoot 'license-review.json'
$review = @{}
if (Test-Path $reviewFile) {
    (Get-Content $reviewFile -Raw | ConvertFrom-Json).PSObject.Properties | ForEach-Object { $review[$_.Name] = $_.Value }
}

$nugetRoot = $env:NUGET_PACKAGES
if (-not $nugetRoot) {
    $line = (& dotnet nuget locals global-packages --list) | Select-Object -First 1
    $nugetRoot = ($line -replace '^global-packages:\s*', '').Trim()
}

function Get-NuspecLicense([string] $id, [string] $version) {
    $folder = Join-Path (Join-Path $nugetRoot $id.ToLowerInvariant()) $version.ToLowerInvariant()
    $nuspec = Get-ChildItem -Path $folder -Filter *.nuspec -ErrorAction SilentlyContinue | Select-Object -First 1
    if (-not $nuspec) { return @{ Expression = $null; Url = $null; Project = $null; Authors = $null } }
    [xml] $xml = Get-Content $nuspec.FullName -Raw
    $meta = $xml.package.metadata
    $expr = $null
    $licenseNode = $meta.SelectSingleNode("*[local-name()='license']")
    if ($licenseNode -and $licenseNode.GetAttribute('type') -eq 'expression') { $expr = $licenseNode.InnerText.Trim() }
    $url = $meta.SelectSingleNode("*[local-name()='licenseUrl']")
    $project = $meta.SelectSingleNode("*[local-name()='projectUrl']")
    $authors = $meta.SelectSingleNode("*[local-name()='authors']")
    return @{
        Expression = $expr
        Url        = if ($url) { $url.InnerText.Trim() } else { $null }
        Project    = if ($project) { $project.InnerText.Trim() } else { $null }
        Authors    = if ($authors) { $authors.InnerText.Trim() } else { $null }
    }
}

function Test-Allowed([string] $expression) {
    if (-not $expression) { return $false }
    # Every license in an "A OR B" / "A AND B" expression must be allowed (conservative for AND, safe for OR).
    $parts = $expression -split '\s+(?:OR|AND)\s+' | ForEach-Object { $_.Trim('(', ')', ' ') }
    return -not ($parts | Where-Object { $allowed -notcontains $_ })
}

$components = New-Object System.Collections.Generic.List[object]
$problems = New-Object System.Collections.Generic.List[string]

foreach ($property in $deps.libraries.PSObject.Properties) {
    $name, $version = $property.Name -split '/', 2
    $library = $property.Value
    if ($name -eq 'ObsidianMM') { continue }

    $entry = [ordered]@{ Name = $name; Version = $version; Type = $library.type; License = $null; Source = $null; Url = $null; Authors = $null; Sha512 = $null }
    switch ($library.type) {
        'project' {
            $entry.License = 'GPL-3.0-or-later'
            $entry.Source = 'ObsidianMM project'
        }
        'runtimepack' {
            # Microsoft.NETCore.App and Microsoft.WindowsDesktop.App runtime packs (dotnet/runtime, dotnet/wpf, dotnet/winforms).
            $entry.License = 'MIT'
            $entry.Source = '.NET runtime pack (MIT, https://github.com/dotnet)'
            $entry.Url = 'https://github.com/dotnet/runtime'
            $entry.Authors = 'Microsoft'
        }
        default {
            $nuspec = Get-NuspecLicense $name $version
            $entry.Url = $nuspec.Project
            $entry.Authors = $nuspec.Authors
            if ($library.PSObject.Properties['sha512'] -and $library.sha512) {
                $entry.Sha512 = ([Convert]::FromBase64String(($library.sha512 -replace '^sha512-', '')) | ForEach-Object { $_.ToString('x2') }) -join ''
            }
            if ($nuspec.Expression) {
                $entry.License = $nuspec.Expression
                $entry.Source = 'nuspec license expression'
            }
            if ($review.ContainsKey($name)) {
                $entry.License = $review[$name].license
                $entry.Source = 'reviewed: ' + $review[$name].note
            }
            if (-not $entry.License) {
                $problems.Add("$name $version has no license expression (licenseUrl: $($nuspec.Url)). Review it and add it to tools/release/license-review.json.")
            }
        }
    }

    if ($entry.License -and -not (Test-Allowed $entry.License)) {
        $problems.Add("$name $version is licensed '$($entry.License)', which is not on the allow-list for shipping.")
    }

    $components.Add([pscustomobject] $entry)
}

New-Item -ItemType Directory -Force -Path $OutputDirectory | Out-Null

# CycloneDX 1.5 JSON.
$bom = [ordered]@{
    bomFormat    = 'CycloneDX'
    specVersion  = '1.5'
    serialNumber = 'urn:uuid:' + [guid]::NewGuid().ToString()
    version      = 1
    metadata     = [ordered]@{
        timestamp = (Get-Date).ToUniversalTime().ToString('yyyy-MM-ddTHH:mm:ssZ')
        tools     = @([ordered]@{ vendor = 'ObsidianMM'; name = 'tools/release/release-inventory.ps1'; version = '1' })
        component = [ordered]@{
            type     = 'application'
            name     = 'ObsidianMM'
            version  = $Version
            licenses = @(@{ expression = 'GPL-3.0-or-later' })
            properties = @(@{ name = 'git:commit'; value = $Commit }, @{ name = 'build:target'; value = 'win-x64 self-contained' })
        }
    }
    components   = @($components | Sort-Object Name | ForEach-Object {
        $c = [ordered]@{
            type    = if ($_.Type -eq 'project') { 'application' } else { 'library' }
            name    = $_.Name
            version = $_.Version
        }
        if ($_.Type -eq 'package') { $c.purl = "pkg:nuget/$($_.Name)@$($_.Version)" }
        if ($_.License) { $c.licenses = @(@{ expression = $_.License }) }
        if ($_.Sha512) { $c.hashes = @(@{ alg = 'SHA-512'; content = $_.Sha512 }) }
        if ($_.Url) { $c.externalReferences = @(@{ type = 'website'; url = $_.Url }) }
        $c
    })
}
$bomPath = Join-Path $OutputDirectory 'ObsidianMM.sbom.cdx.json'
$bom | ConvertTo-Json -Depth 10 | Set-Content -Path $bomPath -Encoding utf8

# Human-readable notices.
$lines = @(
    '# Third-party notices',
    '',
    "ObsidianMM $Version (commit $Commit) is licensed under GPL-3.0-or-later (see LICENSE). It ships the components below,",
    'each under its own license. This list is generated from the published ObsidianMM.deps.json by tools/release/release-inventory.ps1.',
    'SQLite itself is in the public domain; SQLitePCLRaw and the SQLite package (SourceGear) package it. The .NET runtime and Windows Desktop runtime are MIT-licensed.',
    '',
    '| Component | Version | License | Source of the license | Project |',
    '|---|---|---|---|---|'
)
foreach ($c in ($components | Where-Object Type -ne 'project' | Sort-Object Name)) {
    $lines += "| $($c.Name) | $($c.Version) | $($c.License) | $($c.Source) | $($c.Url) |"
}
$lines += ''
$lines += 'Full license texts: MIT and Apache-2.0 texts are reproduced in the linked projects; the GPL-3.0 text is in LICENSE.'
$noticesPath = Join-Path $OutputDirectory 'THIRD-PARTY-NOTICES.md'
$lines | Set-Content -Path $noticesPath -Encoding utf8

$shipped = @($components | Where-Object Type -ne 'project')
Write-Host ("Inventory: {0} third-party component(s), {1} ObsidianMM project(s)." -f $shipped.Count, @($components | Where-Object Type -eq 'project').Count)
foreach ($c in ($shipped | Sort-Object Name)) { Write-Host ("  {0} {1} -> {2} ({3})" -f $c.Name, $c.Version, $c.License, $c.Source) }

if ($problems.Count -gt 0) {
    foreach ($p in $problems) { Write-Host "::error::$p" }
    throw "License review failed for $($problems.Count) component(s)."
}
