# Handover

Read this first when continuing stabilization, whether you are Claude Code, Codex or a person.

## Where things stand (end of S05, 2026-12-01)

- **Branch:** `stabilization/s05-database-reliability`, PR #50. Not merged; waiting for owner approval.
- **RISK-004 fixed.** Tests first showed three real problems (run 46698152089):
  - a damaged table page went unnoticed, and startup wrote to the damaged file;
  - a damaged file header escaped as a raw `SqliteException` that the app's startup handler doesn't catch, so
    ObsidianMM would have crashed at startup;
  - migration backups were never pruned.
  `synchronous` was already FULL by the bundled SQLite's default; it is now set on every connection anyway.
- **Now:** `PRAGMA quick_check` runs at startup before anything writes. A damaged database raises
  `DatabaseDamagedException`; the app offers the latest migration backup, keeps the damaged file (and its WAL files)
  aside, and the next startup migrates the backup as usual. Without a backup, it closes and names the file. The 5 newest
  migration backups are kept (D-018).
- **Evidence:** run **46699516285**: all jobs green, **908 tests pass** (903 + 5) (TEST_MATRIX.md, "S05").
- **Not verified:** the restore dialog itself (a message box; the logic behind it is tested), and real disk damage.

## Earlier: end of S04 (2026-12-01)

- **Branch:** `stabilization/s04-nexus-reliability`, PR #49, built on the S03 branch (#48 was not merged yet). Its PR
  targets that branch; GitHub retargets it to `main` when #48 is merged. CI for it was started by hand ("Run workflow"),
  because CI runs automatically only for pull requests into `main`. Not merged; waiting for owner approval.
- **RISK-005 fixed.** Checked first: Nexus file lists carry no hash, so a download is now verified with the v1
  `md5_search` reverse lookup. Not this mod file: deleted, not imported, job failed. Nexus can't be asked: kept, marked
  "not verified" on the job (D-017).
- **RISK-006 fixed, and it was worse than recorded.** The app's `HttpClient` read every download body fully into memory
  before ObsidianMM wrote a byte (a 64 MiB body was read before a 1 MiB limit applied), so a cut-off left nothing to
  resume. Bodies are now streamed; a 60-second read timeout replaces the 30-minute total.
- **Sign-in:** design note `NEXUS_SIGN_IN_DESIGN.md` (OAuth with PKCE after the owner registers ObsidianMM; MISS-002).
- **Evidence:** before, run 46688008436 (6 new cases fail); after, run **46689520759**: all jobs green, **903 tests pass** (897 + 6)
  (TEST_MATRIX.md, "S04").
- **Not verified:** the real Nexus Mods API (no API key used by the assistant; the md5_search shape comes from the
  official client's types and is served by a fake in tests), and real slow or stalling CDN connections.

## Earlier: end of S03 (2026-12-01)

- **Branch:** `stabilization/s03-archive-security`, PR #48.
- **RISK-003 as written is not reproducible** with the pinned SharpCompress 0.50.11 (read from its source at tag
  0.50.11, `Common/DictionarySizeLimits.cs` and `Compressors/LZMA/LZ/LzOutWindow.cs`, and confirmed by tests). It refuses
  declared LZMA, PPMd and RAR dictionaries over its limits before allocating, and grows LZMA2 history only from data
  actually decoded. A 7z declaring a 1.5 GiB LZMA2 dictionary, on the data or on the compressed header, staged within
  the test budget (256 MiB allocated, 60 s).
- **The real gap, fixed:** those limits are process-wide settings. With them raised elsewhere, a 1.5 GiB LZMA dictionary
  was accepted; and a refusal was reported as "damaged" (run 46681351490). `ArchiveStager` now re-applies ObsidianMM's own limits
  before every staging (64 MiB per decoder, D-016) and reports `TooMuchMemory` with a plain message.
- **Corpus in CI:** `ArchiveCorpusTests`: 6 crafted 7z archives (from `Corpus/make_7z_corpus.py`, checked with py7zr),
  200-deep nesting, 100,000 empty entries, 64 overlapping zip entries sharing one compressed block, and an entry that
  lies about its size. All are refused or staged safely within budget.
- **Evidence:** run **46682926920**: all jobs green, **897 tests pass** (886 + 11) (TEST_MATRIX.md, "S03").
- **Not verified:** RAR archives (no RAR writer available to build a crafted one; SharpCompress applies the same limit
  check to RAR4/RAR5 by its source), and memory used on other threads (the budget measures the staging thread).

## Earlier: end of S02 (2026-12-01)

- **Branch:** `stabilization/s02-crash-recovery`, PR #47 (merged).
- **All five S00 defects fixed (BUG-001 to BUG-005).** Every one was first shown failing (run 46659930061, 13 new test cases):
  - **Save restore is crash-safe.** A flushed `restore-in-progress.json` marker is written before saves are touched. The
    next start (and any new backup) finishes the restore from its verified snapshot, removes leftover temp files and
    says where the previous saves are. While it can't be finished, new backups are refused; restoring another snapshot
    stays possible (D-015).
  - **Restored files are flushed and hash-checked** before the rename.
  - **Files to delete are re-checked:** a file changed since the preview stops the restore before anything is written.
  - **Damaged journals block for review** instead of being reported undone (damage in the middle) or skipped (damaged
    first line with later records). A journal whose only line is torn is closed safely.
  - The restore preview mentions Steam Cloud for Steam games.
- **Evidence:** run **46661188296**: all jobs green, **886 tests pass** (873 + 13), crash, repair and swap recovery tests
  unchanged and green (TEST_MATRIX.md, "S02").
- **Not verified:** a real power cut (simulated by truncating files after the rename), and Steam Cloud's actual
  behaviour after a restore (the note is advice, not tested against Steam).

## Earlier: end of S01 (2026-12-01)

- **Branch:** `stabilization/s01-deployment-safety`, PR #46 (merged).
- **RISK-001 fixed.** A test showed that a folder swapped for a junction just before the temp write put a file
  **outside** the game folder (run 46654832425). Now `SafeFiles.HoldFolders` keeps every folder from the game root to the
  target open, without delete sharing and without following reparse points, for the whole write, delete, repair or
  recovery undo. Windows then refuses to move those folders, so the swap fails.
- **RISK-002 fixed.** A test showed a bulk run deleting a shared file that its preview promised to keep (run 46654832425).
  Each rebuilt plan is now compared with its preview (D-014); a change that differs is refused and the run stops.
- **Hard links:** not reproducible. A hard link placed at a target, or swapped in before a delete, never changed the
  other file; tests now pin that behaviour.
- **Evidence:** run **46656058378**: all jobs green, **873 tests pass** (868 + 5 new), `CrashRecoveryTests` unchanged and green,
  and the zip, setup and MSI install tests pass with the new hold (TEST_MATRIX.md, "S01").
- **Not verified:** a real PC where another program (an antivirus scanner, a file manager) holds a mods folder open
  for deletion. The change would then be refused and undone, saying another program may be using the folder.

## Earlier: end of S07 (2026-12-01)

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

## Next: S06 (Mod lifecycle), after the owner approves S05

The plan is in ROADMAP.md, "S06". In short:
1. Branch `stabilization/s06-mod-lifecycle` from `main`, after S05 is merged.
2. Tests first: every stop point of a partial bulk run, with an explicit outcome ("3 of 5 changed; Undo restores all
   3").
3. Split `MyModsViewModel` into child view models (archive check, install, lifecycle, verification) without changing
   behaviour; the CI screenshots must stay identical.
4. Exit: new tests pass with the 908 or more; screenshots unchanged; an "End of S06" section here.
5. After S06, S01–S06 are complete; S08 (branding) needs the owner's logo, and S09–S11 follow the roadmap.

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
| S05 | `stabilization/s05-database-reliability` (#50) | RISK-004 fixed (integrity check, restore, retention, synchronous) | Before: run 46698152089 (4 of 5 new cases fail). After: run 46699516285 (908 pass) |
| S04 | `stabilization/s04-nexus-reliability` (#49, merged) | RISK-005 and RISK-006 fixed; sign-in design note | Before: run 46688008436 (6 new cases fail). After: run 46689520759 (903 pass) |
| S03 | `stabilization/s03-archive-security` (#48) | RISK-003 not reproducible as written; process-wide limit gap fixed; corpus in CI | Before: run 46681351490 (3 of 11 new cases fail). After: run 46682926920 (897 pass) |
| S02 | `stabilization/s02-crash-recovery` (#47, merged) | BUG-001 to BUG-005 fixed | Before: run 46659930061 (13 new cases fail). After: run 46661188296 (886 pass) |
| S01 | `stabilization/s01-deployment-safety` (#46, merged) | RISK-001 and RISK-002 fixed; hard links not reproducible | Before: run 46654832425 (3 new tests fail). After: run 46656058378 (873 pass) |
| S07 | `stabilization/s07-distribution` (#41, merged); `stabilization/s07-release-folder` | Setup, zip and MSI from one build; branding placeholder; signing path; packaging tests in CI | Run 46641886712 |
