# Security Policy

## Scope
**ObsidianMM** is strictly for **offline, single-player PC games** (Unreal Engine 4/5 and Capcom RE Engine). Never use mod managers or injectors with online multiplayer or anti-cheat protected titles.

## Built-In Security Protections (v3.0)
- **Zip-Slip & Symlink Prevention:** Canonicalizes every archive member with `Path.resolve()` and rejects `../`, absolute paths, and symlinks.
- **Zip-Bomb Guard:** Enforces a strict 2 GiB total extraction limit.
- **Executable Blocking:** Rejects `.exe`, `.bat`, `.cmd`, `.ps1`, `.vbs`, `.js`, `.scr`, `.com`, and `.msi` payloads inside mod archives.
- **SHA-256 Integrity Manifest:** Stores SHA-256 hashes for every installed mod file.
- **Proxy DLL Conflict Guard:** Scans game binary directories for overlapping loader DLLs (`version.dll`, `dwmapi.dll`, `dsound.dll`, `dinput8.dll`).
- **Offline-Only:** Zero telemetry, zero external network calls, and zero hardcoded secrets.

## Reporting a Vulnerability
Use GitHub **Private Vulnerability Reporting** under the **Security** tab of `Agent690/ObsidianMM`.
