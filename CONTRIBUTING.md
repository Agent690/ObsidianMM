# Contributing to ObsidianMM

Thanks for helping. ObsidianMM changes files inside people's game folders, so every contribution is held to the same evidence standard.

## Before you start

1. Read [AGENTS.md](AGENTS.md), the [architecture guide](docs/ARCHITECTURE.md) (layers, conventions and recipes) and the [development blueprint](docs/DEVELOPMENT_BLUEPRINT.md).
2. Install the tools with [`setup-dev.bat`](setup-dev.bat), then run [`build.bat`](build.bat) once to confirm everything passes.

## Workflow

- **One phase or one fix per branch.** Use `stabilization/sNN-name`, `fix/short-name` or `chore/short-name`. Never commit directly to `main`.
- **CI runs on pull requests.** Open a draft pull request to get CI for a branch.
- **Small, reviewable pull requests.** Fill in the PR template. Keep unrelated changes out.
- **Tests come with the code.** Use synthetic fixtures in temporary folders, and never touch a real game directory in automated tests.
- **Record real evidence.** For stabilization work, update [HANDOVER.md](docs/stabilization/HANDOVER.md), [BUG_TRACKER.md](docs/stabilization/BUG_TRACKER.md) and [TEST_MATRIX.md](docs/stabilization/TEST_MATRIX.md) with the CI run, the actual results and open risks. ([`docs/PROGRESS.md`](docs/PROGRESS.md) is the record of phases 00–19.)
- **CI must be green.** It runs a locked restore, Release build with warnings as errors, `dotnet format --verify-no-changes`, all tests, the startup self-check and UI screenshots on `windows-latest`.

## Dependencies

- Versions live only in [`Directory.Packages.props`](Directory.Packages.props). Projects reference packages without versions.
- Lock files (`packages.lock.json`) are committed. If you add or change a package, CI regenerates the lock files, prints them and fails until you commit them.
- Record the package and its license in [NOTICE.md](NOTICE.md). Only GPL-compatible licenses.

## Code style

- `.editorconfig` is enforced in the build: file-scoped namespaces, braces always, `System` usings first, sorted.
- Run `dotnet format ObsidianMM.slnx` before pushing.
- Core must not reference WPF or packages. Architecture tests enforce the layering.

## Never

- Implement online cheating, anti-cheat bypasses or process hiding.
- Execute downloaded code, or weaken a security control to make a test pass.
- Delete or skip failing tests, or claim results you did not observe.
- Add telemetry, cloud services or unpinned dependencies.

## Licensing

Contributions are licensed under [GPL-3.0-or-later](LICENSE). Record the source and license of anything you reuse.
