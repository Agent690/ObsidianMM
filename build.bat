@echo off
setlocal
rem Developer build: restore, Release build, tests and startup self-check.
rem This does NOT produce a release package; for that see tools\release\package-release.ps1 and docs\RELEASE.md.

cd /d "%~dp0"

dotnet restore ObsidianMM.slnx || exit /b 1
dotnet build ObsidianMM.slnx --configuration Release --no-restore || exit /b 1
dotnet test ObsidianMM.slnx --configuration Release --no-build || exit /b 1

for /r "src\ObsidianMM.Desktop\bin\Release" %%F in (ObsidianMM.exe) do (
  if exist "%%F" (
    start "" /wait "%%F" --self-check
    if errorlevel 1 (
      echo Self-check FAILED.
      exit /b 1
    )
    echo Self-check passed: %%F
    exit /b 0
  )
)

echo ObsidianMM.exe was not found after the build.
exit /b 1
