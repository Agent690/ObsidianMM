<#
.SYNOPSIS
  Install, run, upgrade and uninstall test for the ObsidianMM setup (CI, or a throwaway Windows VM).

.DESCRIPTION
  1. The setup matches SHA256SUMS.txt and installs silently for the current user, without administrator rights.
  2. Every installed file matches FILES.sha256; Start menu and desktop shortcuts point at the installed exe;
     an entry appears in Settings > Apps (per-user only, nothing machine-wide).
  3. The installed app passes --self-check, then starts for real, stays responsive and closes cleanly.
  4. Running the setup again (an upgrade) succeeds and leaves one installation.
  5. Uninstall removes the program folder, the shortcuts, the Apps entry and the nxm:// handler that points at this
     copy, and KEEPS %LOCALAPPDATA%\ObsidianMM (user data and backups), as documented.
  Run it only on a disposable machine or CI runner: it deletes %LOCALAPPDATA%\ObsidianMM at the end.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)] [string] $ReleaseDirectory
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

function Fail([string] $message) { Write-Host "::error::$message"; throw $message }
function Pass([string] $message) { Write-Host "PASS $message" }

$appId = '{6F0C2B7E-3D4A-4E59-9B1E-0B6C5A8D2F31}_is1'
$uninstallKey = "HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\$appId"
$machineKey = "HKLM:\Software\Microsoft\Windows\CurrentVersion\Uninstall\$appId"
$installDir = Join-Path $env:LOCALAPPDATA 'Programs\ObsidianMM'
$dataRoot = Join-Path $env:LOCALAPPDATA 'ObsidianMM'
$startMenu = Join-Path ([Environment]::GetFolderPath('Programs')) 'ObsidianMM.lnk'
$desktop = Join-Path ([Environment]::GetFolderPath('Desktop')) 'ObsidianMM.lnk'
$nxmKey = 'HKCU:\Software\Classes\nxm'

foreach ($path in $installDir, $dataRoot, $uninstallKey) {
    if (Test-Path $path) { Fail "$path already exists; run this test on a clean profile only." }
}
if (Test-Path $nxmKey) { Fail 'An nxm:// handler is already registered; run this test on a clean profile only.' }

# 1. Checksum and silent install.
$setup = Get-ChildItem $ReleaseDirectory -Filter 'ObsidianMM-Setup-*-win-x64-unsigned.exe' | Select-Object -First 1
if (-not $setup) { Fail 'No setup found.' }
$expected = (Get-Content (Join-Path $ReleaseDirectory 'SHA256SUMS.txt') | Where-Object { $_ -like "*  $($setup.Name)" }) -split '\s+' | Select-Object -First 1
if ((Get-FileHash $setup.FullName -Algorithm SHA256).Hash.ToLowerInvariant() -ne $expected) { Fail 'The setup does not match SHA256SUMS.txt.' }
Pass "setup matches SHA256SUMS.txt ($($setup.Name), $([Math]::Round($setup.Length / 1MB, 1)) MB)"

function Install-Once([string] $logName) {
    $log = Join-Path $ReleaseDirectory $logName
    $p = Start-Process $setup.FullName -ArgumentList '/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART', '/TASKS=desktopicon', "/LOG=`"$log`"" -PassThru
    if (-not $p.WaitForExit(300000)) { $p.Kill(); Fail 'Setup timed out.' }
    if ($p.ExitCode -ne 0) { Get-Content $log -Tail 40 | Write-Host; Fail "Setup exited with code $($p.ExitCode)." }
}

Install-Once 'install-1.log'
$exe = Join-Path $installDir 'ObsidianMM.exe'
if (-not (Test-Path $exe)) { Fail "ObsidianMM.exe is not in $installDir." }
Pass "silent per-user install into $installDir"

# 2. Files, shortcuts, Apps entry.
function Test-InstalledFiles {
    $count = 0
    foreach ($line in Get-Content (Join-Path $installDir 'FILES.sha256')) {
        $hash, $rel = $line -split '  ', 2
        $file = Join-Path $installDir $rel
        if (-not (Test-Path $file) -or (Get-FileHash $file -Algorithm SHA256).Hash.ToLowerInvariant() -ne $hash) { Fail "Installed file missing or different: $rel" }
        $count++
    }
    return $count
}
Pass "$(Test-InstalledFiles) installed file(s) match FILES.sha256"

$shell = New-Object -ComObject WScript.Shell
foreach ($lnk in $startMenu, $desktop) {
    if (-not (Test-Path $lnk)) { Fail "Shortcut missing: $lnk" }
    if ($shell.CreateShortcut($lnk).TargetPath -ne $exe) { Fail "Shortcut $lnk does not point at $exe." }
}
Pass 'Start menu and desktop shortcuts point at the installed exe'

$entry = Get-ItemProperty $uninstallKey -ErrorAction SilentlyContinue
if (-not $entry) { Fail 'No entry in Settings > Apps (HKCU uninstall key missing).' }
if ($entry.DisplayName -ne 'ObsidianMM' -or -not $entry.DisplayVersion) { Fail "Unexpected Apps entry: $($entry.DisplayName) $($entry.DisplayVersion)" }
if (Test-Path $machineKey) { Fail 'The setup wrote a machine-wide uninstall entry.' }
Pass "Apps entry: $($entry.DisplayName) $($entry.DisplayVersion) (per-user only)"

# 3. Run the installed app.
$p = Start-Process $exe -ArgumentList '--self-check' -PassThru
if (-not $p.WaitForExit(90000)) { $p.Kill(); Fail 'Self-check timed out.' }
if ($p.ExitCode -ne 0) { Fail "Self-check of the installed app failed ($($p.ExitCode))." }
Pass 'self-check of the installed app'

$p = Start-Process $exe -PassThru
Start-Sleep -Seconds 15
$p.Refresh()
if ($p.HasExited -or -not $p.Responding) { Fail 'The installed app did not stay open and responsive.' }
if (-not $p.CloseMainWindow() -or -not $p.WaitForExit(20000) -or $p.ExitCode -ne 0) { if (-not $p.HasExited) { $p.Kill() }; Fail 'The installed app did not close cleanly.' }
if (-not (Test-Path (Join-Path $dataRoot 'State'))) { Fail 'The installed app created no data folder.' }
Pass 'installed app starts, stays responsive and closes cleanly; data under %LOCALAPPDATA%\ObsidianMM'

# 4. Upgrade (run the setup again over the existing install).
Install-Once 'install-2.log'
if (@(Get-ChildItem 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall' | Where-Object { $_.PSChildName -eq $appId }).Count -ne 1) { Fail 'Expected exactly one Apps entry after the upgrade.' }
Pass "upgrade over the existing install; $(Test-InstalledFiles) file(s) still match"

# 5. Uninstall. Simulate the user having turned on the nxm:// handler for this copy first.
New-Item -Path "$nxmKey\shell\open\command" -Force | Out-Null
Set-ItemProperty -Path "$nxmKey\shell\open\command" -Name '(default)' -Value "`"$exe`" `"%1`""
$uninstaller = ($entry.UninstallString -replace '^"|"$', '')
$p = Start-Process $uninstaller -ArgumentList '/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART' -PassThru
if (-not $p.WaitForExit(120000)) { $p.Kill(); Fail 'Uninstall timed out.' }
# The uninstaller hands over to a temporary copy of itself; wait until the folder is really gone.
$deadline = (Get-Date).AddSeconds(60)
while ((Test-Path $installDir) -and (Get-Date) -lt $deadline) { Start-Sleep -Seconds 1 }

if (Test-Path $installDir) { Fail "The program folder is still there: $(@(Get-ChildItem $installDir -Recurse).Count) item(s)." }
foreach ($lnk in $startMenu, $desktop) { if (Test-Path $lnk) { Fail "Shortcut left behind: $lnk" } }
if (Test-Path $uninstallKey) { Fail 'The Apps entry is still there.' }
if (Test-Path $nxmKey) { Fail 'The nxm:// handler pointing at ObsidianMM was not removed.' }
if (-not (Test-Path $dataRoot)) { Fail 'Uninstall deleted the data folder; it must be kept.' }
Pass 'uninstall removed the program folder, shortcuts, Apps entry and our nxm:// handler, and kept the data folder'

Remove-Item $dataRoot -Recurse -Force
Pass 'test clean-up: data folder removed'
