# GitHub workflow

How changes reach `main`, how they are checked, and how a release is made and undone. This describes current practice;
it changes no repository setting. Repository settings are changed only by the owner.

## Branches

- **`main` is the only long-lived branch.** Nothing is committed to it directly.
- **One branch per change:** `stabilization/sNN-<name>` for a stabilization phase, `fix/<name>`, `docs/<name>` or
  `chore/<name>` otherwise.
- **Branch protection is available but off.** The repository became public on 2026-12-02, so branch protection and
  rulesets can now be used; `main` reported `protected: false` the same day. Turning it on (for example: require the
  three CI checks, no force-push, no deletion) is the owner's decision. Until then, the rules below are kept by
  agreement, and the owner
  is the only one who merges.

## Branch hygiene

Keep the sole long-lived branch `main`, release references, active feature branches and unmatched work. Before proposing cleanup, export remote branch names and exact tip SHAs, identify tips reachable from main, review patch-equivalent histories separately, and recheck for open PRs and changed tips. Do not delete a branch just because its name is old or a PR was closed. Deletion, automatic branch deletion and protection/ruleset changes remain owner decisions.

## Pull requests

- **Open them against `main`.** CI runs automatically only for pull requests into `main` and pushes to `main`. A
  pull request into another branch gets no CI unless it is started by hand (Actions → CI → Run workflow). Merging a
  pull request into a branch other than `main` does not put the work on `main` (this happened with #54).
- **One topic per pull request,** filled in with the [pull request template](../../.github/PULL_REQUEST_TEMPLATE.md).
- **Drafts** are for work in progress and proposals that need the owner's decision first.
- **CODEOWNERS** asks the owner to review every change ([.github/CODEOWNERS](../../.github/CODEOWNERS)).
- **Merging is the owner's step.** Coding agents never merge.

## Required checks

All three jobs of `.github/workflows/ci.yml` must be green on `windows-latest`:

| Job | What it checks |
|---|---|
| Windows build and test | Locked restore, Release build with warnings as errors, `dotnet format --verify-no-changes`, all tests, the startup self-check, UI screenshots |
| Developer tools | `setup-dev.bat` dry run, PowerShell script lint, every relative documentation link |
| Release candidate | Secret and vulnerability scans, the zip, setup and MSI built from one build, SBOM and notices, install tests (`release-build.yml`) |

If GitHub Actions can't run (for example a billing problem, as on 2026-12-01), nothing counts as checked. Local
results are labelled as local, and anything not run is written "NOT RUN".

## Commits

- **Subject:** the phase or area first, then what changed, in plain words. For example: `S06: My Mods split, step 3:
  archive check becomes its own view model`, or `Docs 3/8: ten Mermaid diagrams in ARCHITECTURE.md`.
- **Body:** why, and the evidence (CI run ids) where there is any.
- **Tests first:** for a defect, the failing tests are pushed in their own commit, so the "before" run is on record.
- **Trailers:** commits made by a coding agent end with its `Co-Authored-By` line.

## Issues

Bug reports and feature requests use the issue forms; blank issues are off. Security problems are reported privately
([SECURITY.md](../../SECURITY.md)). Findings from the stabilization track are kept in
[stabilization/BUG_TRACKER.md](../stabilization/BUG_TRACKER.md) with their evidence.

## Dependency updates

Dependabot ([.github/dependabot.yml](../../.github/dependabot.yml)) opens grouped pull requests every Monday, for NuGet
packages and for GitHub Actions. Each one must pass CI. Missing or stale lock files stop the Windows build gate; the restore step attempts regeneration for review and uploads the lock-file artifact even if restore failed. Review and commit the generated lock files before re-running CI. Versions live only in
`Directory.Packages.props`, and every new package is recorded with its license in [NOTICE.md](../../NOTICE.md).

## Releases and tags

- **Pre-release only.** `v0.1.0-prealpha-build.1` was published as a pre-release on 2026-12-02; no stable version exists.
  The version is set in `Directory.Build.props`.
- **Draft releases:** the owner runs Actions → **Draft release** on `main`. It builds and tests the packages exactly like
  CI and creates a **draft pre-release** tagged `v<version>-build.<run number>`. Only collaborators can see a draft;
  publishing it is the owner's click on the Releases page. Details: [RELEASE.md](../RELEASE.md).
- **Before any public release,** every item in the [release checklist](../stabilization/RELEASE_CHECKLIST.md) needs
  evidence.

## Rolling back

- **A merged change:** open a revert pull request (the "Revert" button on the merged pull request), and let CI run on
  it like any other change. History is never rewritten on `main`.
- **A draft release:** delete the draft on the Releases page; it was never public.
- **An installed build:** uninstall it, then install the previous build. Installing an older build over a newer one
  has not been tested, and the MSI refuses it. Uninstalling always keeps
  `%LOCALAPPDATA%\ObsidianMM` (library, backups and settings). Mod changes in a game folder are undone inside the app
  (Undo, Vanilla Mode, uninstalling mods), never by deleting files by hand.
