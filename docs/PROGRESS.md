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

Phases 02–19: NOT STARTED.
