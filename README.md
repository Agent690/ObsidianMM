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
> **Pre-alpha, not yet tested on a real game.** Every feature below has been tested only on throwaway copies of a game's folder layout. Your game folder changes only after you run the verification check on your PC and approve each change. The first real-game smoke test is still pending ([guide](docs/guides/SMOKE_TEST_WUKONG.md)).

## Contents

- [What it does](#what-it-does)
- [Download a test build](#download-a-test-build)
- [Build from source](#build-from-source)
- [Requirements and limitations](#requirements-and-limitations)
- [Safety principles](#safety-principles)
- [Project status](#project-status)
- [Repository layout](#repository-layout)
- [Documentation](#documentation)
- [Contributing and security](#contributing-and-security)
- [License](#license)

## What it does

| Area | What works today |
|---|---|
| **Games** | Black Myth: Wukong and Stellar Blade, found via Steam, Epic or a folder you choose. Detects moved and missing installs and never guesses between two |
| **Checking archives** | ZIP, 7z and RAR unpacked into a private folder with size, memory and time limits and a Microsoft Defender scan, then classified (PAK/IoStore, options, frameworks and their mods in known layouts only) |
| **Installing** | Exact plan preview and approval; Safe Install, opt-in Smart Auto and Advanced Manual modes; journaled, crash-safe deployment with backups and file ownership |
| **Managing mods** | Enable, disable, uninstall, reinstall, repair, bulk actions, Vanilla Mode and undo; search by name, version or archive name |
| **Real game** | Off until the per-PC verification check passes on the current game build |
| **Frameworks** | UE4SS and CSharpLoader plus their Lua, C++ and C# mods, in exact known layouts only; separate consent for code, never auto-approved |
| **Profiles** | Several setups per game, test profiles with "Go back", Last Known Good, "needs/conflicts" relationships, metadata-only export and import |
| **Nexus Mods** | Opt-in with your personal API key; "Mod Manager Download" links; resumable, MD5-verified downloads (tested only with simulated Nexus responses) |
| **Downloads and updates** | Persistent queue with retries and resume; optional watched download folders; opt-in update checks (off by default); new versions added disabled, switched with a preview and rollback |
| **Diagnostics** | Mod Doctor, save snapshots with restore, storage overview, redacted logs and reports |
| **App** | Ten pages, keyboard navigation, <kbd>Ctrl</kbd>+<kbd>K</kbd> command palette, task panel; seven themes, each contrast-tested to WCAG 2.2 AA, with a reduced-effects mode |
| **Storage** | SQLite with safe migrations and a startup integrity check, an immutable SHA-256 mod library, private folders, DPAPI-encrypted secrets |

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

## Download a test build

[⬇️ Download the Windows pre-alpha](https://github.com/Agent690/ObsidianMM/releases) from GitHub Releases. The **unsigned** Windows x64 build is available in three formats, with checksums, an SBOM and licence notices:

| Package | Use it for |
|---|---|
| `ObsidianMM-Setup-x64.exe` | **Recommended.** One-click, per-user install: Start menu shortcut, no administrator rights, uninstall from Settings → Apps |
| `ObsidianMM-x64.zip` | The same app without an installer: unpack and run. It still keeps its data in `%LOCALAPPDATA%\ObsidianMM` |
| `ObsidianMM-Setup-x64.msi` | Optional per-user MSI for managed deployment |

- **Check the file first:** compare its SHA-256 with `SHA256SUMS.txt`.
- **Windows SmartScreen will warn** because the files aren't signed yet. Only continue if you downloaded the file from
  this repository's Releases page and its SHA-256 matches `SHA256SUMS.txt`. If either is not true, delete the file.
- **One installation at a time:** the setup and the MSI each refuse to install over the other.
- **Your data stays:** uninstalling keeps `%LOCALAPPDATA%\ObsidianMM` (library, backups, settings).
- The icon is a placeholder until the final logo arrives.

## Build from source

**Requirements:** Windows 10 or 11 (x64), plus the .NET 10 SDK pinned in [`global.json`](global.json).

1. **Install the tools.** Double-click [`setup-dev.bat`](setup-dev.bat). It uses winget to install the .NET 10 SDK, Git, GitHub CLI, PowerShell 7, Windows Terminal and Visual Studio 2026 (.NET desktop workload), skipping anything you already have. Run `setup-dev.bat -DryRun` to preview, or `-SkipVisualStudio` to save about 8–10 GB.
2. **Clone and build.**
   ```powershell
   git clone https://github.com/Agent690/ObsidianMM.git
   cd ObsidianMM
   .\build.bat
   ```
   `build.bat` restores, builds in Release, and runs all tests and the startup self-check. It doesn't create a release package.
3. **Run** `src\ObsidianMM.Desktop\bin\Release\net10.0-windows\ObsidianMM.exe`.

The same steps by hand:

```powershell
dotnet restore ObsidianMM.slnx
dotnet build ObsidianMM.slnx -c Release --no-restore
dotnet test ObsidianMM.slnx -c Release --no-build
```

App data lives in `%LOCALAPPDATA%\ObsidianMM` (`State`, `Library` and `appearance.json`).

## Requirements and limitations

**Requirements:** Windows 10 or 11, 64-bit; one of the supported games below. No administrator rights, no account, no
internet connection unless you use Nexus Mods.

| Game | Status |
|---|---|
| Black Myth: Wukong | Adapter bundled; PAK and IoStore mods, UE4SS and CSharpLoader. **Tested on synthetic folders only** |
| Stellar Blade | Adapter bundled; PAK and IoStore mods only. **Tested on synthetic folders only** |
| Others | Not supported; candidates are listed in [GAME_COMPATIBILITY.md](docs/GAME_COMPATIBILITY.md) |

**Known limitations:**
- No real-game run yet, and no run on consumer Windows or reference hardware (CI uses Windows Server).
- Builds are unsigned, so SmartScreen warns; there are no automatic updates.
- Nexus Mods needs your personal API key; the app isn't registered with Nexus Mods yet.
- No independent security review yet (stabilization phase S11).
- Archive unpacking runs in a separate, unsandboxed process with the same user rights as the app. A restricted
  worker is in the post-V1 backlog. Defender is the only supported malware scanner. See the residual risks in
  section 10 of the [security audit](docs/stabilization/SECURITY_AUDIT.md).

## Safety principles

- **Local-first.** No telemetry, no cloud, no account required. Network access is opt-in and limited to explicit Nexus Mods actions.
- **Nothing happens silently.** Scans are read-only. Every change to a game folder is previewed, journaled, backed up and reversible.
- **Code needs consent.** Frameworks and code mods install only in exact known layouts, after the framework folder check, with a separate consent each time. ObsidianMM never runs them.
- **Untrusted input stays untrusted.** Archives, launcher files and metadata are size-bounded and validated. Links, junctions and path tricks are refused. Downloaded code is never executed.
- **No anti-cheat bypasses, no online cheating.** Supported games are offline single-player titles only.
- **Evidence over claims.** Every change records its real CI results; anything not verified is labelled as such.

## Project status

**Features (phases 00–19):** all merged. The phase list is in [docs/CODEX_PHASES.md](docs/CODEX_PHASES.md) and the evidence for each in [docs/history/PROGRESS.md](docs/history/PROGRESS.md).

**Stabilization (S00–S11):** hardening before any release. Status, bugs, decisions and test results are in [docs/stabilization/](docs/stabilization/HANDOVER.md).

| Phase | Scope | State |
|---|---|---|
| S00 | Baseline audit | ✅ Merged |
| S01 | Deployment safety | ✅ Merged |
| S02 | Crash recovery | ✅ Merged |
| S03 | Archive security | ✅ Merged |
| S04 | Nexus reliability | ✅ Merged · ⏸ Nexus app registration (owner decision) |
| S05 | Database reliability | ✅ Merged |
| S06 | Mod lifecycle | ✅ Merged |
| S07 | Distribution and installer repairs | ✅ Merged · ⏸ final installer icon (after S08) |
| S08 | Logo and eighth theme | ⏸ Waiting for the owner's logo and theme brief |
| S09 | Performance | ✅ Merged · ⏸ measurement on the reference PC (owner) |
| S10 | Real-world testing | Not started (needs the owner's PC and games) |
| S11 | Independent final audit | Not started |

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
│     └─ Harness/                 CI-only self-check, screenshots and measurements on synthetic fixtures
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

Layering is enforced by tests: Core never references WPF or packages, and only the deployment coordinator writes mod files into game folders. [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md) explains the layers and has step-by-step recipes for adding a game, a page, a setting, a database change or a provider.

## Documentation

| Document | What it covers |
|---|---|
| [Documentation index](docs/README.md) | Every document, grouped by purpose |
| [User guide](docs/guides/USER_GUIDE.md) | How to use ObsidianMM, page by page |
| [Architecture](docs/ARCHITECTURE.md) | Projects and layering, ten diagrams drawn from the code, recipes for extending the app |
| [Stabilization](docs/stabilization/HANDOVER.md) | The current hardening track: status, bug tracker, decisions, test matrix |
| [Release policy](docs/RELEASE.md) | Packages, signing, the release folder and the owner's steps |
| [Development blueprint](docs/DEVELOPMENT_BLUEPRINT.md) | Architecture, data model, deployment workflow, scope |
| [Design system](docs/DESIGN_SYSTEM.md) | Obsidian Glass UI, tokens, seven themes, accessibility |
| [Smart Mod Engine](docs/SMART_MOD_ENGINE.md) | Detection, classification, install modes, task queue |
| [Threat model](docs/THREAT_MODEL.md) | Obsidian Shield security policies and residual risks |
| [Test plan](docs/TEST_PLAN.md) | Acceptance gates for every phase |
| [Game compatibility](docs/GAME_COMPATIBILITY.md) | Supported and candidate games |
| [Wukong smoke test](docs/guides/SMOKE_TEST_WUKONG.md) | Step-by-step owner check on a real, backed-up install |

## Contributing and security

- **Help:** see [SUPPORT.md](SUPPORT.md).
- **Contributing:** read [CONTRIBUTING.md](CONTRIBUTING.md) before opening a pull request. Coding agents follow [AGENTS.md](AGENTS.md); how agents and the owner work together is in [docs/development/](docs/development/AGENT_WORKFLOW.md).
- **Bugs and ideas:** open an issue with the bug report or feature request form.
- **Security problems:** report them privately as described in [SECURITY.md](SECURITY.md), never in a public issue.

## License

ObsidianMM is free software under [GPL-3.0-or-later](LICENSE). Third-party notices are in [NOTICE.md](NOTICE.md).

[UE MM](https://github.com/KintaroModding/uemodmanager) was an architectural reference only: no affiliation and no reused code. ObsidianMM is not affiliated with or endorsed by Nexus Mods or any game publisher.
