# ObsidianMM

Obsidian Mod Manager — a planned local-first Windows desktop application for supported offline single-player games, with optional Nexus Mods integration.

**Status: pre-alpha planning. No working application, security certification, CI pass or release binary has been verified.** The prior Python specification and V3.0 launch claims were premature. The proposed implementation is C# / .NET 10 LTS / WPF. V3.3 Smart Automation & Stability scope: seven themes, smart installation, Obsidian Shield, diagnostics and recovery. Review the blueprint before implementation.

- [Development blueprint](docs/DEVELOPMENT_BLUEPRINT.md)
- [Phase-by-phase Codex prompts](docs/CODEX_PHASES.md)
- [Approved UI direction](docs/DESIGN_SYSTEM.md)
- [Security policy](SECURITY.md)
- [Agent instructions](AGENTS.md)

## Scope

V1 starts with Black Myth: Wukong PAK mods and local archive import; supported frameworks and Nexus downloads are added behind separate acceptance gates. Other UE games and Capcom RE Engine are future adapters, not currently supported. No online multiplayer cheating, anti-cheat bypasses, cloud service or telemetry. Network access is optional and purpose-limited to explicit provider operations; local mod operations remain available offline.

## Build

**One-step tool setup:** double-click `setup-dev.bat`, or run `.\tools\setup-dev.ps1`. It installs the .NET 10 SDK, Git, GitHub CLI, PowerShell 7, Windows Terminal, Visual Studio 2026 Community (.NET desktop workload), Claude Code, Node.js LTS and the Codex CLI through winget/npm, and skips anything already installed. Add `-DryRun` to preview first, `-IncludeOptional` for VS Code, Inno Setup and DB Browser for SQLite, or `-SkipVisualStudio` to save about 8–10 GB.

Phase 01 foundation (Windows x64, .NET 10 SDK per `global.json`):

```powershell
dotnet restore ObsidianMM.slnx
dotnet build ObsidianMM.slnx --configuration Release --no-restore
dotnet test ObsidianMM.slnx --configuration Release --no-build
```

`build_exe.bat` runs the same steps plus the startup self-check (`ObsidianMM.exe --self-check`). It does not produce a release package. The current app only starts and shows its foundation status; it has no mod features yet.

## License and references

GPL-3.0-or-later (preserves the existing license grant); see LICENSE and NOTICE.md. [UE MM](https://github.com/KintaroModding/uemodmanager) is a technical reference, not a claim of affiliation. No upstream application code was incorporated in this documentation phase.

Additional specifications: [Smart Mod Engine](docs/SMART_MOD_ENGINE.md), [Threat model](docs/THREAT_MODEL.md), [Compatibility](docs/GAME_COMPATIBILITY.md), [Test plan](docs/TEST_PLAN.md), [Progress](docs/PROGRESS.md).
