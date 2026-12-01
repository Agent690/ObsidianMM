# Bug tracker (stabilization)

Baseline: `main` at **521b14e** (2026-12-01). Found in the S00 audit by reading the code and the existing tests. **No runtime code was changed in S00.**

## How findings are classified

**Type:**
- **Defect:** the code, as written, does the wrong thing in a reachable situation. The logic is confirmed by reading it. Each one gets a failing test before it is fixed; "Reproduced" says whether that test exists yet.
- **Risk:** a weakness that may or may not be exploitable or reachable. It needs a test or an experiment to confirm.
- **Missing:** functionality that the docs, roadmap or owner expect but that does not exist.

**Severity:**
- **Critical:** data loss or a write outside the game's mods folder, reachable in normal use.
- **High:** data loss or an unrecoverable state, reachable through a crash or a malformed input.
- **Medium:** wrong or misleading state that the user can recover from, or a safety margin that is weaker than designed.
- **Low:** an edge case with small impact, or hardening.

**No Critical or High defects were found.** The design holds up: a single journaled writer, a re-check before every write, an undo that inspects the disk, and strict archive limits. The findings below are what the next phases should fix or prove.

## Defects

| ID | Sev. | Area | Finding | Evidence | Reproduced | Phase |
|---|---|---|---|---|---|---|
| BUG-001 | Medium | Crash recovery | **Save restore is not crash-safe.** It writes files one by one without a journal. If the process dies part-way, saves are left half restored, and nothing at the next start says so or points to the "Before restoring…" snapshot. `*.obsidianmm-restore` temp files are also left behind. The in-process failure path, which restores from the pre-restore snapshot, is fine. | `Deployment/SaveBackupService.cs` `Restore` L389–431, `Write` L434–467 | Yes: `SaveBackupTests.A_restore_interrupted_at_any_point_is_finished_at_the_next_start` (6 crash points) and `No_backup_captures_an_unfinished_restore_and_the_previous_saves_can_still_be_put_back` failed (run 46659930061) | **Fixed in S02.** Flushed restore marker; the next start finishes the restore from the verified snapshot and says where the previous saves are; no new backup while it is unfinished (D-015). Evidence: run 46661188296 |
| BUG-002 | Medium | Crash recovery | **Journal corruption in the middle stops recovery early.** `DeploymentJournal.Read` stops at the first unreadable line and trusts only earlier records. Intents after it are ignored, so recovery can undo only the first steps and then mark the transaction rolled back, while later files stay in the mods folder untracked. This needs disk-level damage to an already flushed line, so it is rare. The safe outcome would be to block for review. | `Deployment/DeploymentJournal.cs` L137–147; `DeploymentCoordinator.cs` `Recover` L428–434 | Yes: `JournalDamageTests.Damage_in_the_middle_of_a_journal_blocks_for_review_instead_of_reporting_it_undone` failed (run 46659930061) | **Fixed in S02.** Damage is counted and reading continues; readable steps are undone and the change is blocked for review. Evidence: run 46661188296 |
| BUG-003 | Low | Save backups | **Restore copies without flushing to disk.** `File.Copy` to the temp file, then `File.Move` over the save. After a power loss the renamed save can be empty or short. Deployment's `SafeFiles.CopyVerified` flushes; this path does not. | `SaveBackupService.cs` L445–452 | Partly: power loss simulated by truncating files after the rename (`A_file_cut_short_by_power_loss_after_the_rename_is_rewritten_when_the_restore_is_finished` failed). A real power cut was not tested (run 46659930061) | **Fixed in S02.** `SafeFiles.CopyVerified` flushes and hash-checks before the rename; an interrupted restore rewrites any file that doesn't match. Evidence: run 46661188296 |
| BUG-004 | Low | Crash recovery | **A journal with no readable "begin" record is skipped.** `Read` returns `null`, `ReadPending` drops it, and `Recover` does not treat its database row as an orphan, because the file exists. The transaction stays `running` forever without blocking anything. No game file can have changed, since "begin" is flushed first. The impact is a stale row and a journal file that is never cleaned up. | `DeploymentJournal.cs` L114–118, L166; `DeploymentCoordinator.cs` L405–413 | Yes: `JournalDamageTests.A_journal_whose_only_line_is_damaged_is_closed_as_undone` and `A_journal_whose_begin_is_damaged_but_has_later_steps_blocks_for_review` failed (run 46659930061) | **Fixed in S02.** Closed as undone when nothing else was written; blocked for review when later records exist. Evidence: run 46661188296 |
| BUG-005 | Low | Save backups | **Restore deletes extra files without re-checking them.** The files to delete come from the preview, which `Restore` re-runs right before writing, so the window is small. The content is not re-hashed before deletion, while every other destructive path in the app re-checks. | `SaveBackupService.cs` L455–458 | Yes: `SaveBackupTests.A_file_changed_after_the_preview_is_not_deleted_and_nothing_is_changed` failed: the restore succeeded and deleted the changed file (run 46659930061) | **Fixed in S02.** Checked before anything is written (nothing changes on a mismatch) and again right before each delete. Evidence: run 46661188296 |

## Risks

| ID | Sev. | Area | Finding | Evidence | How to confirm | Phase |
|---|---|---|---|---|---|---|
| RISK-001 | Medium | Deployment safety | **Link checks are path-based (TOCTOU).** Checks run by path (`EnsureNoLinksOnPath`, `EnsurePlainFile`), then the write uses the path again. A folder swapped for a junction in between would be followed. Blueprint §7 asks for handle-identity checks right before writes. Exploiting it needs write access to the game folder as the same user (THREAT_MODEL: same-user tampering is out of scope for prevention, in scope for detection). | `Deployment/SafeFiles.cs` L45–99; `DeploymentCoordinator.cs` L311–318, L366–373, L534–536 | `SwapTests` (5 cases) | **Fixed in S01.** Confirmed first: a swap before the temp write put a file outside the game folder (run 46654832425). Fix: `SafeFiles.HoldFolders` holds every folder from the game root to the target, without delete sharing, during each write and recovery undo. Hard-link variants not reproducible. Evidence: run 46656058378 |
| RISK-002 | Medium | Mod lifecycle | **Bulk runs don't execute the plan that was previewed.** In a bulk change (profile switch, several mods), each mod's plan is rebuilt just before it runs. The comment explains why, but the user approved a different plan. A run that fails part-way leaves some mods changed; that is reported per mod, and Undo is available. | `Deployment/ModLifecycleService.cs` L244–283 | `LifecycleTests.Bulk_run_refuses_a_change_that_no_longer_matches_its_preview` | **Fixed in S01.** Confirmed first: a shared file the preview kept was deleted (run 46654832425). Fix: `ModLifecycleService.PreviewDifference` (D-014). Evidence: run 46656058378 |
| RISK-003 | Medium | Archive security | **The 7z/RAR decoder may allocate memory before any byte limit applies.** A crafted archive can declare a very large LZMA dictionary, and SharpCompress allocates it while opening or extracting. The byte and time limits in `WriteFile` come too late to stop that. | `Infrastructure/Archives/ArchiveStager.cs` L189, L238–244 | A crafted 7z with a huge dictionary in a test with a memory cap | S03 |
| RISK-004 | Low | Database | **No integrity check at startup, and `synchronous` is not set explicitly.** It relies on the default of the bundled SQLite build. A damaged database is found only when a query fails. | `Infrastructure/Database/ObsidianDatabase.cs` L48–70 | `PRAGMA integrity_check` on a damaged copy; read `PRAGMA synchronous` at runtime | S05 |
| RISK-005 | Low | Nexus downloads | **Downloads are verified by size only.** There is no comparison against a provider hash, so a corrupted but full-length file is accepted. It is later recorded by its own SHA-256 in the library. Check that the Nexus API actually exposes a usable file hash before designing this. | `Providers/Downloads/SafeDownloader.cs` L170–176 | Read the Nexus API contract; mocked test with a wrong hash | S04 |
| RISK-006 | Low | Nexus downloads | **Large slow downloads are cut off every 30 minutes.** The shared `HttpClient` timeout of 30 minutes covers the whole download. The download resumes next time, but the user sees a failure. | `Desktop/Composition/NexusServices.cs` L31 | Mocked slow server in a test | S04 |
| RISK-007 | Low | Installer | **Upgrades leave files that a newer version no longer ships.** There is deliberately no wildcard pre-install delete, because deleting a folder by wildcard is unsafe. .NET loads assemblies through `deps.json`, so stale files should be inert. | `installer/ObsidianMM.iss` | Install an older build, then a newer one with a file removed; check the folder | **Open.** Not addressed in S07 (run 46641886712); the MSI removes old files through MajorUpgrade, the setup still doesn't. Next: manifest-based removal of only files the previous version installed |
| RISK-008 | Low | Build / CI | **Inno Setup isn't pinned.** CI uses whatever version is preinstalled on the runner, or the latest from Chocolatey. | `tools/release/build-installer.ps1`; `.github/workflows/ci.yml` | — | **Open.** Not addressed in S07. WiX is pinned (5.0.2, D-010); Inno Setup still isn't |

## Missing functionality

| ID | Area | What is missing | Owner input needed | Phase |
|---|---|---|---|---|
| MISS-001 | Real-world | No real game has been tested (Wukong and Stellar Blade are fixture-only; both profiles are `IsVerified = false`). | Run SMOKE_TEST_WUKONG.md | S10 |
| MISS-002 | Nexus | Public app registration and SSO. The app uses a personal API key, which is fine for testing only. | Register with Nexus Mods, or decide "testing only" | S04 (prep) / release |
| MISS-003 | Release | Code signing: releases are unsigned, with visible notice. **S07:** signing path built; it runs only with owner-provided secrets and only accepts signatures Windows reports Valid; self-tested with a throwaway certificate (run 46641886712). No real certificate tested | Decide: stay unsigned, or provide a certificate | Release |
| MISS-004 | Branding | **"OG branding / OG logo" is not defined anywhere in the repository.** **S07:** a placeholder icon is in place on the exe, window, shortcuts, setup and MSI (D-009); the real logo is still missing. There are **seven** themes, while the stabilization plan asks for **eight**. | Provide or approve the logo, and name or describe the eighth theme | S08 |
| MISS-005 | Save backups | No warning that Steam Cloud may overwrite a restored save. | — | S02 or S10 |
| MISS-006 | Performance | No search across mod records, so the "10k records < 200 ms" target cannot be measured. | — | S09 |
| MISS-007 | Stellar Blade | Mods that need UE4SS, and `LogicMods`, are refused: no reviewed framework profile exists. | Decide whether it is wanted | Later |
| MISS-008 | QA | No run on consumer Windows 10/11 or on reference hardware; CI is Windows Server. | Run the clean-install and installer scripts plus `--measure` | S10 |

## Maintainability

| ID | Area | Finding | Phase |
|---|---|---|---|
| MAINT-001 | Desktop | `MyModsViewModel` is about 1,800 lines across four partial files (archive check, install, lifecycle, verification). It is the largest change-risk area for new features. | S06 |
| MAINT-002 | CI | `ShellHarness` (about 600 lines) drives every screenshot in one class. | S09 |
