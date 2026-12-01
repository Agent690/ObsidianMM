<#
.SYNOPSIS
  Shared checks for the packaging tests (dot-source this file): exe identity and icon, signature state, user data.
#>

Set-StrictMode -Version Latest

if (-not ('ObsidianMM.PackageChecks.Native' -as [type])) {
    Add-Type -Namespace ObsidianMM.PackageChecks -Name Native -MemberDefinition @'
[DllImport("shell32.dll", CharSet = CharSet.Unicode)]
public static extern uint ExtractIconEx(string file, int index, IntPtr[] large, IntPtr[] small, uint count);
'@
}

function Get-ExpectedVersion {
    [xml] $props = Get-Content (Join-Path $PSScriptRoot '..\..\Directory.Build.props') -Raw
    $group = $props.Project.PropertyGroup | Where-Object { $_.PSObject.Properties['InformationalVersion'] } | Select-Object -First 1
    return [pscustomobject]@{ Informational = $group.InformationalVersion; Numeric = $group.Version }
}

<#
  The exe carries the ObsidianMM icon and the version details from Directory.Build.props, and its signature state
  matches what the build says (signing.json). An unsigned build must not carry any signature.
#>
function Assert-ExeIdentity([string] $Exe, [string] $ReleaseDirectory) {
    $expected = Get-ExpectedVersion
    $info = (Get-Item $Exe).VersionInfo
    $problems = @()
    if ($info.ProductName -ne 'ObsidianMM') { $problems += "ProductName '$($info.ProductName)'" }
    if ($info.CompanyName -ne 'ObsidianMM contributors') { $problems += "CompanyName '$($info.CompanyName)'" }
    if ($info.FileDescription -ne 'ObsidianMM') { $problems += "FileDescription '$($info.FileDescription)'" }
    if (-not $info.ProductVersion.StartsWith($expected.Informational)) { $problems += "ProductVersion '$($info.ProductVersion)'" }
    if ($info.FileVersion -ne "$($expected.Numeric).0") { $problems += "FileVersion '$($info.FileVersion)'" }
    if ($info.LegalCopyright -notlike '*GPL-3.0-or-later*') { $problems += "LegalCopyright '$($info.LegalCopyright)'" }
    if ($problems) { throw "Exe version details are wrong: $($problems -join '; ')" }

    $icons = [ObsidianMM.PackageChecks.Native]::ExtractIconEx($Exe, -1, $null, $null, 0)
    if ($icons -lt 1) { throw 'ObsidianMM.exe has no embedded icon.' }

    $signing = Get-Content (Join-Path $ReleaseDirectory 'signing.json') -Raw | ConvertFrom-Json
    $status = (Get-AuthenticodeSignature $Exe).Status
    if ($signing.signed -and $status -ne 'Valid') { throw "The build says signed, but the exe's signature is '$status'." }
    if (-not $signing.signed -and $status -ne 'NotSigned') { throw "The build says unsigned, but the exe's signature is '$status'." }
    Write-Host "PASS exe identity: ObsidianMM $($info.ProductVersion), file $($info.FileVersion), $icons icon(s), signature: $status"
}

<# A file that stands in for the user's library, backups and settings: it must survive every install action. #>
function New-UserDataSentinel {
    $dir = Join-Path $env:LOCALAPPDATA 'ObsidianMM\Library\test-sentinel'
    New-Item -ItemType Directory -Force -Path $dir | Out-Null
    $file = Join-Path $dir 'keep-me.txt'
    Set-Content -Path $file -Value ('user data ' + [guid]::NewGuid()) -Encoding utf8
    return [pscustomobject]@{ Path = $file; Hash = (Get-FileHash $file -Algorithm SHA256).Hash }
}

function Assert-UserDataKept([object] $Sentinel, [string] $After) {
    if (-not (Test-Path $Sentinel.Path) -or (Get-FileHash $Sentinel.Path -Algorithm SHA256).Hash -ne $Sentinel.Hash) {
        throw "User data was changed or removed by: $After"
    }
    Write-Host "PASS user data kept after: $After"
}

function Test-InstalledFiles([string] $InstallDir) {
    $count = 0
    foreach ($line in Get-Content (Join-Path $InstallDir 'FILES.sha256')) {
        $hash, $rel = $line -split '  ', 2
        $file = Join-Path $InstallDir $rel
        if (-not (Test-Path $file) -or (Get-FileHash $file -Algorithm SHA256).Hash.ToLowerInvariant() -ne $hash) { throw "Installed file missing or different: $rel" }
        $count++
    }
    return $count
}
