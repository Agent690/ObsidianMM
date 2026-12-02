# Stabilization roadmap (S00–S11)

A hardening track that follows the 20 build phases (00–19). Baseline: `main` at **521b14e**.

**Rules for every phase:**
- One phase at a time, on its own `stabilization/sNN-<name>` branch.
- Write a failing test before fixing a defect.
- Regression tests must pass on Windows CI before the next phase starts.
- At the end of a phase, update HANDOVER.md and BUG_TRACKER.md, push a checkpoint, and stop for owner approval.
- No live-game runs without approval. No merge or release by the assistant.

## Phases and gates

Status on 2026-12-02. **PASS** means merged into `main` with before/after CI evidence and nothing left open for
that phase. **HOLD** means something is still open, and the gate column says what. Every phase is done by Claude
Code except S11 (DECISIONS D-002). The "Plan" sections below are kept as written at S00.

| Phase | Objective | Prerequisites | Affected components | Main risks | Required tests | Acceptance | Gate and evidence |
|---|---|---|---|---|---|---|---|
| S00 Baseline audit | Inventory defects and risks | Phases 00–19 merged | Documents only | Missing a defect | — (read-only audit) | BUG_TRACKER, SECURITY_AUDIT, ROADMAP written | **PASS**: #40 (56a19f5); baseline run 46617634522 |
| S01 Deployment safety | Only what was previewed can change a game folder, through folders that can't be swapped | S00 | `SafeFiles`, `DeploymentCoordinator`, `ModLifecycleService` | Junction swap between check and write; preview drift | Junction and hard-link swaps at a fault point; plan vs preview | New tests pass with all others | **PASS**: #46 (80fed5c); before 46654832425, after 46656058378 |
| S02 Crash recovery | Every interrupted change is finished, undone or blocked for review | S01 | Journal, `Recover`, `SaveBackupService` | Damaged journal; interrupted save restore | Crash at every save-restore point; damaged and torn journals | BUG-001…005 fixed | **PASS**: #47 (a7b0352); before 46659930061, after 46661188296 |
| S03 Archive security | Crafted archives can't exhaust memory, time or disk | S02 | `ArchiveStager`, decoder limits | Decoder dictionary memory | Crafted-archive corpus under a memory and time budget | RISK-003 closed | **PASS**: #48 (1bb3039); before 46681351490, after 46682926920 |
| S04 Nexus reliability | Downloads are checked against Nexus's record; stalls stop | S03 | `NexusService`, `SafeDownloader` | Wrong file served; hung download | MD5 match, mismatch, unreachable; read timeout | RISK-005 and RISK-006 closed; sign-in design note | **PASS**: #49 (3855332); before 46688008436, after 46689520759. The Nexus app registration (MISS-002) is an owner step, tracked under release |
| S05 Database reliability | A damaged database is detected and never written to | S04 | `StorageBootstrapper`, `ObsidianDatabase` | Corruption after a crash | Integrity check, restore, retention, synchronous mode | RISK-004 closed | **PASS**: #50 (c80037b); before 46698152089, after 46699516285 |
| S06 Mod lifecycle | Partial bulk runs say what changed; My Mods split | S05 | `ModLifecycleService`, My Mods view models | Hidden partial changes; refactor regressions | Every stop point of a four-mod run; screenshots unchanged | BUG-006 and MAINT-001 closed | **PASS**: #51 and #52 (dedfbe4); before 46706696659, after 46708136949 |
| S07 Installer | Three packages from one build; pinned tools; clean upgrades | S06 | `installer/`, `tools/release/`, workflows | Unpinned compiler; stale files after upgrade | Install, repair, upgrade, conflicts, uninstall, data kept | RISK-007 and RISK-008 closed | **HOLD**: the final installer icon waits for S08. Merged: #41 (f7bfba2), #53 (4438484); before 46725982746, after 46727776356 |
| S08 Logo and eighth theme | The app's own identity and an eighth theme | **Owner:** logo artwork and rights; definition of the eighth theme (D-005) | `Themes/`, `branding/`, `installer/` | Unlicensed artwork; contrast failures | Contrast tests for the new theme; screenshots | MISS-004 closed | **HOLD**: waiting for the owner's input |
| S09 Performance | Search across installed mods within 200 ms on 10,000 records | S07 | `InstalledModsViewModel`, `FrameworksViewModel`, `IModRepository`, harness | Freezes with large libraries | 10,000-record `--measure`; search tests | MISS-006, BUG-007, MAINT-002 closed | **HOLD**: `--measure` on the owner's reference PC. Merged: #55 (87b027e); before 46738279783, after 46746668270 |
| S10 Real-world testing | Behaviour on a real game and consumer Windows | S01–S09; **owner's PC and games** | All | Real layouts differ from fixtures | Smoke tests; install scripts on Windows 10 and 11 | MISS-001 and MISS-008 closed | **HOLD**: not started |
| S11 Independent final audit | A reviewer other than Claude re-checks S01–S10 | S10 | All | Self-review blind spots | Re-run the evidence; SECURITY_AUDIT as the checklist | Sign-off, or findings filed | **HOLD**: not started (Codex or a human, D-002, D-004) |

## Plans as written at S00

Kept unchanged; the table above has the outcome of each.

### S01 — Deployment safety (prepared)

**Goal:** game folders can only be changed by exactly what was previewed, through real folders and files that can't be swapped between the check and the write.

1. **Tests first** (`tests/ObsidianMM.Integration.Tests/Deployment/`):
   - A new fault point between `Revalidate` and the rename. At that point a test replaces the deploy folder with a junction to a sibling folder. Expected: refused, nothing written outside the deploy root, and the journal undone. This fails today only if the rename follows the junction, so first find out which it is.
   - The same for a target file replaced by a hard link at the last moment.
   - For a bulk run: if a rebuilt per-mod plan differs from the previewed one in anything but ownership-only steps (`AddOwner`/`RemoveOwner`), refuse and ask for a new preview.
2. **Fix (only where a test fails):**
   - Open the parent folder by handle with no reparse traversal: `CreateFile` with `FILE_FLAG_OPEN_REPARSE_POINT | FILE_FLAG_BACKUP_SEMANTICS`, then compare the file id with the one recorded at the check.
   - Rename relative to that handle (`SetFileInformationByHandle` with `FileRenameInfoEx`), or re-check identity immediately after the rename and undo it on a mismatch.
   - Keep the change inside `SafeFiles`, so the coordinator code barely changes.
3. **Exit:**
   - all new tests pass, along with the existing 868 or more;
   - `CrashRecoveryTests` are unchanged and green;
   - BUG_TRACKER is updated, and the RISK-001 and RISK-002 rows show "Fixed" or "Not reproducible" with the evidence.
4. **Out of scope:** save backups (S02) and archive staging (S03).

### S02 — Crash recovery

1. **Tests first:**
   - corruption in the middle of a journal;
   - a journal without a "begin" record;
   - a crash at every point during a save restore (reuse `IFaultInjector`);
   - power-loss style tests that delete or truncate the temp file after the rename.
2. **Fixes:**
   - Run save restore through a small journal of its own (or the existing one, with its own kind). At startup, finish or undo it, and tell the user which snapshot holds their previous saves.
   - Flush before the rename, and re-hash before deleting.
   - A journal that can't be read past some point blocks for review instead of reporting it rolled back.
   - A `running` row with an unreadable journal is marked blocked, with an explanation.
   - Add a Steam Cloud note to the restore preview.

### S03 — Archive security

- Build a crafted-archive corpus: a huge LZMA dictionary, deeply nested folders, millions of empty entries, overlapping zip entries, and wrong declared sizes.
- Run staging in a test with a memory and time budget.
- If SharpCompress cannot cap dictionary memory, read the dictionary size from the 7z header and refuse it before opening.

### S04 — Nexus reliability

- Confirm from the official API docs whether a file hash is available. If it is, verify downloads against it; if not, record that downloads are verified by size and our own SHA-256 only.
- Use a per-download read timeout (no data for N seconds) in place of the 30-minute total timeout.
- Write a design note for SSO or app registration (needs the owner's registration).

### S05 — Database reliability

- At startup, run `PRAGMA quick_check`. If it fails, offer to restore the latest migration backup, and never write to a damaged database.
- Set `synchronous = FULL` explicitly in WAL mode, and test it.
- Retention for migration backups.

### S06 — Mod lifecycle

- Partial bulk runs: make the outcome explicit ("3 of 5 changed; Undo restores all 3") and test every stop point.
- Split `MyModsViewModel` into child view models (archive check, install, lifecycle, verification) without changing behaviour. Screenshots must stay identical.

### S07 — Installer repairs

- Pin Inno Setup by version and hash in CI.
- On upgrade, remove only the files listed in the previous version's `FILES.sha256` that the new version no longer ships.
- Add the app icon to the installer once S08 has one.

### S08 — OG logo and eight themes

**Blocked:** the repository has no definition of "OG branding" or "OG logo", and there are seven themes (Obsidian Cyan, Neon Protocol, Crimson Shadow, Phantom Blood, Imperial Gold, Titanium Platinum, Celestial Dynasty). Before work starts, the owner needs to provide:
1. the logo artwork or a written brief, plus confirmation of the rights to it;
2. the name and colours, or a description, of the eighth theme.

Then: an app and installer icon, the logo in the title bar and sidebar, the eighth theme with the same contrast tests as the others (`ThemeTests`), and screenshots.

### S09 — Performance

- Add search across installed mods. Measure 10,000 synthetic records against the < 200 ms target.
- Run `--measure` on the owner's reference PC.
- Split `ShellHarness` by page.

### S10 — Real-world testing (owner + Claude Code)

- Follow [SMOKE_TEST_WUKONG.md](../guides/SMOKE_TEST_WUKONG.md), then optionally [SMOKE_TEST_STELLAR_BLADE.md](../guides/SMOKE_TEST_STELLAR_BLADE.md).
- Run the clean-install and installer scripts on Windows 10 and 11.
- Turn every result into a fix, a test or a documented limitation.

### S11 — Independent final audit

Another reviewer (Codex after its reset, or a human) reviews S01–S10 without access to Claude's reasoning: SECURITY_AUDIT.md is the checklist, and the reviewer re-runs the evidence. Security sign-off stays **pending** until then (DECISIONS D-004).
