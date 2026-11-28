@echo off
setlocal
echo ============================================================
echo   ObsidianMM v3.0 — One-Click Windows EXE Builder
echo ============================================================
echo.

where python >nul 2>nul
if %errorlevel% neq 0 (
    echo [ERROR] Python 3.10+ is not installed or not in PATH.
    pause
    exit /b 1
)

echo [1/4] Creating isolated build environment (.venv_build)...
python -m venv .venv_build
call .venv_build\Scripts\activate.bat

echo [2/4] Installing PyInstaller...
python -m pip install --upgrade pip >nul
pip install pyinstaller

echo [3/4] Compiling ObsidianMM.exe...
pyinstaller --noconfirm --clean --onefile --windowed --paths src --name ObsidianMM src\obsidianmm\app.py

echo [4/4] Generating SHA-256 checksum...
certutil -hashfile dist\ObsidianMM.exe SHA256 > dist\ObsidianMM.exe.sha256

echo.
echo SUCCESS! Executable ready at: dist\ObsidianMM.exe
explorer dist
pause
