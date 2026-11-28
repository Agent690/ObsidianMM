# ObsidianMM

[![License: GPL v3](https://img.shields.io/badge/License-GPLv3-1CE8EA.svg)](LICENSE)
[![Python 3.10+](https://img.shields.io/badge/Python-3.10%2B-blue.svg)](src/obsidianmm/app.py)
[![Security CI](https://github.com/Agent690/ObsidianMM/actions/workflows/ci.yml/badge.svg)](https://github.com/Agent690/ObsidianMM/actions/workflows/ci.yml)
[![Windows EXE Build](https://github.com/Agent690/ObsidianMM/actions/workflows/build-windows-exe.yml/badge.svg)](https://github.com/Agent690/ObsidianMM/actions/workflows/build-windows-exe.yml)

**ObsidianMM** is a lightweight, 100% open-source, security-hardened mod manager built with a **Dark Glassmorphism** (`#141C24` dark slate + `#1CE8EA` neon cyan) interface. Designed for offline single-player PC games across **Unreal Engine 4/5** (*Black Myth: Wukong*) and **Capcom RE Engine** (*REFramework*).

## Features
- **Multi-Engine Profiles:** Switch seamlessly between **Unreal Engine** (`b1/Content/Paks/~mods`) and **RE Engine** (`reframework/autorun`).
- **Zip-Slip & Zip-Bomb Protection:** Blocks `../` traversal, symlinks, and archives exceeding 2 GiB.
- **Executable Payload Blocking:** Rejects `.exe`, `.bat`, `.cmd`, `.ps1`, `.vbs`, and `.msi` files inside mod archives.
- **SHA-256 Integrity Manifest:** Tracks cryptographic hashes for every installed mod file.
- **Load-Order Priority & Conflict Scanner:** Adjust mod order, detect overlapping filenames, and scan for proxy DLL loaders (`version.dll`, `dwmapi.dll`, `dsound.dll`, `dinput8.dll`).
- **One-Click Save Backups:** Creates timestamped ZIP archives of your save directory before modding.

## Quick Start

### Run Directly (Python 3.10+, Zero Dependencies)
```bash
PYTHONPATH=src python -m obsidianmm.app
```

### Build `ObsidianMM.exe` on Windows
Double-click **`build_exe.bat`**, or download the pre-built `ObsidianMM.exe` and `.sha256` checksum from the **Actions** / **Releases** tab on GitHub.

## License
Released under the **GNU General Public License v3.0 (GPLv3)** — see [LICENSE](LICENSE).
