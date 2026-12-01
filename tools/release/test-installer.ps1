<#
.SYNOPSIS
  Install, repair, upgrade, conflict and uninstall test for the ObsidianMM setup (CI, or a throwaway Windows VM).

.DESCRIPTION
  1. The setup matches SHA256SUMS.txt, carries the ObsidianMM icon and version details, and installs silently for the
     current user without administrator rights.
  2. Installed files match FILES.sha256; the exe identity is right; shortcuts point at it; a per-user Apps entry and
     the "inno" install marker exist; nothing machine-wide.
  3. The installed app passes --self-check, starts for real and closes cleanly.
  4. Repair: a deleted program file is restored by running the setup again. Upgrade: running it over the install works,
     and removes only the files the previous version's FILES.sha256 listed that this version no longer ships, and only
     if they are unchanged (RISK-007). Changed files, files the user added and paths outside the folder are kept.
  The setup must have been built with the pinned Inno Setup, installed from a hash-checked download (RISK-008).
  5. Conflicts: while installed, the MSI (if built) refuses to install and changes nothing.
  6. Uninstall removes the program, shortcuts, Apps entry, marker and our nxm:// handler; user data is kept throughout.
  7. After uninstall, a copy unpacked from the zip into the install folder makes the setup refuse.
  Run it only on a disposable machine or CI runner: it deletes %LOCALAPPDATA%\ObsidianMM at the end.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)] [string] $ReleaseDirectory
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
. (Join-Path $PSScriptRoot 'package-checks.ps1')

function Fail([string] $message) { Write-Host "::error::$message"; throw $message }
function Pass([string] $message) { Write-Host "PASS $message" }
# Checks added in S07 report at the end, so that one of them failing doesn't hide the others.
$script:late = [Collections.Generic.List[string]]::new()
function Check([bool] $ok, [string] $message) { if ($ok) { Pass $message } else { Write-Host "::error::$message"; $script:late.Add($message) } }
$PinnedInno = '6.7.4'

$appId = '{6F0C2B7E-3D4A-4E59-9B1E-0B6C5A8D2F31}_is1'
$uninstallKey = "HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\$appId"
$machineKey = "HKLM:\Software\Microsoft\Windows\CurrentVersion\Uninstall\$appId"
$markerKey = 'HKCU:\Software\ObsidianMM\Installation'
$installDir = Join-Path $env:LOCALAPPDATA 'Programs\ObsidianMM'
$dataRoot = Join-Path $env:LOCALAPPDATA 'ObsidianMM'
$startMenu = Join-Path ([Environment]::GetFolderPath('Programs')) 'ObsidianMM.lnk'
$desktop = Join-Path ([Environment]::GetFolderPath('Desktop')) 'ObsidianMM.lnk'
$nxmKey = 'HKCU:\Software\Classes\nxm'

foreach ($path in $installDir, $dataRoot, $uninstallKey, $markerKey, $nxmKey) {
    if (Test-Path $path) { Fail "$path already exists; run this test on a clean profile only." }
}

# 1. Checksum, setup identity.
$setup = Get-ChildItem $ReleaseDirectory -Filter 'ObsidianMM-Setup-*-win-x64*.exe' | Select-Object -First 1
if (-not $setup) { Fail 'No setup found.' }
$expected = (Get-Content (Join-Path $ReleaseDirectory 'SHA256SUMS.txt') | Where-Object { $_ -like "*  $($setup.Name)" }) -split '\s+' | Select-Object -First 1
if ((Get-FileHash $setup.FullName -Algorithm SHA256).Hash.ToLowerInvariant() -ne $expected) { Fail 'The setup does not match SHA256SUMS.txt.' }
$setupInfo = $setup.VersionInfo
# Inno Setup pads its version strings with trailing spaces; compare the trimmed values.
$setupProduct = "$($setupInfo.ProductName)".Trim(); $setupCompany = "$($setupInfo.CompanyName)".Trim()
if ($setupProduct -ne 'ObsidianMM' -or $setupCompany -ne 'ObsidianMM contributors') { Fail "Setup version details are wrong: '$setupProduct' / '$setupCompany'" }
if ([ObsidianMM.PackageChecks.Native]::ExtractIconEx($setup.FullName, -1, $null, $null, 0) -lt 1) { Fail 'The setup has no icon.' }
$signing = Get-Content (Join-Path $ReleaseDirectory 'signing.json') -Raw | ConvertFrom-Json
$setupSig = (Get-AuthenticodeSignature $setup.FullName).Status
if (($signing.signed -and $setupSig -ne 'Valid') -or (-not $signing.signed -and ($setupSig -ne 'NotSigned' -or $setup.Name -notlike '*-unsigned.exe'))) {
    Fail "Setup signature '$setupSig' does not match the build ($(if ($signing.signed) { 'signed' } else { 'unsigned' }))."
}
Pass "setup $($setup.Name): checksum, icon, version details; signature '$setupSig' matches the build"
$inno = Get-Content (Join-Path $ReleaseDirectory 'inno-setup.json') -Raw | ConvertFrom-Json
Check ($inno.pinned -eq $true -and $inno.version -eq $PinnedInno -and "$($inno.installerSha256)".Length -eq 64) `
    "setup built with the pinned Inno Setup $PinnedInno from a hash-checked download (used: $($inno.version) at $($inno.iscc); pinned: $($inno.pinned))"

function Invoke-Setup([string] $logName) {
    $log = Join-Path $ReleaseDirectory $logName
    $p = Start-Process $setup.FullName -ArgumentList '/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART', '/TASKS=desktopicon', "/LOG=`"$log`"" -PassThru
    if (-not $p.WaitForExit(300000)) { $p.Kill(); Fail 'Setup timed out.' }
    return [pscustomobject]@{ ExitCode = $p.ExitCode; Log = $log }
}

$r = Invoke-Setup 'install-1.log'
if ($r.ExitCode -ne 0) { Get-Content $r.Log -Tail 40 | Write-Host; Fail "Setup exited with code $($r.ExitCode)." }
$exe = Join-Path $installDir 'ObsidianMM.exe'
if (-not (Test-Path $exe)) { Fail "ObsidianMM.exe is not in $installDir." }
Pass "silent per-user install into $installDir"

# 2. Files, identity, shortcuts, Apps entry, marker.
Pass "$(Test-InstalledFiles $installDir) installed file(s) match FILES.sha256"
Assert-ExeIdentity $exe $ReleaseDirectory
$shell = New-Object -ComObject WScript.Shell
foreach ($lnk in $startMenu, $desktop) {
    if (-not (Test-Path $lnk) -or $shell.CreateShortcut($lnk).TargetPath -ne $exe) { Fail "Shortcut missing or wrong: $lnk" }
}
$entry = Get-ItemProperty $uninstallKey -ErrorAction SilentlyContinue
if (-not $entry -or $entry.DisplayName -ne 'ObsidianMM' -or -not $entry.DisplayVersion) { Fail 'No correct entry in Settings > Apps.' }
if ($entry.DisplayIcon -notlike "*ObsidianMM.exe*") { Fail "Apps entry icon is '$($entry.DisplayIcon)'." }
if (Test-Path $machineKey) { Fail 'The setup wrote a machine-wide uninstall entry.' }
if ((Get-ItemProperty $markerKey -ErrorAction SilentlyContinue).Kind -ne 'inno') { Fail 'Install marker Kind=inno missing.' }
Pass "shortcuts, per-user Apps entry ($($entry.DisplayName) $($entry.DisplayVersion), icon from the exe) and install marker 'inno'"

# 3. Run it.
$p = Start-Process $exe -ArgumentList '--self-check' -PassThru
if (-not $p.WaitForExit(90000)) { $p.Kill(); Fail 'Self-check timed out.' }
if ($p.ExitCode -ne 0) { Fail "Self-check of the installed app failed ($($p.ExitCode))." }
$p = Start-Process $exe -PassThru
Start-Sleep -Seconds 15
$p.Refresh()
if ($p.HasExited -or -not $p.Responding) { Fail 'The installed app did not stay open and responsive.' }
if (-not $p.CloseMainWindow() -or -not $p.WaitForExit(20000) -or $p.ExitCode -ne 0) { if (-not $p.HasExited) { $p.Kill() }; Fail 'The installed app did not close cleanly.' }
if (-not (Test-Path (Join-Path $dataRoot 'State'))) { Fail 'The installed app created no data folder.' }
Pass 'self-check, real start, clean exit; data under %LOCALAPPDATA%\ObsidianMM'
$sentinel = New-UserDataSentinel

# 4. Repair and upgrade.
$victim = Get-ChildItem $installDir -Filter 'ObsidianMM*.dll' | Select-Object -First 1
Remove-Item $victim.FullName -Force
$r = Invoke-Setup 'install-repair.log'
if ($r.ExitCode -ne 0) { Fail "Repair run exited with code $($r.ExitCode)." }
if (-not (Test-Path $victim.FullName)) { Fail "Repair did not restore $($victim.Name)." }
Pass "repair restored $($victim.Name); $(Test-InstalledFiles $installDir) file(s) match"
Assert-UserDataKept $sentinel 'repair'

# Make the install look like a previous version (RISK-007): its FILES.sha256 lists files this version doesn't ship.
function Add-OldFile([string] $Rel, [string] $Content, [switch] $ListWithOtherHash) {
    $path = [IO.Path]::GetFullPath((Join-Path $installDir $Rel))
    New-Item -ItemType Directory -Path (Split-Path $path -Parent) -Force | Out-Null
    Set-Content -Path $path -Value $Content -Encoding utf8 -NoNewline
    $hash = if ($ListWithOtherHash) { 'f' * 64 } else { (Get-FileHash $path -Algorithm SHA256).Hash.ToLowerInvariant() }
    Add-Content -Path (Join-Path $installDir 'FILES.sha256') -Value "$hash  $Rel" -Encoding utf8
    return $path
}
$gone = Add-OldFile 'runtimes\old-only\ObsidianMM.Removed.dll' 'shipped by the previous version only'
$changed = Add-OldFile 'ObsidianMM.Changed.dll' 'changed after it was installed' -ListWithOtherHash
$outside = Add-OldFile '..\ObsidianMM-outside-test.txt' 'outside the program folder'
$absolute = Join-Path $env:TEMP 'ObsidianMM-absolute-test.txt'
Set-Content -Path $absolute -Value 'absolute path' -Encoding utf8 -NoNewline
Add-Content -Path (Join-Path $installDir 'FILES.sha256') -Value "$((Get-FileHash $absolute -Algorithm SHA256).Hash.ToLowerInvariant())  $absolute" -Encoding utf8
$userFile = Join-Path $installDir 'my-notes.txt'
Set-Content -Path $userFile -Value 'added by the user' -Encoding utf8

$r = Invoke-Setup 'install-upgrade.log'
if ($r.ExitCode -ne 0) { Fail "Upgrade run exited with code $($r.ExitCode)." }
if (@(Get-ChildItem 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall' | Where-Object { $_.PSChildName -eq $appId }).Count -ne 1) { Fail 'Expected exactly one Apps entry after the upgrade.' }
Pass "upgrade over the existing install; $(Test-InstalledFiles $installDir) file(s) match"
Check (-not (Test-Path $gone) -and -not (Test-Path (Split-Path $gone -Parent))) 'upgrade removed a file only the previous version shipped, and its emptied folder'
Check (Test-Path $changed) 'upgrade kept a no-longer-shipped file that changed after it was installed'
Check (Test-Path $userFile) 'upgrade kept a file the user added'
Check ((Test-Path $outside) -and (Test-Path $absolute)) 'upgrade ignored manifest paths outside the program folder'
foreach ($leftover in $gone, $changed, $userFile, $outside, $absolute) { Remove-Item $leftover -Force -ErrorAction SilentlyContinue }
Remove-Item (Split-Path $gone -Parent) -Force -ErrorAction SilentlyContinue
Remove-Item (Join-Path $installDir 'runtimes\old-only') -Recurse -Force -ErrorAction SilentlyContinue
Assert-UserDataKept $sentinel 'upgrade'

# 5. The MSI must refuse while the setup's installation exists.
$msi = Get-ChildItem $ReleaseDirectory -Filter 'ObsidianMM-*-win-x64*.msi' | Select-Object -First 1
if ($msi) {
    $msiLog = Join-Path $ReleaseDirectory 'msi-over-inno.log'
    $m = Start-Process msiexec.exe -ArgumentList '/i', "`"$($msi.FullName)`"", '/qn', '/norestart', '/l*v', "`"$msiLog`"" -PassThru -Wait
    if ($m.ExitCode -eq 0) { Fail 'The MSI installed over the setup installation.' }
    if ((Get-ItemProperty $markerKey).Kind -ne 'inno') { Fail 'The refused MSI changed the install marker.' }
    Pass "MSI refused to install over the setup installation (msiexec exit $($m.ExitCode)); nothing changed: $(Test-InstalledFiles $installDir) file(s) match"
}
else {
    Write-Host 'SKIP MSI conflict check: no MSI was built.'
}

# 6. Uninstall.
New-Item -Path "$nxmKey\shell\open\command" -Force | Out-Null
Set-ItemProperty -Path "$nxmKey\shell\open\command" -Name '(default)' -Value "`"$exe`" `"%1`""
$uninstaller = ($entry.UninstallString -replace '^"|"$', '')
$p = Start-Process $uninstaller -ArgumentList '/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART' -PassThru
if (-not $p.WaitForExit(120000)) { $p.Kill(); Fail 'Uninstall timed out.' }
$deadline = (Get-Date).AddSeconds(60)
while ((Test-Path $installDir) -and (Get-Date) -lt $deadline) { Start-Sleep -Seconds 1 }
if (Test-Path $installDir) { Fail "The program folder is still there: $(@(Get-ChildItem $installDir -Recurse).Count) item(s)." }
foreach ($lnk in $startMenu, $desktop) { if (Test-Path $lnk) { Fail "Shortcut left behind: $lnk" } }
if (Test-Path $uninstallKey) { Fail 'The Apps entry is still there.' }
if (Test-Path $markerKey) { Fail 'The install marker is still there.' }
if (Test-Path $nxmKey) { Fail 'The nxm:// handler pointing at ObsidianMM was not removed.' }
Pass 'uninstall removed the program folder, shortcuts, Apps entry, install marker and our nxm:// handler'
Assert-UserDataKept $sentinel 'uninstall'

# 7. A copy unpacked from the zip into the install folder makes the setup refuse.
$zip = Get-ChildItem $ReleaseDirectory -Filter 'ObsidianMM-*-win-x64*.zip' | Select-Object -First 1
Expand-Archive $zip.FullName -DestinationPath $installDir
$before = (Get-ChildItem $installDir -Recurse -File | Measure-Object).Count
$r = Invoke-Setup 'install-over-zip.log'
if ($r.ExitCode -eq 0) { Fail 'The setup installed over a copy unpacked from the zip.' }
if (Test-Path $uninstallKey) { Fail 'The refused setup still created an Apps entry.' }
if ((Get-ChildItem $installDir -Recurse -File | Measure-Object).Count -ne $before) { Fail 'The refused setup changed the unpacked copy.' }
Pass "setup refused to install over an unpacked zip copy (exit $($r.ExitCode)) and left it untouched"
Remove-Item $installDir -Recurse -Force

Remove-Item $dataRoot -Recurse -Force
Pass 'test clean-up: data folder removed'
if ($script:late.Count -gt 0) { throw "$($script:late.Count) check(s) failed: $($script:late -join ' | ')" }
