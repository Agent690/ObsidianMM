<div align="center">

# ObsidianMM

A local-first Windows mod manager for offline single-player PC games. Preview file changes, manage mod profiles, and back up saves.

[![CI](https://github.com/Agent690/ObsidianMM/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/Agent690/ObsidianMM/actions/workflows/ci.yml)
![Status: pre-alpha](https://img.shields.io/badge/status-pre--alpha-orange)
![.NET 10](https://img.shields.io/badge/.NET-10%20LTS-512BD4)
![Platform: Windows x64](https://img.shields.io/badge/platform-Windows%20x64-0078D4)
[![License: GPL-3.0-or-later](https://img.shields.io/badge/license-GPL--3.0--or--later-blue)](LICENSE)

[Get the Windows pre-alpha](#install-the-windows-pre-alpha) · [User guide](docs/guides/USER_GUIDE.md) · [Release readiness](docs/stabilization/RELEASE_CHECKLIST.md)

<img src="docs/images/settings-themes.png" alt="ObsidianMM Settings page with theme previews in Imperial Gold" width="860">

</div>

> [!IMPORTANT]
> **Testing release.** The public Windows download is unsigned pre-alpha build 1 from 2 December 2026. Later fixes and UI changes are listed under [Unreleased](CHANGELOG.md#unreleased). The owner reported five working Wukong mods. See [merged changes and CI results](docs/stabilization/CURRENT_STATUS.md#merged-vnext-changes) before comparing a local install with the source. Consumer Windows validation is pending. See the [current status](docs/stabilization/CURRENT_STATUS.md).

## Contents

- [What it does](#what-it-does)
- [Install the Windows pre-alpha](#install-the-windows-pre-alpha)
- [Try a local mod](#try-a-local-mod)
- [Build from source](#build-from-source)
- [Requirements and limitations](#requirements-and-limitations)
- [Safety principles](#safety-principles)
- [Project status](#project-status)
- [Repository layout](#repository-layout)
- [Documentation](#documentation)
- [Contributing and security](#contributing-and-security)
- [License](#license)

## What it does

- Detect Black Myth: Wukong and Stellar Blade installations from Steam, Epic, or a folder you choose.
- Inspect ZIP, 7z, and RAR archives and preview exact file changes before installation.
- Manage mods and profiles with journaled deployment, backups, repair, undo, and Vanilla Mode.
- Check file health with Mod Doctor, back up saves, and export redacted diagnostics.
- Connect to Nexus Mods with a personal API key for downloads and optional update checks. Provider behavior has been tested with simulated responses.
- Navigate with the keyboard and command palette, and choose from nine themes.

### Screenshots

These screenshots show CI test fixtures.

<table>
  <tr>
    <td><img src="docs/images/profiles.png" alt="Profiles page with three profiles, Last Known Good and one mod relationship (test fixture)"></td>
    <td><img src="docs/images/frameworks.png" alt="Frameworks page with UE4SS installed and CSharpLoader not installed (test fixture)"></td>
  </tr>
  <tr>
    <td align="center"><sub>Profiles (CI test fixture)</sub></td>
    <td align="center"><sub>Frameworks (CI test fixture, synthetic stand-in files)</sub></td>
  </tr>
  <tr>
    <td><img src="docs/images/games.png" alt="Games page after adding a detected Black Myth: Wukong install (test fixture)"></td>
    <td><img src="docs/images/command-palette.png" alt="Command palette open with navigation commands"></td>
  </tr>
  <tr>
    <td align="center"><sub>Games page (CI test fixture, not a real install)</sub></td>
    <td align="center"><sub>Ctrl+K command palette</sub></td>
  </tr>
</table>

## Install the Windows pre-alpha

[⬇️ Download the Windows x64 installer](https://github.com/Agent690/ObsidianMM/releases/download/v0.1.0-prealpha-build.1/ObsidianMM-Setup-x64.exe) for **pre-alpha build 1**, the only published test release (2 December 2026). The [release page](https://github.com/Agent690/ObsidianMM/releases/tag/v0.1.0-prealpha-build.1) includes the ZIP, MSI, checksums, SBOM and licence notices.

> [!NOTE]
> Build 1 was made before the fixes under **Unreleased** in [CHANGELOG.md](CHANGELOG.md). Those reach users with the next published build.

| Package | Use it for |
|---|---|
| `ObsidianMM-Setup-x64.exe` | **Recommended.** One-click, per-user install: Start menu shortcut, no administrator rights, uninstall from Settings → Apps |
| `ObsidianMM-x64.zip` | The same app without an installer: unpack and run. It still keeps its data in `%LOCALAPPDATA%\ObsidianMM` |
| `ObsidianMM-Setup-x64.msi` | Optional per-user MSI for managed deployment |

1. Download the installer and `SHA256SUMS.txt` from the same GitHub release. Continue only if the installer hash matches the entry in the checksum file.
   ```powershell
   Get-FileHash .\ObsidianMM-Setup-x64.exe -Algorithm SHA256
   ```
2. Run the installer and open **ObsidianMM** from the Start menu. The public build is unsigned, so Windows SmartScreen may warn.
3. To uninstall, use **Windows Settings → Apps**. Your library, backups and settings stay in `%LOCALAPPDATA%\ObsidianMM`.

Newer commits can be tested through [GitHub Actions](https://github.com/Agent690/ObsidianMM/actions/workflows/ci.yml). Sign in, open a successful run for the commit you want, and download the **ObsidianMM** artifact while it is available. These artifacts are CI test builds.

## Try a local mod

1. Open **Games**, add your installation, and select **Use this game**.
2. In **My Mods**, preview and run the **Game verification** check. Installs stay in preview mode until the check passes for the current game build.
3. Choose **Check a mod archive…**, select a `.zip`, `.7z`, or `.rar`, and review the proposed file changes before approving a **Safe Install**. [User guide](docs/guides/USER_GUIDE.md)

## Build from source

**Requirements:** Windows 10 or 11 (x64), plus the .NET 10 SDK pinned in [`global.json`](global.json).

1. **Get the source.** Clone the repository with Git, or download and extract its source ZIP from the **Code** menu.
   ```powershell
   git clone https://github.com/Agent690/ObsidianMM.git
   cd ObsidianMM
   ```
2. **Install the tools.** From the repository folder, run [`setup-dev.bat`](setup-dev.bat) to install missing Windows development tools. Use `setup-dev.bat -DryRun` to preview.
3. **Build and test.** Run [`build.bat`](build.bat) to restore packages, build in Release, run all tests, and run the startup self-check.
4. **Run** `src\ObsidianMM.Desktop\bin\Release\net10.0-windows\ObsidianMM.exe`.

The same steps by hand:

```powershell
dotnet restore ObsidianMM.slnx --locked-mode
dotnet build ObsidianMM.slnx -c Release --no-restore
dotnet test ObsidianMM.slnx -c Release --no-build
```

App data lives in `%LOCALAPPDATA%\ObsidianMM` (`State`, `Library` and `appearance.json`).

## Requirements and limitations

**Requirements:** Windows 10 or 11, 64-bit; one of the supported games below. No administrator rights, no account, no
internet connection unless you use Nexus Mods.

| Game | Status |
|---|---|
| Black Myth: Wukong | Adapter bundled; PAK and IoStore mods, UE4SS and CSharpLoader. **Owner reported working gameplay with a mod on Steam build `21393610`.** |
| Stellar Blade | Adapter bundled; PAK and IoStore mods only. **Tested on synthetic folders only** |
| Others | Not supported; candidates are listed in [GAME_COMPATIBILITY.md](docs/GAME_COMPATIBILITY.md) |

**Known limitations:**
- The full Wukong smoke checklist and consumer Windows installation/upgrade checks are pending. Reference-PC performance and the physical DPI sweep passed on earlier tested builds; final-candidate confirmation remains open.
- Builds are unsigned, so SmartScreen warns; there are no automatic updates.
- Nexus Mods needs your personal API key; the app isn't registered with Nexus Mods yet.
- No independent security review yet (stabilization phase S11).
- Archive unpacking runs in a low-integrity worker with process and memory limits. The worker can still read files accessible to the user and use the network. Defender is the supported malware scanner. See [security audit](docs/stabilization/SECURITY_AUDIT.md), section 10.

## Safety principles

- **Local-first.** No telemetry, no cloud, no account required. Nexus Mods access is opt-in. Framework release checks and downloads use GitHub when requested.
- **Nothing happens silently.** Scans are read-only. Every change to a game folder is previewed, journaled, backed up and reversible.
- **Code needs consent.** Frameworks and code mods install only in exact known layouts, after the framework folder check, with a separate consent each time. ObsidianMM never runs them.
- **Untrusted input stays untrusted.** Archives, launcher files and metadata are size-bounded and validated. Links, junctions and path tricks are refused. Downloaded code is never executed.
- **No anti-cheat bypasses, no online cheating.** Supported games are offline single-player titles only.
- **Evidence over claims.** Every change records its real CI results; anything not verified is labelled as such.

## Project status

For contributors, start with the [documentation index](docs/README.md) and [adapter and compatibility rules](docs/ARCHITECTURE.md#adapter-and-compatibility-rules).

The original feature phases 00–19 are recorded in the [phase roadmap](docs/CODEX_PHASES.md) and [progress ledger](docs/history/PROGRESS.md). Start with the [current status](docs/stabilization/CURRENT_STATUS.md) for separate build, CI, owner-PC and release evidence. The [release checklist](docs/stabilization/RELEASE_CHECKLIST.md) tracks remaining stabilization gates; the current stable release decision is HOLD.

## Repository layout

| Path | Contents |
|---|---|
| [`src/`](src/) | Seven .NET projects, including the WPF desktop app, deployment engine, and provider integrations |
| [`tests/`](tests/) | Core, Desktop, and Integration tests |
| [`docs/`](docs/) | User guides, architecture, release policy, and stabilization evidence |
| [`installer/`](installer/) | Inno Setup and WiX installer source |
| [`branding/`](branding/) | App artwork and branding history |
| [`tools/`](tools/) | Developer setup, documentation checks, and release tooling |
| [`.github/`](.github/) | GitHub Actions, contribution templates, and repository automation |

The [architecture guide](docs/ARCHITECTURE.md) covers project boundaries and recipes for extending the app.

## Documentation

- [Documentation index](docs/README.md)
- [User guide](docs/guides/USER_GUIDE.md) and [game compatibility](docs/GAME_COMPATIBILITY.md)
- [Architecture](docs/ARCHITECTURE.md), [design system](docs/DESIGN_SYSTEM.md), and [threat model](docs/THREAT_MODEL.md)
- [Release policy](docs/RELEASE.md) and [release checklist](docs/stabilization/RELEASE_CHECKLIST.md)

## Contributing and security

- **Help:** see [SUPPORT.md](SUPPORT.md).
- **Contributing:** read [CONTRIBUTING.md](CONTRIBUTING.md) before opening a pull request. Coding agents follow [AGENTS.md](AGENTS.md); how agents and the owner work together is in [docs/development/](docs/development/AGENT_WORKFLOW.md).
- **Bugs and ideas:** open an issue with the bug report or feature request form.
- **Security problems:** report them privately as described in [SECURITY.md](SECURITY.md), never in a public issue.

## License

ObsidianMM is free software under [GPL-3.0-or-later](LICENSE). Third-party notices are in [NOTICE.md](NOTICE.md).

[UE MM](https://github.com/KintaroModding/uemodmanager) was an architectural reference only: no affiliation and no reused code. ObsidianMM is not affiliated with or endorsed by Nexus Mods or any game publisher.
