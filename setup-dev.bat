@echo off
rem Double-click to install all ObsidianMM development tools.
rem Pass -DryRun, -IncludeOptional, -SkipVisualStudio or -SkipAiTools to customise.
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0tools\setup-dev.ps1" %*
echo.
pause
