<div align="center">

# ObsidianMM

**Obsidian Mod Manager**: a local-first, safety-first mod manager for offline single-player PC games on Windows.

[![CI](https://github.com/Agent690/ObsidianMM/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/Agent690/ObsidianMM/actions/workflows/ci.yml)
![Status: pre-alpha](https://img.shields.io/badge/status-pre--alpha-orange)
![.NET 10](https://img.shields.io/badge/.NET-10%20LTS-512BD4)
![Platform: Windows x64](https://img.shields.io/badge/platform-Windows%20x64-0078D4)
[![License: GPL-3.0-or-later](https://img.shields.io/badge/license-GPL--3.0--or--later-blue)](LICENSE)

<img src="docs/images/settings-themes.png" alt="ObsidianMM Settings page showing the seven theme cards in the Imperial Gold theme" width="860">

</div>

> [!IMPORTANT]
> **Pre-alpha, not yet tested on a real game.** ObsidianMM can check, install and manage PAK mods, UE4SS and CSharpLoader for Black Myth: Wukong, keep several profiles, and download and update from Nexus Mods with your own API key. Every step has been tested only on throwaway copies of the game's folder layout. Your game folder changes only after you run the verification check on your PC and approve each change. The first real-game smoke test is still pending ([guide](docs/SMOKE_TEST_WUKONG.md)).

## Contents

- [What works today](#what-works-today)
- [Roadmap](#roadmap)
- [Getting started](#getting-started)
- [Repository layout](#repository-layout)
- [Safety principles](#safety-principles)
- [Documentation](#documentation)
- [Contributing and security](#contributing-and-security)
- [License](#license)

## What works today

| Area | Status |
|---|---|
| **App shell** | Ten pages, keyboard navigation, <kbd>Ctrl</kbd>+<kbd>K</kbd> command palette, task panel, honest empty states |
| **Themes** | Seven palettes with live preview, glow control and reduced-effects mode. Every theme is contrast-tested to WCAG 2.2 AA |
| **Storage** | SQLite with safe migrations, immutable SHA-256 mod library, private folders, DPAPI-encrypted secrets, crash-safe task queue |
| **Game detection** | Black Myth: Wukong and Stellar Blade via Steam, Epic or a folder you choose; choose which game you are working on. Detects moved and missing installs and never guesses between two |
| **Archive checking** | ZIP, 7z and RAR unpacked into a private folder, with safety limits and a Microsoft Defender scan, then classified (PAK/IoStore, options, frameworks and their mods in known layouts only) |
| **Installing** | Exact plan preview and approval; Safe Install, opt-in Smart Auto and Advanced Manual modes; journaled, crash-safe deployment with backups and file ownership |
| **Managing mods** | Enable, disable, uninstall, reinstall, repair, bulk actions, Vanilla Mode and undo |
| **Real game** | Off until the per-PC verification check passes on the current game build; the real-game smoke test is still pending |
| **Nexus Mods** | Opt-in with your personal API key; "Mod Manager Download" links; resumable downloads into the library (tested only with simulated Nexus responses so far) |
| **Downloads** | Persistent queue with retries, rate-limit waits and validated resume; optional watched download folders (finished archives are copied, never moved) |
| **Updates** | Version per mod, pins, opt-in update checks (off by default), new versions added disabled, previewed version switch with rollback, compatibility notes per game build |
| **Frameworks** | UE4SS and CSharpLoader plus their Lua, C++ and C# mods, in exact known layouts only; separate consent for code; never auto-approved; dependency order and undo |
| **Profiles** | Several setups per game, test profiles with "Go back", Last Known Good, "needs/conflicts" relationships (cycles refused), metadata-only export/import |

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

## Roadmap

Development follows 20 reviewed phases ([full list](docs/CODEX_PHASES.md), [evidence ledger](docs/PROGRESS.md)).

| Phase | Scope | State |
|---|---|---|
| 00 | Planning and blueprint | ✅ Merged |
| 01 | .NET 10 solution, pinned dependencies, Windows CI | ✅ Merged |
| 02 | UI shell: ten pages, command palette, task panel | ✅ Merged |
| 03 | Seven themes, live preview, contrast evidence | ✅ Merged |
| 04 | Storage: SQLite, immutable library, ACLs, DPAPI, task queue | ✅ Merged |
| 05 | Game detection: Steam, Epic, manual, moved/missing | ✅ Merged |
| 06 | Safe archive extraction and malware screening | ✅ Merged |
| 07 | Deployment engine: journal, backups, ownership, crash recovery | ✅ Merged |
| 08 | Classification, conflicts and dependencies | ✅ Merged |
| 09 | Installation: modes, exact plan approval, dry run | ✅ Merged |
| 10 | Lifecycle: enable/disable/uninstall/repair, Vanilla Mode, undo | ✅ Merged |
| 11 | Wukong verification check and full local workflow | ✅ Merged · ⏸ real-game smoke test pending |
| 12 | Nexus Mods: opt-in account, nxm links, safe downloads | ✅ Merged · ⏸ live check pending |
| 13 | Download queue and watched download folders | ✅ Merged · ⏸ real browser check pending |
| 14 | Updates: versions, pins, opt-in checks, version switch and rollback | ✅ Merged · ⏸ live check pending |
| 15 | Frameworks: UE4SS and CSharpLoader with consent and rollback | ✅ Merged · ⏸ real-game check pending |
| 16 | Profiles: switching, test profiles, Last Known Good, export/import | ✅ Merged |
| 17 | Diagnostics: Mod Doctor, save snapshots, storage, pre-launch checks | ✅ Merged |
| 18 | Second game: Stellar Blade (fixture-tested), choosing the game in use | ✅ Merged · ⏸ real-game check optional |
| 19 | Release candidate: unsigned package, SBOM, licence review, scans, clean-install test ([audit](docs/RELEASE_AUDIT.md)) | In review · ⏸ owner gates |

## Trying it out

Every CI run builds an **unsigned** test version, but nothing has been released yet. Open the latest green run on `main` under Actions and download the `ObsidianMM` artifact. Inside are three packages of the same build, plus `README.txt`, checksums, the SBOM and licences:
- `ObsidianMM-Setup-x64.exe` (recommended): one-click, per-user install with a Start menu shortcut, no administrator rights, and uninstall from Settings → Apps;
- `ObsidianMM-x64.zip`: the same app, portable;
- `ObsidianMM-Setup-x64.msi`: an optional per-user MSI for managed deployment.

Use one installation at a time: the setup and the MSI each refuse to install over the other. Uninstalling keeps your data and backups in `%LOCALAPPDATA%\ObsidianMM`. The icon is a placeholder until the final logo arrives.

Windows SmartScreen will warn because the files aren't signed: choose **More info → Run anyway**. Check the SHA-256 against `SHA256SUMS.txt` first. Your game folders change only after the verification check and your approval.

## Getting started

**Requirements:** Windows 10 or 11 (x64), plus the .NET 10 SDK pinned in [`global.json`](global.json).

1. **Install the tools.** Double-click [`setup-dev.bat`](setup-dev.bat). It uses winget to install the .NET 10 SDK, Git, GitHub CLI, PowerShell 7, Windows Terminal and Visual Studio 2026 (.NET desktop workload), and skips anything you already have. Run `setup-dev.bat -DryRun` first to preview, or `-SkipVisualStudio` to save about 8–10 GB.
2. **Clone and build.**
   ```powershell
   git clone https://github.com/Agent690/ObsidianMM.git
   cd ObsidianMM
   .\build.bat
   ```
   `build.bat` restores, builds in Release, runs all tests and the startup self-check. It does not create a release package.
3. **Run.** `src\ObsidianMM.Desktop\bin\Release\net10.0-windows\ObsidianMM.exe`

Equivalent commands:

```powershell
dotnet restore ObsidianMM.slnx
dotnet build ObsidianMM.slnx -c Release --no-restore
dotnet test ObsidianMM.slnx -c Release --no-build
```

App data lives in `%LOCALAPPDATA%\ObsidianMM` (`State`, `Library` and `appearance.json`).

## Repository layout

```text
ObsidianMM/
├─ src/
│  ├─ ObsidianMM.Core/            Domain models, ports and policies (no WPF, no I/O)
│  ├─ ObsidianMM.Application/     Startup self-check (reserved for use cases)
│  ├─ ObsidianMM.Infrastructure/  SQLite, library, DPAPI, ACLs, settings
│  ├─ ObsidianMM.Deployment/      Deployment engine, install, lifecycle, verification, profiles
│  ├─ ObsidianMM.Games/           Game profiles (one class per game in Profiles/), validation, Steam/Epic detection
│  ├─ ObsidianMM.Providers/       Nexus Mods API client, nxm links, download queue, update checks
│  └─ ObsidianMM.Desktop/         WPF app
│     ├─ Composition/             Dependency wiring, one *Services.cs file per area
│     ├─ Views/                   One XAML view per page (MyModsView, ProfilesView, …)
│     ├─ ViewModels/              Page view models (no WPF types; fully unit-tested)
│     ├─ Themes/                  Control styles and the seven palettes
│     ├─ Platform/                Windows adapters: file dialogs, nxm protocol, single instance
│     └─ Harness/                 CI-only self-check and screenshot run on synthetic fixtures
├─ tests/
│  ├─ ObsidianMM.Core.Tests/
│  ├─ ObsidianMM.Integration.Tests/   Storage, archives, deployment, crash recovery, Nexus (mocked)
│  └─ ObsidianMM.Desktop.Tests/
├─ docs/                          Architecture, specs, release policy, stabilization track (index: docs/README.md)
├─ installer/                     Inno Setup script and WiX MSI source
├─ branding/                      Icon source (placeholder until the final logo)
├─ tools/                         dev/ (setup, doc-link check) and release/ (packaging, signing, install tests); see tools/README.md
├─ build.bat                      Local build + test + self-check
└─ ObsidianMM.slnx                Solution
```

Layering is enforced by tests. Core never references WPF or packages, and only the deployment coordinator may ever write game files. [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md) explains the layers and has step-by-step recipes for adding a game, a page, a setting, a database change or a provider.

## Safety principles

- **Local-first.** No telemetry, no cloud, no account required. Network access is opt-in and limited to explicit Nexus Mods actions.
- **Nothing happens silently.** Scans are read-only. Every change to a game folder is previewed, journaled, backed up and reversible.
- **Code needs consent.** Frameworks and code mods install only in exact known layouts, after the framework folder check, with a separate consent each time. ObsidianMM never runs them.
- **Untrusted input stays untrusted.** Archives, launcher files and metadata are size-bounded and validated. Links, junctions and path tricks are refused. Downloaded code is never executed.
- **No anti-cheat bypasses, no online cheating.** Supported games are offline single-player titles only.
- **Evidence over claims.** Phases 00–19 recorded real CI results in [`docs/PROGRESS.md`](docs/PROGRESS.md); the stabilization track records them in [`docs/stabilization/`](docs/stabilization/HANDOVER.md). Unverified things are labelled unverified.

## Documentation

| Document | What it covers |
|---|---|
| [Documentation index](docs/README.md) | Every document, grouped by purpose |
| [Architecture](docs/ARCHITECTURE.md) | Projects and layering, conventions, recipes for extending the app |
| [Stabilization](docs/stabilization/HANDOVER.md) | Current hardening track (S00–S11): status, bug tracker, decisions, test matrix |
| [Release policy](docs/RELEASE.md) | Packages, signing, the release folder and the owner's steps |
| [Development blueprint](docs/DEVELOPMENT_BLUEPRINT.md) | Architecture, data model, deployment workflow, scope |
| [Design system](docs/DESIGN_SYSTEM.md) | Obsidian Glass UI, tokens, seven themes, accessibility |
| [Smart Mod Engine](docs/SMART_MOD_ENGINE.md) | Detection, classification, install modes, task queue |
| [Threat model](docs/THREAT_MODEL.md) | Obsidian Shield security policies and residual risks |
| [Test plan](docs/TEST_PLAN.md) | Acceptance gates for every phase |
| [Game compatibility](docs/GAME_COMPATIBILITY.md) | Supported and candidate games |
| [Phase prompts](docs/CODEX_PHASES.md) | The 20-phase roadmap |
| [Wukong smoke test](docs/SMOKE_TEST_WUKONG.md) | Step-by-step owner check on a real, backed-up install |
| [Progress ledger](docs/PROGRESS.md) | Evidence, commands and results for each phase |

## Contributing and security

- Read [CONTRIBUTING.md](CONTRIBUTING.md) and [AGENTS.md](AGENTS.md) before opening a pull request.
- Report vulnerabilities privately as described in [SECURITY.md](SECURITY.md).

## License

[GPL-3.0-or-later](LICENSE). Third-party notices are in [NOTICE.md](NOTICE.md). [UE MM](https://github.com/KintaroModding/uemodmanager) is an architectural reference only; no affiliation and no reused code. ObsidianMM is not affiliated with or endorsed by Nexus Mods or any game publisher.
