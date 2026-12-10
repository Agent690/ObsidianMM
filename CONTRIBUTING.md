# Contributing to ObsidianMM

Thanks for helping. ObsidianMM changes files inside people's game folders, so every contribution is held to the same standard: a reviewed change, tests on synthetic fixtures, and real evidence.

## Contents

- [Ways to contribute](#ways-to-contribute)
- [Set up](#set-up)
- [Branches and pull requests](#branches-and-pull-requests)
- [Tests and evidence](#tests-and-evidence)
- [Dependencies](#dependencies)
- [Code style](#code-style)
- [Never](#never)
- [Licensing](#licensing)

## Ways to contribute

- **Report a bug or suggest a feature** with the issue forms (Issues → New issue). Blank issues are turned off so each report has what is needed to act on it.
- **Report a security problem privately**, never in a public issue: see [SECURITY.md](SECURITY.md).
- **Send a pull request** following the rules below.

## Set up

1. Read the [architecture guide](docs/ARCHITECTURE.md) (layers, conventions and recipes) and the [development blueprint](docs/DEVELOPMENT_BLUEPRINT.md). Coding agents also follow [AGENTS.md](AGENTS.md).
2. On Windows x64, install the tools with [`setup-dev.bat`](setup-dev.bat), then run [`build.bat`](build.bat) to build, test, and run the startup self-check. For documentation changes, run `pwsh -File tools/dev/test-doc-links.ps1`.

## Branches and pull requests

- **One phase or one fix per branch**, named `stabilization/sNN-name`, `fix/short-name` or `chore/short-name`. Never commit directly to `main`.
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
