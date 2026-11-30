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
> **Pre-alpha. ObsidianMM cannot install mods yet.** The app runs, detects Black Myth: Wukong and lets you choose a theme. Mod installation arrives in later phases, each behind its own tests and review. Nothing in this repository changes game files today.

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
| **Game detection** | Black Myth: Wukong via Steam, Epic or a folder you choose. Detects moved and missing installs and never guesses between two |
| **Mod installation** | Not yet (Phases 06–11) |
| **Nexus Mods** | Not yet (Phases 12–14) |

<table>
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
| 05 | Game detection: Steam, Epic, manual, moved/missing | 🔍 In review |
| 06 | Safe archive extraction and malware screening | ⏳ Next |
| 07–11 | Deployment engine, classification, install modes, lifecycle, first Wukong adapter | Planned |
| 12–14 | Nexus Mods, downloads, updates | Planned |
| 15–19 | Frameworks, profiles, diagnostics, more games, release | Planned |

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
│  ├─ ObsidianMM.Application/     Use cases that orchestrate Core ports
│  ├─ ObsidianMM.Infrastructure/  SQLite, library, DPAPI, ACLs, settings
│  ├─ ObsidianMM.Deployment/      Game-file deployment engine (Phase 07)
│  ├─ ObsidianMM.Games/           Game profiles, validation, Steam/Epic detection
│  ├─ ObsidianMM.Providers/       Mod sources: local import, Nexus Mods (later)
│  └─ ObsidianMM.Desktop/         WPF app: views, view models, themes
├─ tests/
│  ├─ ObsidianMM.Core.Tests/
│  ├─ ObsidianMM.Integration.Tests/   Storage, detection and architecture rules
│  └─ ObsidianMM.Desktop.Tests/
├─ docs/                          Blueprint, design system, threat model, progress
├─ tools/setup-dev.ps1            Developer tool installer (used by setup-dev.bat)
├─ build.bat                      Local build + test + self-check
└─ ObsidianMM.slnx                Solution
```

Layering is enforced by tests. Core never references WPF or packages, and only the deployment coordinator may ever write game files.

## Safety principles

- **Local-first.** No telemetry, no cloud, no account required. Network access will be opt-in and limited to explicit Nexus Mods actions.
- **Nothing happens silently.** Scans are read-only. Every change to a game folder will be previewed, journaled, backed up and reversible.
- **Untrusted input stays untrusted.** Archives, launcher files and metadata are size-bounded and validated. Links, junctions and path tricks are refused. Downloaded code is never executed.
- **No anti-cheat bypasses, no online cheating.** Supported games are offline single-player titles only.
- **Evidence over claims.** Every phase records real CI results in [`docs/PROGRESS.md`](docs/PROGRESS.md). Unverified things are labelled unverified.

## Documentation

| Document | What it covers |
|---|---|
| [Development blueprint](docs/DEVELOPMENT_BLUEPRINT.md) | Architecture, data model, deployment workflow, scope |
| [Design system](docs/DESIGN_SYSTEM.md) | Obsidian Glass UI, tokens, seven themes, accessibility |
| [Smart Mod Engine](docs/SMART_MOD_ENGINE.md) | Detection, classification, install modes, task queue |
| [Threat model](docs/THREAT_MODEL.md) | Obsidian Shield security policies and residual risks |
| [Test plan](docs/TEST_PLAN.md) | Acceptance gates for every phase |
| [Game compatibility](docs/GAME_COMPATIBILITY.md) | Supported and candidate games |
| [Phase prompts](docs/CODEX_PHASES.md) | The 20-phase roadmap |
| [Progress ledger](docs/PROGRESS.md) | Evidence, commands and results for each phase |

## Contributing and security

- Read [CONTRIBUTING.md](CONTRIBUTING.md) and [AGENTS.md](AGENTS.md) before opening a pull request.
- Report vulnerabilities privately as described in [SECURITY.md](SECURITY.md).

## License

[GPL-3.0-or-later](LICENSE). Third-party notices are in [NOTICE.md](NOTICE.md). [UE MM](https://github.com/KintaroModding/uemodmanager) is an architectural reference only; no affiliation and no reused code. ObsidianMM is not affiliated with or endorsed by Nexus Mods or any game publisher.
