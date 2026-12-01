<#
.SYNOPSIS
  Clean-machine install, run and uninstall test for an unsigned ObsidianMM release candidate (CI, or a throwaway Windows VM).

.DESCRIPTION
  Uses the files written by package-release.ps1. Steps:
    1. The zip matches SHA256SUMS.txt, and every unpacked file matches FILES.sha256.
    2. The package is self-contained (runtime files are inside it).
    3. --self-check passes and --measure runs twice (results saved as measure-1.json and measure-2.json).
    4. The real app starts twice on this user profile (first run, then with existing data), stays responsive, creates its
       data under %LOCALAPPDATA%\ObsidianMM, does not register the nxm:// handler by itself, and closes cleanly.
    5. Nothing was written into the app's own folder, and no temporary check folders are left behind.
    6. "Uninstall": deleting the app folder and %LOCALAPPDATA%\ObsidianMM removes everything; nothing else is left.
  Run it only on a disposable machine or CI runner: step 6 deletes %LOCALAPPDATA%\ObsidianMM for the current user.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)] [string] $ReleaseDirectory
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

function Fail([string] $message) { Write-Host "::error::$message"; throw $message }
function Pass([string] $message) { Write-Host "PASS $message" }

$dataRoot = Join-Path $env:LOCALAPPDATA 'ObsidianMM'
$nxmKey = 'HKCU:\Software\Classes\nxm'
if (Test-Path $dataRoot) { Fail "$dataRoot already exists; run this test on a clean profile only." }
$nxmBefore = Test-Path $nxmKey

# 1. Checksums.
$zip = Get-ChildItem $ReleaseDirectory -Filter 'ObsidianMM-*-win-x64*.zip' | Select-Object -First 1
if (-not $zip) { Fail 'No release zip found.' }
$expected = (Get-Content (Join-Path $ReleaseDirectory 'SHA256SUMS.txt') | Where-Object { $_ -like "*  $($zip.Name)" }) -split '\s+' | Select-Object -First 1
if ((Get-FileHash $zip.FullName -Algorithm SHA256).Hash.ToLowerInvariant() -ne $expected) { Fail 'The zip does not match SHA256SUMS.txt.' }
Pass "zip matches SHA256SUMS.txt ($expected)"

$install = Join-Path $env:RUNNER_TEMP 'install\ObsidianMM'
if (-not $env:RUNNER_TEMP) { $install = Join-Path ([IO.Path]::GetTempPath()) ('ObsidianMM-install-test-' + [guid]::NewGuid().ToString('N')) }
if (Test-Path $install) { Remove-Item $install -Recurse -Force }
Expand-Archive $zip.FullName -DestinationPath $install

$listed = 0
foreach ($line in Get-Content (Join-Path $install 'FILES.sha256')) {
    $hash, $rel = $line -split '  ', 2
    $file = Join-Path $install $rel
    if (-not (Test-Path $file)) { Fail "FILES.sha256 lists a missing file: $rel" }
    if ((Get-FileHash $file -Algorithm SHA256).Hash.ToLowerInvariant() -ne $hash) { Fail "Hash mismatch after unpacking: $rel" }
    $listed++
}
$unlisted = @(Get-ChildItem $install -Recurse -File | Where-Object { $_.Name -ne 'FILES.sha256' }).Count - $listed
if ($unlisted -ne 0) { Fail "$unlisted unpacked file(s) are not listed in FILES.sha256." }
Pass "$listed unpacked file(s) match FILES.sha256"

# 2. Self-contained.
foreach ($required in 'ObsidianMM.exe', 'hostfxr.dll', 'coreclr.dll', 'PresentationFramework.dll', 'e_sqlite3.dll', 'LICENSE', 'THIRD-PARTY-NOTICES.md', 'README-FIRST.txt') {
    if (-not (Get-ChildItem $install -Recurse -Filter $required | Select-Object -First 1)) { Fail "Package is missing $required." }
}
Pass 'package is self-contained (runtime, WPF and SQLite files present) and carries its licence files'

# 2b. Branding and version metadata on the exe (same checks the installer tests use).
. (Join-Path $PSScriptRoot 'package-checks.ps1')
Assert-ExeIdentity (Join-Path $install 'ObsidianMM.exe') $ReleaseDirectory

$before = @{}
Get-ChildItem $install -Recurse -File | ForEach-Object { $before[$_.FullName] = (Get-FileHash $_.FullName -Algorithm SHA256).Hash }
$exe = Join-Path $install 'ObsidianMM.exe'
$tempBefore = @(Get-ChildItem ([IO.Path]::GetTempPath()) -Directory -Filter 'ObsidianMM-check-*' -ErrorAction SilentlyContinue).Count

function Invoke-App([string[]] $arguments, [int] $timeoutSeconds) {
    $p = Start-Process -FilePath $exe -ArgumentList $arguments -PassThru
    if (-not $p.WaitForExit($timeoutSeconds * 1000)) { $p.Kill(); Fail "ObsidianMM $($arguments -join ' ') timed out." }
    return $p.ExitCode
}

# 3. Self-check and measurements (throwaway data folders).
if ((Invoke-App @('--self-check') 90) -ne 0) { Fail 'Self-check failed from the unpacked package.' }
Pass 'self-check from the unpacked package'
foreach ($i in 1, 2) {
    $out = Join-Path $ReleaseDirectory "measure-$i.json"
    # 300 s: the measurement also opens My Mods with 10,000 synthetic installed mods (S09).
    if ((Invoke-App @('--measure', "`"$out`"") 300) -ne 0 -or -not (Test-Path $out)) { Fail "Measurement run $i failed." }
    Write-Host "MEASURE $i $((Get-Content $out -Raw) -replace '\s+', ' ')"
}
Pass 'two measurement runs'

# 4. Real start on this profile, twice.
foreach ($run in 'first start (no data yet)', 'second start (existing data)') {
    $p = Start-Process -FilePath $exe -PassThru
    Start-Sleep -Seconds 15
    $p.Refresh()
    if ($p.HasExited) { Fail "ObsidianMM exited by itself during the $run (exit $($p.ExitCode))." }
    if (-not $p.Responding) { Fail "ObsidianMM is not responding during the $run." }
    if (-not (Test-Path (Join-Path $dataRoot 'State'))) { Fail "No data folder was created under $dataRoot during the $run." }
    if (-not $nxmBefore -and (Test-Path $nxmKey)) { Fail 'ObsidianMM registered the nxm:// handler without being asked.' }
    $mb = [Math]::Round($p.WorkingSet64 / 1MB, 1)
    if (-not $p.CloseMainWindow()) { $p.Kill(); Fail "Could not close the window after the $run." }
    if (-not $p.WaitForExit(20000)) { $p.Kill(); Fail "ObsidianMM did not close within 20 s after the $run." }
    if ($p.ExitCode -ne 0) { Fail "ObsidianMM closed with exit code $($p.ExitCode) after the $run." }
    Pass "$run`: responsive, $mb MB working set, data under %LOCALAPPDATA%\ObsidianMM, no nxm handler, clean exit"
}
$logs = @(Get-ChildItem (Join-Path $dataRoot 'State\logs') -Filter '*.log' -ErrorAction SilentlyContinue)
if ($logs.Count -eq 0) { Fail 'No log file was written.' }
$userName = [Environment]::UserName
if ($userName.Length -ge 3 -and (Select-String -Path $logs.FullName -SimpleMatch $userName -Quiet)) { Fail 'The log contains the Windows user name.' }
Pass 'log written and redacted (no user name)'

# 5. Nothing written next to the exe; no leftover check folders.
$after = @(Get-ChildItem $install -Recurse -File)
$changed = @($after | Where-Object { -not $before.ContainsKey($_.FullName) -or $before[$_.FullName] -ne (Get-FileHash $_.FullName -Algorithm SHA256).Hash })
if ($changed.Count -gt 0 -or $after.Count -ne $before.Count) { Fail ('The app folder changed: ' + (($changed | ForEach-Object Name) -join ', ')) }
Pass 'nothing was written into the app folder'
$tempAfter = @(Get-ChildItem ([IO.Path]::GetTempPath()) -Directory -Filter 'ObsidianMM-check-*' -ErrorAction SilentlyContinue).Count
if ($tempAfter -gt $tempBefore) { Fail "$($tempAfter - $tempBefore) temporary check folder(s) were left behind." }
Pass 'no temporary check folders left behind'

# 6. Uninstall.
Remove-Item $install -Recurse -Force
Remove-Item $dataRoot -Recurse -Force
if ((Test-Path $install) -or (Test-Path $dataRoot)) { Fail 'Files remained after removing the app and data folders.' }
$leftovers = @(
    (Join-Path $env:APPDATA 'ObsidianMM'),
    (Join-Path $env:LOCALAPPDATA 'ObsidianMM')
) | Where-Object { Test-Path $_ }
if ($leftovers) { Fail ('Leftovers: ' + ($leftovers -join ', ')) }
if (-not $nxmBefore -and (Test-Path $nxmKey)) { Fail 'An nxm:// handler is left in the registry.' }
Pass 'uninstall: app folder and data folder removed; nothing else left (no AppData folder, no registry handler)'
