# Handover

Read this first when continuing stabilization, whether you are Claude Code, Codex or a person.

## Where things stand (end of S07, 2026-12-01)

- **Order:** S07 ran before S01–S06 by owner waiver (DECISIONS D-008). S01–S06 are still open and still block a release.
- **Merged:** PR #41 (S07), #42 (evidence docs and the final `ObsidianMM/` release folder, D-012) and #43 (one-click draft release workflow, D-013). The repository tidy (`chore/repo-organize`) changes no app code.
- **Result:** one self-contained Release build, three packages from the same files: the setup (Inno Setup, primary), the
  portable zip, and an optional per-user MSI (WiX 5.0.2, D-010). Placeholder icon (D-009) and version details on every
  package. One installation per user across formats (D-011). Signing only with the owner's certificate, and only if
  Windows reports the signature Valid; otherwise every file is named `-unsigned`. `release-manifest.json` records hashes
  and signature state.
- **Evidence:** CI run **46641886712** (commit a60d77f27b50): all three jobs green; 868 tests pass; zip, setup, MSI and signing
  self-tests all PASS (TEST_MATRIX.md, "S07").
- **Still open:** RISK-007 (stale files after an upgrade), RISK-008 (Inno Setup not pinned), the final logo (MISS-004),
  a real certificate (MISS-003), and checks on a real Windows 10/11 PC (S10).

## Earlier: end of S00 (2026-12-01)

- **Code:** `main` at **521b14e**. All 20 build phases (00–19) are merged, plus the cleanup (#38) and the one-click installer (#39). Nothing has been released.
- **Branch:** `stabilization/s00-baseline` contains documentation only: `CLAUDE.md` and this folder. No runtime code changed (D-001).
- **Baseline evidence:** CI run 46617634522 on 521b14e is green. 868 tests pass, with 0 warnings. The self-check, scans, zip clean-install and installer tests all pass (TEST_MATRIX.md).
- **Audit result:** no Critical or High defect. Five defects (2 Medium, 3 Low, all in crash recovery and save restore), eight risks, eight missing items and two maintainability items (BUG_TRACKER.md). The security self-review is in SECURITY_AUDIT.md.
- **Waiting on the owner:**
  - approval of S00, so S01 can start;
  - the logo and eighth-theme spec (S08, D-005);
  - the Wukong smoke test (S10);
  - the Nexus registration decision;
  - the signing decision.

## Next: S01 (Deployment safety), after the owner approves S07

The detailed plan is in ROADMAP.md, "S01". In short:
1. Branch `stabilization/s01-deployment-safety` from `main`, after S07 is merged.
2. Write tests first, in `tests/ObsidianMM.Integration.Tests/Deployment/`:
   - a junction or hard link swapped in between the check and the rename;
   - a bulk-run plan that differs from its preview.
   Use `IFaultInjector` and `FaultPoint` (`src/ObsidianMM.Deployment/FaultInjection.cs`). Add a new fault point if needed.
3. Fix only what fails, inside `SafeFiles` where possible: handle-based identity check, then a rename relative to the verified folder.
4. Exit: the new tests pass, the existing 868 or more still pass, BUG_TRACKER rows are updated with evidence, and this file gets an "End of S01" section. Then stop for approval.

## How to work in this repository

**Rules:** see AGENTS.md and CLAUDE.md. In particular:
- one phase, one branch;
- never merge, release or run against a real game without approval;
- tests only in temporary fixture folders;
- no fabricated evidence.

**Building:** the assistant's workspace has no .NET SDK. Push the branch and open a (draft) pull request; GitHub Actions (`.github/workflows/ci.yml`, `windows-latest`) is the compiler and test runner. Read the results from the job logs:

```
gh api repos/Agent690/ObsidianMM/actions/jobs/<job>/logs | grep -E "error |\[FAIL\]|Passed:|Failed:"
```

**Locked restore:** if a dependency or RID change alters lock files, CI fails restore and prints `LOCKFILE <path> <base64>` lines. Decode those, check that no package version changed, and commit them.

**Screenshots** arrive as `SCREENSHOT <name> <index> <base64>` chunks in the build-and-test log. Reassemble them and look at them before claiming that the UI is right.

**Style:**
- `System` usings come first, then the rest sorted by namespace text.
- WPF projects need an explicit `using System.IO;`.
- Warnings are errors, so analyzer hits (for example xUnit2012, CA1847) fail the build.
- Nullable `IAppLog?`: use the `Log`/`Info`/`Warn`/`Error` extension methods.

**Where things are:** docs/ARCHITECTURE.md (layers, conventions, recipes). The one writer of game files is `src/ObsidianMM.Deployment/DeploymentCoordinator.cs`; startup recovery is `Composition/CompositionRoot.cs`, `InitializeStorage`.

**Commits:** end each message with the attribution lines given in the session. PR descriptions follow the existing PRs, ending with the "Generated with Claude Code" line and the session link.

## Phase log

| Phase | Branch / PR | Result | Evidence |
|---|---|---|---|
| S00 | `stabilization/s00-baseline` (#40, merged) | Docs only; audit complete | Run 46617634522 (baseline) plus the S00 branch run (see the PR) |
| S07 | `stabilization/s07-distribution` (#41, merged); `stabilization/s07-release-folder` | Setup, zip and MSI from one build; branding placeholder; signing path; packaging tests in CI | Run 46641886712 |
