# Changelog

All notable changes are listed here. Entries describe merged, tested work only; evidence for each phase is in [docs/PROGRESS.md](docs/PROGRESS.md). No version has been released.

## Unreleased

### Repository
- Clearer README with screenshots, roadmap and repository layout; docs index; issue and PR templates; Dependabot; CODEOWNERS; `.gitattributes`.
- `build_exe.bat` renamed to `build.bat` (it builds and tests; it never produced an exe). `.gitignore` is now .NET-only.
- CI actions moved off deprecated Node.js 20 (checkout v5, setup-dotnet v5, upload-artifact v6).

### Phase 12 — Nexus Mods (live check pending)
- Opt-in connection with your personal API key, checked with Nexus Mods and stored with DPAPI. Requests identify ObsidianMM as the API Acceptable Use Policy requires, respect rate limits and never follow redirects.
- Strict nxm:// link parsing, an opt-in per-user link handler and single-instance hand-off.
- HTTPS-only downloads from Nexus CDN hosts, with resume and size limits, into the library; finished downloads go to My Mods for checking.
- Tested with simulated Nexus responses only.

### Phase 11 — Wukong verification (real-game smoke test pending)
- Per-PC verification check: backs up `~mods`, writes and removes a probe file through the deployment pipeline, and proves nothing else changed. The result is bound to the game build.
- Full local workflow tested on a copy of the Wukong folder layout. Owner smoke-test guide added.

### Phase 10 — Lifecycle
- Enable, disable, uninstall, reinstall, repair (changed files backed up first), bulk actions with per-mod results, Vanilla Mode and undo. Schema v2.

### Phase 09 — Installation
- Safe Install, Smart Auto (opt-in, scoped rules) and Advanced Manual; mandatory blockers in every mode; exact plan approval bound to plan, archive, game build and settings; dry run for unverified games.

### Phase 08 — Classification
- PAK and IoStore recognition, options, refusal of code mods, conflict scan and dependency checks.

### Phase 07 — Deployment engine
- Journaled transactions with verified copies, backups, file ownership, link checks, game-running and stale-plan refusal, and crash recovery tested at every fault point.

### Phase 06 — Archives
- ZIP, 7z and RAR staging with path, size, count and ratio limits; blocked file types; Microsoft Defender scan; nothing is executed.

### Phase 05 — Game detection
- Black Myth: Wukong detection via Steam (registry, `libraryfolders.vdf`, `appmanifest_2358720.acf`), Epic manifests and manual folder selection.
- Install validation (required files, no links or junctions, subfolder root suggestion); bounded KeyValues parser.
- Moved, missing and ambiguous installs are reported and never resolved without confirmation.
- Games page; storage starts with the app.

### Phase 04 — Storage
- SQLite schema v1 (24 tables) with forward-only migrations, pre-migration backup, rollback and downgrade refusal.
- Immutable, content-addressed SHA-256 archive library; private ACL folders; DPAPI secret store; persistent task queue with crash reconciliation.

### Phase 03 — Themes
- Seven themes with live preview, Apply/Cancel/Reset, glow control and reduced effects; WCAG 2.2 AA contrast tested for every theme.
- PerMonitorV2 DPI awareness; CI-rendered screenshot evidence.

### Phase 02 — UI shell
- Ten pages with honest empty states, Ctrl+K command palette, collapsible right panel and task panel.

### Phase 01 — Foundation
- Added the .NET 10 modular solution (`ObsidianMM.slnx`): Core, Application, Infrastructure, Deployment, Games, Providers and the WPF Desktop shell.
- Pinned the SDK (`global.json`) and packages (`Directory.Packages.props`, central management, lock files).
- Added Windows GitHub Actions CI: restore, Release build, format check, tests and a startup self-check.
- Added architecture tests that enforce the layering rules and a startup self-check.
- No mod management features yet. See docs/PROGRESS.md for verified results.

### Phase 00 — Planning baseline
- Corrected premature V3.0 implementation and release claims; no V3.0 binary or CI results verified.
- Proposed Windows C#/.NET 10 WPF architecture in place of the unimplemented Python specification.
- Defined local-first operation and opt-in Nexus Mods networking, approved Obsidian Glass UI, development stages and acceptance gates.
- Disabled the obsolete Python executable builder pending an actual .NET implementation.

