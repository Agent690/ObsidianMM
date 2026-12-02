<#
.SYNOPSIS
  Builds an ObsidianMM release candidate: a self-contained win-x64 folder in a zip, with SHA-256 checksums,
  an SBOM, third-party notices and a per-file hash manifest.

.DESCRIPTION
  Restores in locked mode (the lock files decide every package version), publishes the desktop app self-contained for
  win-x64, adds LICENSE, NOTICE.md, THIRD-PARTY-NOTICES.md and README-FIRST.txt, and writes:
    ObsidianMM-<version>-<commit>-win-x64[-unsigned].zip   ("-unsigned" unless signing.ps1 verified a valid signature)
    ObsidianMM.sbom.cdx.json
    SHA256SUMS.txt
  It never signs, uploads or publishes anything. Publishing a release is the owner's decision (docs/RELEASE.md).
#>
[CmdletBinding()]
param(
    [string] $OutputDirectory = (Join-Path $PSScriptRoot '..\..\artifacts\release'),
    [string] $Commit = ''
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$root = Resolve-Path (Join-Path $PSScriptRoot '..\..')
if (-not $Commit) { $Commit = (& git -C $root rev-parse --short=12 HEAD).Trim() }
[xml] $props = Get-Content (Join-Path $root 'Directory.Build.props') -Raw
$version = $props.Project.PropertyGroup.InformationalVersion | Where-Object { $_ } | Select-Object -First 1
if (-not $version) { throw 'InformationalVersion not found in Directory.Build.props.' }

$OutputDirectory = [IO.Path]::GetFullPath($OutputDirectory)
$publish = Join-Path $OutputDirectory 'publish\ObsidianMM'
if (Test-Path $publish) { Remove-Item $publish -Recurse -Force }
New-Item -ItemType Directory -Force -Path $publish | Out-Null

Write-Host "Publishing ObsidianMM $version ($Commit), self-contained win-x64, locked restore."
& dotnet publish (Join-Path $root 'src\ObsidianMM.Desktop\ObsidianMM.Desktop.csproj') `
    --configuration Release --runtime win-x64 --self-contained true --output $publish `
    -p:RestoreLockedMode=true -p:SatelliteResourceLanguages=en -p:DebugType=none -p:DebugSymbols=false `
    -p:SourceRevisionId=$Commit
if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed with exit code $LASTEXITCODE." }

# Optional Authenticode signing of ObsidianMM's own binaries, only with an owner-provided certificate (signing.ps1).
. (Join-Path $PSScriptRoot 'signing.ps1')
$signing = Get-SigningConfig
$signed = $false
if ($signing) {
    try {
        $own = @(Get-ChildItem $publish -File | Where-Object { $_.Name -eq 'ObsidianMM.exe' -or $_.Name -like 'ObsidianMM*.dll' } | ForEach-Object FullName)
        Invoke-Sign $signing $own
        Assert-ReleaseSigned $own
        $signed = $true
        Write-Host "Signed $($own.Count) ObsidianMM binaries with certificate $($signing.Thumbprint)."
    }
    finally {
        Remove-SigningCertificate $signing
    }
}
else {
    Write-Host 'No signing certificate configured: building UNSIGNED packages.'
}
$suffix = if ($signed) { '' } else { '-unsigned' }
@{ signed = $signed; suffix = $suffix } | ConvertTo-Json | Set-Content -Path (Join-Path $OutputDirectory 'signing.json') -Encoding utf8

& (Join-Path $PSScriptRoot 'release-inventory.ps1') -PublishDirectory $publish -OutputDirectory $OutputDirectory -Version $version -Commit $Commit

Copy-Item (Join-Path $root 'LICENSE') $publish
Copy-Item (Join-Path $root 'NOTICE.md') $publish
Copy-Item (Join-Path $OutputDirectory 'THIRD-PARTY-NOTICES.md') $publish
Copy-Item (Join-Path $OutputDirectory 'ObsidianMM.sbom.cdx.json') $publish

$signingText = if ($signed) {
    "This build is code-signed (Authenticode). Check the publisher in the file's Properties > Digital Signatures."
} else {
    'This build is NOT code-signed. Windows SmartScreen may warn that it comes from an unknown publisher.'
}
$signedLabel = if ($signed) { 'SIGNED' } else { 'UNSIGNED' }

@"
ObsidianMM $version (commit $Commit), Windows x64, PRE-ALPHA, $signedLabel

$signingText
Only run it if you got it from the ObsidianMM repository and its SHA-256 matches SHA256SUMS.txt:
    Get-FileHash .\ObsidianMM-*-win-x64*.zip -Algorithm SHA256      (or the ObsidianMM-Setup-*.exe / .msi)
FILES.sha256 inside this folder lists the hash of every file, so you can check nothing was changed after unpacking.

ObsidianMM never updates itself. New versions are downloaded by you, checked and unpacked by you.

Installing, either way (no administrator rights or .NET install needed; ObsidianMM never writes into its own folder):
  - Setup (recommended): run ObsidianMM-Setup-....exe. It installs for your Windows user into
    %LOCALAPPDATA%\Programs\ObsidianMM, adds a Start menu shortcut and an entry in Settings > Apps.
  - MSI (for managed setups): ObsidianMM-....msi installs the same files the same way, per user.
  - Zip (no installer): unpack it to a folder you own, for example %USERPROFILE%\Apps\ObsidianMM, and start ObsidianMM.exe.
    Don't unpack it into %LOCALAPPDATA%\Programs\ObsidianMM: that folder belongs to the setup and the MSI.
  Use one of the three. The setup and the MSI refuse to install over each other or over an unpacked copy. Every format
  uses the same data folder, so your library and backups carry over when you switch formats or versions.

Your data: %LOCALAPPDATA%\ObsidianMM (database, mod library, backups, save snapshots, logs and appearance settings).
Game folders change only after the verification check and your approval.

Removing ObsidianMM:
  1. In ObsidianMM, uninstall the mods you installed (My Mods), so your game folders are back to how they were.
  If you used the setup or the MSI: Settings > Apps > ObsidianMM > Uninstall does steps 2 and 3 for you and keeps
  your data folder.
  2. If you ticked 'Open "Mod Manager Download" links with ObsidianMM' on the Nexus Mods page, untick it first
     (that removes the nxm:// handler ObsidianMM added for your Windows user).
  3. Close ObsidianMM and delete its folder.
  4. Optional: delete %LOCALAPPDATA%\ObsidianMM to remove your library, backups and settings.
     Save snapshots and game-file backups are in there too; keep them if you may need them.

Licence: GPL-3.0-or-later (LICENSE). Third-party components: THIRD-PARTY-NOTICES.md and ObsidianMM.sbom.cdx.json.
Not affiliated with or endorsed by Nexus Mods or any game publisher.
"@ | Set-Content -Path (Join-Path $publish 'README-FIRST.txt') -Encoding utf8

# Per-file hashes inside the package (relative paths, sorted).
$manifest = Get-ChildItem $publish -Recurse -File | Sort-Object FullName | ForEach-Object {
    $rel = [IO.Path]::GetRelativePath($publish, $_.FullName)
    "{0}  {1}" -f (Get-FileHash $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant(), $rel
}
$manifest | Set-Content -Path (Join-Path $publish 'FILES.sha256') -Encoding utf8

$zipName = "ObsidianMM-$version-$Commit-win-x64$suffix.zip"
$zip = Join-Path $OutputDirectory $zipName
if (Test-Path $zip) { Remove-Item $zip -Force }
Compress-Archive -Path (Join-Path $publish '*') -DestinationPath $zip -CompressionLevel Optimal

$sums = foreach ($f in @($zip, (Join-Path $OutputDirectory 'ObsidianMM.sbom.cdx.json'))) {
    "{0}  {1}" -f (Get-FileHash $f -Algorithm SHA256).Hash.ToLowerInvariant(), (Split-Path $f -Leaf)
}
$sums | Set-Content -Path (Join-Path $OutputDirectory 'SHA256SUMS.txt') -Encoding utf8

$files = @(Get-ChildItem $publish -Recurse -File)
$size = ($files | Measure-Object Length -Sum).Sum
Write-Host ("Package: {0} ({1:N1} MB zipped; {2} files, {3:N1} MB unpacked)" -f $zipName, ((Get-Item $zip).Length / 1MB), $files.Count, ($size / 1MB))
$sums | ForEach-Object { Write-Host "SHA256 $_" }
