# Stabilization roadmap (S00–S11)

A hardening track that follows the 20 build phases (00–19). Baseline: `main` at **521b14e**.

**Rules for every phase:**
- One phase at a time, on its own `stabilization/sNN-<name>` branch.
- Write a failing test before fixing a defect.
- Regression tests must pass on Windows CI before the next phase starts.
- At the end of a phase, update HANDOVER.md and BUG_TRACKER.md, push a checkpoint, and stop for owner approval.
- No live-game runs without approval. No merge or release by the assistant.

| Phase | Name | Tool | Closes | Status |
|---|---|---|---|---|
| **S00** | Baseline audit | Claude Code | — (produces this folder) | **Done, awaiting owner approval** |
| S01 | Deployment safety | Claude Code | RISK-001, RISK-002 (preview fidelity) | Ready to start after approval |
| S02 | Crash recovery | Claude Code | BUG-001…BUG-005, MISS-005 | Planned |
| S03 | Archive security | Claude Code | RISK-003, plus a crafted-archive corpus | Planned |
| S04 | Nexus reliability | Claude Code | RISK-005, RISK-006, MISS-002 preparation | Planned |
| S05 | Database reliability | Claude Code | RISK-004 | Planned |
| S06 | Mod lifecycle | Claude Code | RISK-002 (partial runs), MAINT-001 | Planned |
| S07 | Installer repairs | Claude Code | RISK-007, RISK-008, installer icon | Planned |
| S08 | OG logo and eight themes | Claude Code | MISS-004 | **Blocked on owner spec** |
| S09 | Performance | Claude Code | MISS-006, MAINT-002, reference measurements | Planned |
| S10 | Real-world testing | Claude Code + owner | MISS-001, MISS-008 | Needs owner's PC and games |
| S11 | Independent final audit | Codex, or another reviewer | Independent review of S01–S10 | After S10 |

## S01 — Deployment safety (prepared)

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

## S02 — Crash recovery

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

## S03 — Archive security

- Build a crafted-archive corpus: a huge LZMA dictionary, deeply nested folders, millions of empty entries, overlapping zip entries, and wrong declared sizes.
- Run staging in a test with a memory and time budget.
- If SharpCompress cannot cap dictionary memory, read the dictionary size from the 7z header and refuse it before opening.

## S04 — Nexus reliability

- Confirm from the official API docs whether a file hash is available. If it is, verify downloads against it; if not, record that downloads are verified by size and our own SHA-256 only.
- Use a per-download read timeout (no data for N seconds) in place of the 30-minute total timeout.
- Write a design note for SSO or app registration (needs the owner's registration).

## S05 — Database reliability

- At startup, run `PRAGMA quick_check`. If it fails, offer to restore the latest migration backup, and never write to a damaged database.
- Set `synchronous = FULL` explicitly in WAL mode, and test it.
- Retention for migration backups.

## S06 — Mod lifecycle

- Partial bulk runs: make the outcome explicit ("3 of 5 changed; Undo restores all 3") and test every stop point.
- Split `MyModsViewModel` into child view models (archive check, install, lifecycle, verification) without changing behaviour. Screenshots must stay identical.

## S07 — Installer repairs

- Pin Inno Setup by version and hash in CI.
- On upgrade, remove only the files listed in the previous version's `FILES.sha256` that the new version no longer ships.
- Add the app icon to the installer once S08 has one.

## S08 — OG logo and eight themes

**Blocked:** the repository has no definition of "OG branding" or "OG logo", and there are seven themes (Obsidian Cyan, Neon Protocol, Crimson Shadow, Phantom Blood, Imperial Gold, Titanium Platinum, Celestial Dynasty). Before work starts, the owner needs to provide:
1. the logo artwork or a written brief, plus confirmation of the rights to it;
2. the name and colours, or a description, of the eighth theme.

Then: an app and installer icon, the logo in the title bar and sidebar, the eighth theme with the same contrast tests as the others (`ThemeTests`), and screenshots.

## S09 — Performance

- Add search across installed mods. Measure 10,000 synthetic records against the < 200 ms target.
- Run `--measure` on the owner's reference PC.
- Split `ShellHarness` by page.

## S10 — Real-world testing (owner + Claude Code)

- Follow [SMOKE_TEST_WUKONG.md](../guides/SMOKE_TEST_WUKONG.md), then optionally [SMOKE_TEST_STELLAR_BLADE.md](../guides/SMOKE_TEST_STELLAR_BLADE.md).
- Run the clean-install and installer scripts on Windows 10 and 11.
- Turn every result into a fix, a test or a documented limitation.

## S11 — Independent final audit

Another reviewer (Codex after its reset, or a human) reviews S01–S10 without access to Claude's reasoning: SECURITY_AUDIT.md is the checklist, and the reviewer re-runs the evidence. Security sign-off stays **pending** until then (DECISIONS D-004).
