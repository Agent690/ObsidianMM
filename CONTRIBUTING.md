# Contributing to ObsidianMM

[Overview](README.md) · [User support](SUPPORT.md) · [Security reports](SECURITY.md) · [GitHub workflow](docs/development/GITHUB_WORKFLOW.md)

## Ways to contribute

| Change | Start here |
|---|---|
| Bug or feature request | [Choose an issue form](https://github.com/Agent690/ObsidianMM/issues/new/choose) |
| Security problem | [Report privately](SECURITY.md#reporting-a-vulnerability) |
| Documentation | Run `pwsh -File tools/dev/test-doc-links.ps1` and check images and heading links separately. |
| Code or tests | Read the [architecture](docs/ARCHITECTURE.md) and [development blueprint](docs/DEVELOPMENT_BLUEPRINT.md). Use temporary fixtures only. |

Before a feature, use the [source module map](src/README.md), [test suite map](tests/README.md) and [scaling checklist](docs/development/SCALING_GUIDE.md) to keep scope and dependencies clear.

Coding agents follow [AGENTS.md](AGENTS.md) and the [agent workflow](docs/development/AGENT_WORKFLOW.md).

## Set up

**Requirements** Windows 10 or 11 (x64), plus the .NET 10 SDK pinned in [`global.json`](global.json).

1. **Get the source.** Clone the repository with Git, or download and extract its source ZIP from the **Code** menu.
   ```powershell
   git clone https://github.com/Agent690/ObsidianMM.git
   cd ObsidianMM
   ```
2. **Install the tools.** From the repository folder, run [`setup-dev.bat`](setup-dev.bat) to install missing Windows development tools. Use `setup-dev.bat -DryRun` to preview.
3. **Build and test.** Run [`build.bat`](build.bat) to restore packages, build in Release, run all tests, and run the startup self-check.
4. **Run** `src\ObsidianMM.Desktop\bin\Release\net10.0-windows\ObsidianMM.exe`.

To run restore, build and tests individually, use PowerShell. The batch script also runs the startup self-check.

```powershell
dotnet restore ObsidianMM.slnx --locked-mode
dotnet build ObsidianMM.slnx -c Release --no-restore
dotnet test ObsidianMM.slnx -c Release --no-build
```

App data lives in `%LOCALAPPDATA%\ObsidianMM` (`State`, `Library` and `appearance.json`).

## Branches and pull requests

- **One phase or one fix per branch**, named `stabilization/sNN-name`, `fix/short-name`, `docs/short-name` or `chore/short-name`. Never commit directly to `main`.
- **Open the pull request against `main`.** CI runs automatically for pull requests into `main`. A pull request into another branch gets no CI unless it is started by hand (Actions → CI → Run workflow).
- **Keep it small and reviewable.** Fill in the [pull request template](.github/PULL_REQUEST_TEMPLATE.md) with the scope and checks that apply.
- **CI must be green.** It runs a locked restore, a Release build with warnings as errors, `dotnet format --verify-no-changes`, all tests, the startup self-check, UI screenshots, and the release-candidate checks (packages, scans and install tests) on `windows-latest`.
- **The owner merges.** Every change is reviewed first ([CODEOWNERS](.github/CODEOWNERS)).

## Tests and evidence

- **Tests come with the code.** For a defect, write a failing test first, then the fix.
- **Synthetic fixtures only.** Tests use temporary folders and never touch a real game directory or real saves.
- **Record what actually happened.** For stabilization work, update [HANDOVER.md](docs/stabilization/HANDOVER.md), [BUG_TRACKER.md](docs/stabilization/BUG_TRACKER.md) and [TEST_MATRIX.md](docs/stabilization/TEST_MATRIX.md) with the CI run, the results and open risks. Anything not verified is written as "not verified". ([docs/history/PROGRESS.md](docs/history/PROGRESS.md) is the record of feature phases 00–19.)

## Dependencies

- Versions live only in [`Directory.Packages.props`](Directory.Packages.props); projects reference packages without versions.
- Lock files (`packages.lock.json`) are committed. If you add or change a package, CI regenerates them, prints them and fails until you commit them.
- Record each package and its license in [NOTICE.md](NOTICE.md). Only GPL-compatible licenses are accepted.

## Code style

- `.editorconfig` is enforced in the build: file-scoped namespaces, braces always, `System` usings first, then sorted.
- Run `dotnet format ObsidianMM.slnx` before pushing.
- Core must not reference WPF or packages, and only the deployment coordinator writes mod files into game folders. Architecture tests enforce the layering.
- User-facing text is plain, specific and calm: say what will happen and what is kept.

## Never

- Implement online cheating, anti-cheat bypasses or process hiding.
- Execute downloaded code, or weaken a security control to make a test pass.
- Delete or skip failing tests, or claim results you did not observe.
- Add telemetry, cloud services or unpinned dependencies.

## Licensing

Contributions are licensed under [GPL-3.0-or-later](LICENSE). Record the source and license of anything you reuse.

## User-facing documentation

Use the [repository maintenance guide](docs/development/REPOSITORY_MAINTENANCE.md), [features](docs/FEATURES.md) and [user handbook](docs/guides/README.md). Verify source claims and disclose older release limitations; keep unverified features and private work out of public documentation. Run the link checker before submitting updates.
