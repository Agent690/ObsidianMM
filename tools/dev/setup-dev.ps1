<#
.SYNOPSIS
    Installs every tool needed to build ObsidianMM on Windows, in one go.

.DESCRIPTION
    Uses winget (Windows Package Manager) to install the ObsidianMM development tools.
    Tools that are already installed are skipped, so the script is safe to run again.

    Required: .NET 10 SDK, Git, GitHub CLI, PowerShell 7, Windows Terminal,
              Visual Studio Community 2026 with the ".NET desktop development" workload.
    AI tools: Claude Code (winget) and OpenAI Codex CLI (npm, needs Node.js LTS).
    Optional (-IncludeOptional): VS Code, Inno Setup, DB Browser for SQLite.

    The script only installs developer tools from winget and npm. It never touches
    game folders, mods or ObsidianMM data.

    Running it accepts each package's license agreement on your behalf (winget's
    --accept-package-agreements). Run with -DryRun first to see exactly what will happen.

.PARAMETER DryRun
    Show what would be installed without installing anything.

.PARAMETER IncludeOptional
    Also install VS Code, Inno Setup and DB Browser for SQLite.

.PARAMETER SkipVisualStudio
    Skip Visual Studio (about 8-10 GB). The .NET SDK alone is enough to build and test from the command line.

.PARAMETER SkipAiTools
    Skip Claude Code, Node.js and the Codex CLI.

.EXAMPLE
    .\tools\dev\setup-dev.ps1 -DryRun

.EXAMPLE
    .\tools\dev\setup-dev.ps1 -IncludeOptional
#>
[CmdletBinding()]
param(
    [switch]$DryRun,
    [switch]$IncludeOptional,
    [switch]$SkipVisualStudio,
    [switch]$SkipAiTools
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

# --- Tool list -------------------------------------------------------------------------------

$vsOverride = '--quiet --wait --norestart --add Microsoft.VisualStudio.Workload.ManagedDesktop --includeRecommended'

$tools = @(
    @{ Name = '.NET 10 SDK';             Id = 'Microsoft.DotNet.SDK.10';            Group = 'Required' }
    @{ Name = 'Git';                     Id = 'Git.Git';                            Group = 'Required' }
    @{ Name = 'GitHub CLI';              Id = 'GitHub.cli';                         Group = 'Required' }
    @{ Name = 'PowerShell 7';            Id = 'Microsoft.PowerShell';               Group = 'Required' }
    @{ Name = 'Windows Terminal';        Id = 'Microsoft.WindowsTerminal';          Group = 'Required' }
    @{ Name = 'Visual Studio 2026 Community (.NET desktop workload)'; Id = 'Microsoft.VisualStudio.Community'; Group = 'VisualStudio'; Override = $vsOverride }
    @{ Name = 'Node.js LTS (for Codex CLI)'; Id = 'OpenJS.NodeJS.LTS';              Group = 'AI' }
    @{ Name = 'Claude Code';             Id = 'Anthropic.ClaudeCode';               Group = 'AI' }
    @{ Name = 'VS Code';                 Id = 'Microsoft.VisualStudioCode';         Group = 'Optional' }
    @{ Name = 'Inno Setup';              Id = 'JRSoftware.InnoSetup';               Group = 'Optional' }
    @{ Name = 'DB Browser for SQLite';   Id = 'DBBrowserForSQLite.DBBrowserForSQLite'; Group = 'Optional' }
)

$selected = $tools | Where-Object {
    switch ($_.Group) {
        'Required'     { $true }
        'VisualStudio' { -not $SkipVisualStudio }
        'AI'           { -not $SkipAiTools }
        'Optional'     { [bool]$IncludeOptional }
    }
}

# --- Helpers ---------------------------------------------------------------------------------

function Write-Step([string]$Text) { Write-Host "`n==> $Text" -ForegroundColor Cyan }
function Write-Ok([string]$Text)   { Write-Host "    [ok]   $Text" -ForegroundColor Green }
function Write-Skip([string]$Text) { Write-Host "    [skip] $Text" -ForegroundColor DarkGray }
function Write-Warn2([string]$Text){ Write-Host "    [warn] $Text" -ForegroundColor Yellow }

function Update-SessionPath {
    # Pick up PATH changes made by installers without reopening the terminal.
    $machine = [Environment]::GetEnvironmentVariable('Path', 'Machine')
    $user = [Environment]::GetEnvironmentVariable('Path', 'User')
    $env:Path = (@($machine, $user) | Where-Object { $_ }) -join ';'
}

function Test-WingetInstalled([string]$Id) {
    $null = winget list --id $Id --exact --accept-source-agreements --disable-interactivity 2>$null
    return $LASTEXITCODE -eq 0
}

function Install-WingetPackage($Tool) {
    $wingetArgs = @(
        'install', '--id', $Tool.Id, '--exact', '--source', 'winget',
        '--accept-package-agreements', '--accept-source-agreements', '--disable-interactivity'
    )
    if ($Tool.ContainsKey('Override')) {
        $wingetArgs += @('--override', $Tool.Override)
    } else {
        $wingetArgs += '--silent'
    }

    & winget @wingetArgs
    # 0 = installed; -1978335189 (0x8A15002B) = no applicable upgrade / already installed.
    if ($LASTEXITCODE -ne 0 -and $LASTEXITCODE -ne -1978335189) {
        throw "winget failed for $($Tool.Name) ($($Tool.Id)) with exit code $LASTEXITCODE."
    }
}

# --- Pre-flight ------------------------------------------------------------------------------

Write-Host 'ObsidianMM developer setup' -ForegroundColor White
if ($DryRun) { Write-Host 'DRY RUN: nothing will be installed.' -ForegroundColor Yellow }

$isWindowsHost = [Environment]::OSVersion.Platform -eq [PlatformID]::Win32NT
if (-not $isWindowsHost) {
    throw 'This script must run on Windows.'
}

$hasWinget = [bool](Get-Command winget -ErrorAction SilentlyContinue)
if (-not $hasWinget) {
    $msg = 'winget was not found. Install or update "App Installer" from the Microsoft Store, then run this script again.'
    if ($DryRun) { Write-Warn2 $msg } else { throw $msg }
}

# --- Install ---------------------------------------------------------------------------------

$failures = New-Object System.Collections.Generic.List[string]

Write-Step 'Installing tools with winget'
foreach ($tool in $selected) {
    $label = "$($tool.Name) [$($tool.Id)]"

    if ($DryRun) {
        if ($hasWinget -and (Test-WingetInstalled $tool.Id)) { Write-Skip "$label already installed" }
        else { Write-Host "    [plan] install $label" }
        continue
    }

    if (Test-WingetInstalled $tool.Id) {
        Write-Skip "$label already installed"
        continue
    }

    Write-Host "    installing $label ..."
    try {
        Install-WingetPackage $tool
        Write-Ok $label
    } catch {
        Write-Warn2 $_.Exception.Message
        $failures.Add($tool.Name)
    }
}

Update-SessionPath

if (-not $SkipAiTools) {
    Write-Step 'Installing OpenAI Codex CLI (npm)'
    if ($DryRun) {
        Write-Host '    [plan] npm install -g @openai/codex'
    } elseif (Get-Command codex -ErrorAction SilentlyContinue) {
        Write-Skip 'Codex CLI already installed'
    } elseif (-not (Get-Command npm -ErrorAction SilentlyContinue)) {
        Write-Warn2 'npm not found (Node.js may need a new terminal). Re-run this script after reopening the terminal.'
        $failures.Add('Codex CLI')
    } else {
        npm install -g @openai/codex
        if ($LASTEXITCODE -eq 0) { Write-Ok 'Codex CLI' } else { $failures.Add('Codex CLI') }
    }
}

# --- Verify ----------------------------------------------------------------------------------

if ($DryRun) {
    Write-Host "`nDry run complete. Run without -DryRun to install." -ForegroundColor Yellow
    exit 0
}

Write-Step 'Verifying'
Update-SessionPath

$checks = @(
    @{ Name = '.NET 10 SDK'; Test = { (dotnet --list-sdks 2>$null) -match '^10\.' } }
    @{ Name = 'Git';         Test = { git --version 2>$null } }
    @{ Name = 'GitHub CLI';  Test = { gh --version 2>$null } }
)
if (-not $SkipAiTools) {
    $checks += @{ Name = 'Claude Code'; Test = { claude --version 2>$null } }
    $checks += @{ Name = 'Codex CLI';   Test = { codex --version 2>$null } }
}

foreach ($check in $checks) {
    $result = $null
    try { $result = & $check.Test } catch { $result = $null }
    if ($result) { Write-Ok "$($check.Name): $(@($result)[0])" }
    else {
        Write-Warn2 "$($check.Name) not found on PATH yet. Open a new terminal and check again."
    }
}

Write-Host ''
if ($failures.Count -gt 0) {
    Write-Host "Finished with problems: $($failures -join ', ')" -ForegroundColor Yellow
    Write-Host 'Fix the issues above and run the script again; installed tools are skipped.'
    exit 1
}

Write-Host 'All tools are installed. Next steps:' -ForegroundColor Green
Write-Host '  1. Open a NEW terminal so PATH updates apply.'
Write-Host '  2. gh auth login'
Write-Host '  3. git clone https://github.com/Agent690/ObsidianMM.git; cd ObsidianMM'
Write-Host '  4. .\build.bat'
exit 0
