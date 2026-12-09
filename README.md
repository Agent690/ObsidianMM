<div align="center">

# ObsidianMM

**Obsidian Mod Manager**: a local-first, safety-first mod manager for offline single-player PC games on Windows.

[![CI](https://github.com/Agent690/ObsidianMM/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/Agent690/ObsidianMM/actions/workflows/ci.yml)
![Status: pre-alpha](https://img.shields.io/badge/status-pre--alpha-orange)
![.NET 10](https://img.shields.io/badge/.NET-10%20LTS-512BD4)
![Platform: Windows x64](https://img.shields.io/badge/platform-Windows%20x64-0078D4)
[![License: GPL-3.0-or-later](https://img.shields.io/badge/license-GPL--3.0--or--later-blue)](LICENSE)

<img src="docs/images/settings-themes.png" alt="ObsidianMM Settings page with theme previews in Imperial Gold" width="860">

</div>

> [!IMPORTANT]
> **Pre-alpha.** Owner diagnostics record installation and lifecycle operations on a real Black Myth: Wukong installation. Confirmation that a mod loads in game and full Windows release validation are pending. The only published build (pre-alpha build 1, 2 December 2026) does not include the December fixes listed in the [changelog](CHANGELOG.md). [Smoke test](docs/guides/SMOKE_TEST_WUKONG.md) · [Release checklist](docs/stabilization/RELEASE_CHECKLIST.md)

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
| **App** | Ten pages, keyboard navigation, <kbd>Ctrl</kbd>+<kbd>K</kbd> command palette, task panel, eight themes with automated WCAG 2.2 AA text contrast checks, and a reduced-effects mode |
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
| Black Myth: Wukong | Adapter bundled; PAK and IoStore mods, UE4SS and CSharpLoader. **Owner diagnostics show mod operations. In-game confirmation pending.** |
| Stellar Blade | Adapter bundled; PAK and IoStore mods only. **Tested on synthetic folders only** |
| Others | Not supported; candidates are listed in [GAME_COMPATIBILITY.md](docs/GAME_COMPATIBILITY.md) |

**Known limitations:**
- The Wukong in-game smoke test, clean consumer Windows installation checks and reference-PC measurements are pending.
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
| S07 | Distribution and installer repairs | ✅ Merged · ⏸ production signing |
| S08 | Logo and eighth theme | ✅ Merged |
| S09 | Performance | ✅ Merged · ⏸ measurement on the reference PC (owner) |
| S10 | Real-world testing | ⏸ Partial Wukong diagnostics recorded. Formal smoke test and Windows install checks pending. |
| S11 | Independent final audit | Not started |

**December 2026 fixes:** a review of the whole app found defects in starting a second copy, network time-outs, security levels after install, crash consistency, transaction numbers after a database restore, the Reinstall preview, and edge inputs (one game folder added twice, a stalled link hand-over). They are fixed and merged, each with a test written first: BUG-029 to BUG-034 and BUG-036 to BUG-041 in the [bug tracker](docs/stabilization/BUG_TRACKER.md), and section 11 of the [security audit](docs/stabilization/SECURITY_AUDIT.md).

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
│     ├─ Themes/                  Control styles and eight themes
│     ├─ Platform/                Windows adapters: file dialogs, nxm protocol, single instance
│     └─ Harness/                 CI-only self-check, screenshots and measurements on synthetic fixtures
├─ tests/
│  ├─ ObsidianMM.Core.Tests/
│  ├─ ObsidianMM.Integration.Tests/   Storage, archives, deployment, crash recovery, Nexus (mocked)
│  └─ ObsidianMM.Desktop.Tests/
├─ docs/                          Architecture, specs, release policy, stabilization track (index: docs/README.md)
├─ installer/                     Inno Setup script and WiX MSI source
├─ branding/                      Current icon artwork and archived placeholders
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
| [Design system](docs/DESIGN_SYSTEM.md) | Obsidian Glass UI, tokens, eight themes, accessibility |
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
