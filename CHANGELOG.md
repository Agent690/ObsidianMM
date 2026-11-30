# Changelog

## Unreleased — Phase 01 foundation (under review)
- Added the .NET 10 modular solution (`ObsidianMM.slnx`): Core, Application, Infrastructure, Deployment, Games, Providers and the WPF Desktop shell.
- Pinned the SDK (`global.json`) and packages (`Directory.Packages.props`, central management, lock files).
- Added Windows GitHub Actions CI: restore, Release build, format check, tests and a startup self-check.
- Added architecture tests that enforce the layering rules and a startup self-check.
- No mod management features yet. See docs/PROGRESS.md for verified results.

## Unreleased — planning baseline
- Corrected premature V3.0 implementation and release claims; no V3.0 binary or CI results verified.
- Proposed Windows C#/.NET 10 WPF architecture in place of the unimplemented Python specification.
- Defined local-first operation and opt-in Nexus Mods networking, approved Obsidian Glass UI, development stages and acceptance gates.
- Disabled the obsolete Python executable builder pending an actual .NET implementation.

Future entries must identify implemented and tested changes only. No version is released by this entry.
