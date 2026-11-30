# V3.3 progress ledger
Phase 00: documentation prepared for review; owner merged PR #2 (commit d55b0a2). Earlier V1 planning PR merged. No application build, security tests, live game tests or Nexus registration verified at that point.

## Phase 01 — Foundation
Branch: `feature/phase-01-foundation`. Status: **PASS pending owner review** (CI evidence below; not merged).

### Implemented
- `ObsidianMM.slnx` with `src/ObsidianMM.{Core,Application,Infrastructure,Deployment,Games,Providers,Desktop}` and `tests/ObsidianMM.{Core,Integration}.Tests`, following blueprint section 3. Infrastructure, Deployment, Games and Providers hold only assembly markers until their phases.
- `global.json` pins SDK 10.0.100 with `latestPatch` roll-forward (CI resolved 10.0.115). `Directory.Packages.props` pins all packages centrally with transitive pinning; `packages.lock.json` committed per project, CI restores with `--locked-mode`.
- `Directory.Build.props`: nullable, warnings as errors, analyzers (`AnalysisLevel` latest), code style enforced in build, deterministic, x64.
- WPF Desktop composition root (Microsoft.Extensions.DependencyInjection with build-time validation), Obsidian Cyan token dictionary and a startup window that states no mod features are available.
- `ObsidianMM.exe --self-check`: composes services, resolves the shell, exits 0/1 without showing UI. Performs no filesystem, network or game operations.
- `.github/workflows/ci.yml` on `windows-latest`: restore (locked), Release build, `dotnet format --verify-no-changes`, tests, self-check, test-result upload.
- `build_exe.bat` now runs restore/build/test/self-check (no packaging). README build section, CHANGELOG and NOTICE (package licenses) updated.

### Commands (CI, windows-latest)
```
dotnet restore ObsidianMM.slnx --locked-mode
dotnet build ObsidianMM.slnx --configuration Release --no-restore
dotnet format ObsidianMM.slnx --verify-no-changes --no-restore
dotnet test ObsidianMM.slnx --configuration Release --no-build
ObsidianMM.exe --self-check
```

### Results
- Run 46402914901 (commit a48cd75, unlocked restore because lock files did not exist yet): build succeeded, 0 warnings, 0 errors; format check passed; tests 20 passed / 0 failed / 0 skipped (Integration.Tests 14, Core.Tests 6); self-check exit code 0.
- Run 46403310104: same results; generated lock files emitted to the log and committed in the following commit.
- Run 46403863959 (commit 78392ea, **locked-mode restore**): build succeeded, 0 warnings, 0 errors; format check passed; tests 20 passed / 0 failed / 0 skipped; self-check exit code 0.

### Developer tool setup (added on request)
- `setup-dev.bat` / `tools/setup-dev.ps1`: one-step winget/npm install of the .NET 10 SDK, Git, GitHub CLI, PowerShell 7, Windows Terminal, Visual Studio 2026 Community (.NET desktop workload), Node.js LTS, Claude Code and Codex CLI; `-IncludeOptional` adds VS Code, Inno Setup and DB Browser for SQLite. Skips installed tools; `-DryRun` previews.
- Run 46405339892: PSScriptAnalyzer lint passed; dry run passed on PowerShell 7 and Windows PowerShell 5.1, with real winget detection on the runner (e.g. Git detected as installed, .NET 10 SDK planned). A full non-dry install has **not** been run on a real PC.

### Not verified / risks
- Build was not run in the authoring workspace (no .NET SDK or NuGet access there); all evidence is from GitHub Actions Windows runners.
- No interactive UI review, DPI/contrast or performance measurement yet (Phases 02–03).
- No secret, dependency-vulnerability or license scanning in CI yet; SBOM is a Phase 19 gate.
- Self-check runs on a CI runner desktop session; not yet tried on a clean user machine.

## Phase 02 — UI shell
Branch: `feature/phase-02-ui-shell`. Status: **PASS pending owner review** for automated gates; **HOLD** on visual/accessibility review, which needs a person on Windows.

### Implemented
- `Navigation/PageCatalog.cs`: the ten approved pages (Overview, Games, My Mods, Nexus Mods, Downloads, Frameworks, Profiles, Backups, Diagnostics, Settings), each with an honest empty state and the phase that makes it functional. No other main pages.
- `ShellViewModel`: navigation, always-visible game context bar ("No game selected", "No profile", "Game status unknown"), right rail with user toggle and automatic collapse below 1200 px width.
- `CommandPaletteViewModel`: Ctrl+K palette with multi-word filtering over titles, categories and keywords. Arrow keys move, Enter runs and Esc closes. It lists only working commands (page navigation, right panel toggle).
- `TaskCenterViewModel`: task panel bound to an empty queue using the SMART_MOD_ENGINE task states. There is no sample data; the persistent engine arrives in Phases 04/07.
- `Themes/Controls.xaml`: shared styles (accent focus visual, glass panel at 80% opacity with no blur, navigation list, subtle button, chips, palette). All brushes use DynamicResource ready for Phase 03 palettes.
- Accessibility: AutomationProperties names on navigation, buttons, panels and palette. Heading levels on page titles. Visible focus outline. Selection shown with an accent bar plus bold text, not colour alone. Keyboard navigation in the list and palette.
- `--self-check` now shows the shell off-screen, renders every page and the palette, verifies the right rail collapses at 1000 px, then exits.
- New `tests/ObsidianMM.Desktop.Tests` (net10.0-windows).

### Results (CI, windows-latest)
- Run 46407927477 (commit for Phase 02, unlocked restore for the new test project only): build 0 warnings / 0 errors; format check passed; tests 44 passed / 0 failed / 0 skipped (Desktop.Tests 24, Integration.Tests 14, Core.Tests 6); self-check exit code 0.
- Run 46408317902 (**locked-mode restore**, all lock files committed): same results, 44 passed / 0 failed, self-check exit code 0.

### Not verified / risks
- No human has looked at the UI yet. Layout at 1280x720 / 1920x1080 / 2560x1440, 100–200% DPI scaling, WCAG contrast measurements and screen-reader behaviour need a Windows review before this gate is fully met.
- Icon glyphs rely on Segoe Fluent Icons (Windows 11) with Segoe MDL2 Assets fallback (Windows 10); not visually checked.
- GitHub Actions warns that actions/checkout, setup-dotnet and upload-artifact v4 target deprecated Node.js 20; bump in a follow-up.

Phases 03–19: NOT STARTED.
