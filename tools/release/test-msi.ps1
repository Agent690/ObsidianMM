<#
.SYNOPSIS
  Install, repair, upgrade, conflict and uninstall test for the optional ObsidianMM MSI (CI, or a throwaway Windows VM).

.DESCRIPTION
  1. The MSI matches SHA256SUMS.txt and installs silently per user (msiexec /qn), without administrator rights.
  2. Installed files match FILES.sha256; exe identity; Start menu shortcut; "msi" install marker; Windows Installer
     knows exactly one ObsidianMM product.
  3. The installed app passes --self-check.
  4. Repair (msiexec /fa) restores a deleted program file. Upgrade: a second build of the MSI replaces the first.
  5. Conflicts: while the MSI install exists, the Inno Setup installer refuses and changes nothing.
  6. Uninstall removes the program, shortcut, marker and our nxm:// handler; user data is kept throughout.
  Run it only on a disposable machine or CI runner: it deletes %LOCALAPPDATA%\ObsidianMM at the end.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)] [string] $ReleaseDirectory,
    # A second build of the same MSI (different product code) used to test a major upgrade.
    [Parameter(Mandatory)] [string] $UpgradeMsi
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
. (Join-Path $PSScriptRoot 'package-checks.ps1')

function Fail([string] $message) { Write-Host "::error::$message"; throw $message }
function Pass([string] $message) { Write-Host "PASS $message" }

$upgradeCode = '{6A21BF40-8B28-4B4F-84F5-784E852F7AD0}'
$markerKey = 'HKCU:\Software\ObsidianMM\Installation'
$innoKey = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\{6F0C2B7E-3D4A-4E59-9B1E-0B6C5A8D2F31}_is1'
$installDir = Join-Path $env:LOCALAPPDATA 'Programs\ObsidianMM'
$dataRoot = Join-Path $env:LOCALAPPDATA 'ObsidianMM'
$startMenu = Join-Path ([Environment]::GetFolderPath('Programs')) 'ObsidianMM.lnk'
$nxmKey = 'HKCU:\Software\Classes\nxm'

foreach ($path in $installDir, $dataRoot, $markerKey, $innoKey, $nxmKey) {
    if (Test-Path $path) { Fail "$path already exists; run this test on a clean profile only." }
}

function Get-InstalledProducts {
    $installer = New-Object -ComObject WindowsInstaller.Installer
    $related = $installer.GetType().InvokeMember('RelatedProducts', 'GetProperty', $null, $installer, @($upgradeCode))
    return @($related | ForEach-Object { [string] $_ })
}

function Invoke-Msi([string[]] $arguments, [string] $logName) {
    $log = Join-Path $ReleaseDirectory $logName
    $p = Start-Process msiexec.exe -ArgumentList ($arguments + @('/qn', '/norestart', '/l*v', "`"$log`"")) -PassThru
    if (-not $p.WaitForExit(300000)) { $p.Kill(); Fail "msiexec $($arguments -join ' ') timed out." }
    return [pscustomobject]@{ ExitCode = $p.ExitCode; Log = $log }
}

# 1. Checksum and install.
$msi = Get-ChildItem $ReleaseDirectory -Filter 'ObsidianMM-*-win-x64*.msi' | Select-Object -First 1
if (-not $msi) { Fail 'No MSI found.' }
$expected = (Get-Content (Join-Path $ReleaseDirectory 'SHA256SUMS.txt') | Where-Object { $_ -like "*  $($msi.Name)" }) -split '\s+' | Select-Object -First 1
if ((Get-FileHash $msi.FullName -Algorithm SHA256).Hash.ToLowerInvariant() -ne $expected) { Fail 'The MSI does not match SHA256SUMS.txt.' }
$signing = Get-Content (Join-Path $ReleaseDirectory 'signing.json') -Raw | ConvertFrom-Json
$msiSig = (Get-AuthenticodeSignature $msi.FullName).Status
if (($signing.signed -and $msiSig -ne 'Valid') -or (-not $signing.signed -and ($msiSig -ne 'NotSigned' -or $msi.Name -notlike '*-unsigned.msi'))) {
    Fail "MSI signature '$msiSig' does not match the build."
}
Pass "MSI $($msi.Name) matches SHA256SUMS.txt; signature '$msiSig' matches the build"

$r = Invoke-Msi @('/i', "`"$($msi.FullName)`"") 'msi-install.log'
if ($r.ExitCode -ne 0) { Get-Content $r.Log -Tail 60 | Write-Host; Fail "MSI install exited with code $($r.ExitCode)." }
$exe = Join-Path $installDir 'ObsidianMM.exe'
if (-not (Test-Path $exe)) { Fail "ObsidianMM.exe is not in $installDir." }
Pass "silent per-user MSI install into $installDir"

# 2. Files, identity, shortcut, marker, product registration.
Pass "$(Test-InstalledFiles $installDir) installed file(s) match FILES.sha256"
Assert-ExeIdentity $exe $ReleaseDirectory
$shell = New-Object -ComObject WScript.Shell
if (-not (Test-Path $startMenu) -or $shell.CreateShortcut($startMenu).TargetPath -ne $exe) { Fail 'Start menu shortcut missing or wrong.' }
if ((Get-ItemProperty $markerKey -ErrorAction SilentlyContinue).Kind -ne 'msi') { Fail 'Install marker Kind=msi missing.' }
$products = @(Get-InstalledProducts)
if ($products.Count -ne 1) { Fail "Expected one installed ObsidianMM product, found $($products.Count)." }
$first = $products[0]
Pass "Start menu shortcut, install marker 'msi', one installed product $first"

# 3. Run it.
$p = Start-Process $exe -ArgumentList '--self-check' -PassThru
if (-not $p.WaitForExit(90000)) { $p.Kill(); Fail 'Self-check timed out.' }
if ($p.ExitCode -ne 0) { Fail "Self-check of the MSI-installed app failed ($($p.ExitCode))." }
Pass 'self-check of the MSI-installed app'
$sentinel = New-UserDataSentinel

# 4. Repair, then upgrade.
$victim = Get-ChildItem $installDir -Filter 'ObsidianMM*.dll' | Select-Object -First 1
Remove-Item $victim.FullName -Force
$r = Invoke-Msi @('/fa', "`"$($msi.FullName)`"") 'msi-repair.log'
if ($r.ExitCode -ne 0) { Fail "MSI repair exited with code $($r.ExitCode)." }
if (-not (Test-Path $victim.FullName)) { Fail "Repair did not restore $($victim.Name)." }
Pass "repair (msiexec /fa) restored $($victim.Name); $(Test-InstalledFiles $installDir) file(s) match"
Assert-UserDataKept $sentinel 'MSI repair'

$r = Invoke-Msi @('/i', "`"$UpgradeMsi`"") 'msi-upgrade.log'
if ($r.ExitCode -ne 0) { Get-Content $r.Log -Tail 60 | Write-Host; Fail "MSI upgrade exited with code $($r.ExitCode)." }
$products = @(Get-InstalledProducts)
if ($products.Count -ne 1 -or $products[0] -eq $first) { Fail "After the upgrade expected one, different product; found: $($products -join ', ')" }
Pass "major upgrade replaced $first with $($products[0]); $(Test-InstalledFiles $installDir) file(s) match"
Assert-UserDataKept $sentinel 'MSI upgrade'

# 5. The setup must refuse while the MSI installation exists.
$setup = Get-ChildItem $ReleaseDirectory -Filter 'ObsidianMM-Setup-*-win-x64*.exe' | Select-Object -First 1
if ($setup) {
    $log = Join-Path $ReleaseDirectory 'inno-over-msi.log'
    $s = Start-Process $setup.FullName -ArgumentList '/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART', "/LOG=`"$log`"" -PassThru -Wait
    if ($s.ExitCode -eq 0) { Fail 'The setup installed over the MSI installation.' }
    if (Test-Path $innoKey) { Fail 'The refused setup created an Apps entry.' }
    if ((Get-ItemProperty $markerKey).Kind -ne 'msi') { Fail 'The refused setup changed the install marker.' }
    Pass "setup refused to install over the MSI installation (exit $($s.ExitCode)); $(Test-InstalledFiles $installDir) file(s) still match"
}

# 6. Uninstall.
New-Item -Path "$nxmKey\shell\open\command" -Force | Out-Null
Set-ItemProperty -Path "$nxmKey\shell\open\command" -Name '(default)' -Value "`"$exe`" `"%1`""
$r = Invoke-Msi @('/x', "`"$UpgradeMsi`"") 'msi-uninstall.log'
if ($r.ExitCode -ne 0) { Fail "MSI uninstall exited with code $($r.ExitCode)." }
if (Test-Path $installDir) { Fail "The program folder is still there: $(@(Get-ChildItem $installDir -Recurse).Count) item(s)." }
if (Test-Path $startMenu) { Fail 'Start menu shortcut left behind.' }
if (Test-Path $markerKey) { Fail 'The install marker is still there.' }
if (@(Get-InstalledProducts).Count -ne 0) { Fail 'Windows Installer still lists ObsidianMM.' }
if (Test-Path $nxmKey) { Fail 'The nxm:// handler pointing at ObsidianMM was not removed.' }
Pass 'MSI uninstall removed the program folder, shortcut, install marker, product registration and our nxm:// handler'
Assert-UserDataKept $sentinel 'MSI uninstall'

Remove-Item $dataRoot -Recurse -Force
Pass 'test clean-up: data folder removed'
