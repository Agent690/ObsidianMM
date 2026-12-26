# Bug tracker (stabilization)

## Documentation correction · 27 December 2026

The [user guide](../guides/USER_GUIDE.md) previously stated that no game had been tested and linked readers to an obsolete download heading. It now distinguishes [owner-reported Wukong results](../GAME_COMPATIBILITY.md) from the pending full smoke test and points to [Windows installation](../../README.md#install-the-windows-pre-alpha). No product defect or release gate changed.

## BUG-055 Screenshot harness validated layout at a clamped work-area size

| ID | Sev. | Finding | Status |
|---|---|---|---|
| BUG-055 | Medium (CI harness only; no product behavior) | Hosted CI run 51787534863 (screenshot job) failed with 259 PNGs and exit -532462766, while 1,710 hosted tests and the package/developer-tools jobs passed. The actual hosted runner monitor dimensions and the hosted exception text were NOT captured. Likely cause: a small work area clamps the window below the intended 2048 x 1152 capture size, so the professional My Mods layout was validated at the wrong size. Local unmodified base produced 261 screenshots and 1,708 tests. | Deterministic LOCAL SIMULATED reproduction, RED commit `6d923a781879ffdcac9d65609ba2fc6987b23117`, uses a simulated clamped 1280 x 672 work area and gives the same exit code and 259 images as hosted CI, with a precise `InvalidOperationException` (workspace 971, details below the list). This strongly supports the same failure site; it does not show that the hosted monitor was 1280 x 672, which was not directly observed. Two earlier fixes failed because of WPF size-trigger settling. Final fix, tested code commit `5245cfbee6cb3714ccea66fb58b2ad2bc0b42b77` (base main `ac752cf0001f4502b7f66c3d1650e79ecdf1d347`): pin synthetic host dimensions only during validated capture, normal Flush/arrange, strict geometry checks before render, restore in `finally`. Local GREEN. After [PR #212](https://github.com/Agent690/ObsidianMM/pull/212) merged, [main CI 51949095464](https://github.com/Agent690/ObsidianMM/actions/runs/51949095464) passed on `65e1a64`. The initial hosted failure's exact cause remains unconfirmed. See the [test matrix](TEST_MATRIX.md#a00-screenshot-harness-intended-layout-validation-2026-12-26). |

## My Mods workspace layout regression (2026-12-25, pre-merge)

| Finding | Severity | Status |
|---|---|---|
| Content-sized workspace could reflow below the list on a wide viewport; trial ViewportWidth binding caused a zero viewport on details navigation. | Medium, feature-branch only | Reproduced by the new geometry assertion (986-unit workspace) and header reveal test (zero viewport); corrected with a normal stretch grid and capped first column. Final wide/compact and existing safety fixture assertions passed. Hosted CI pending. |

## BUG-054 Maximum UI scale exceeds per-monitor work area

| ID | Sev. | Finding | Status |
|---|---|---|---|
| BUG-054 | Medium (P1 accessibility/safety UI) | Physical owner-PC test at Windows 200%, app Size 150%, 1280 x 672 DIP work area: clipped Settings actions, Task Center controls, footer and blocked-plan Cancel. Keyboard cancellation left the synthetic mod disabled. ThemeService used a scaled minimum against stale system-DPI work area. | Local fix: cap shell min/max to native per-monitor work area, refresh on DPI/location/appearance/work-area changes, and use actual client width for responsive layout. Automated native WPF constrained-window and Cancel checks pass; physical post-fix 200% Windows / 150% app size passed on the owner PC. PR #207 and import-order follow-up #208 merged; [main CI 51751877865](https://github.com/Agent690/ObsidianMM/actions/runs/51751877865) green. |

## BUG-053 My Mods plan Cancel clipped at short window height

| ID | Sev. | Finding | Status |
|---|---|---|---|
| BUG-053 | Medium (P1 accessibility/safety UI) | Reproduced on the owner PC at Windows 100%, app Size 115%, approximately 1266 x 714 visible window pixels. Enabling an unverified synthetic mod showed the blocked plan but clipped Cancel and its keyboard focus; Tab then Space still cancelled. The vertically unbounded plan StackPanel measured its content before the action row. | Local fix: reserve the action row first and scroll the complete safety details separately without changing the commands or safety checks. Red/green geometry assertion and physical mouse cancellation passed. PR #206 merged; [main CI 51667516008](https://github.com/Agent690/ObsidianMM/actions/runs/51667516008) green. Later physical DPI sweep and maximum-scale follow-up are recorded under BUG-054. See [test matrix](TEST_MATRIX.md#bug-053-my-mods-plan-cancel-clipped-at-short-window-height). |

## BUG-052 Launch reuses checks from before the optional backup

| ID | Sev. | Finding | Status |
|---|---|---|---|
| BUG-052 | Medium | Source review found that `DiagnosticsViewModel.CheckAndLaunchAsync` used the initial Mod Doctor result and installation after awaiting a save backup. A newly running game, changed installation, or newly blocking mod state could be missed. | Local changes add shared operation coordination, a fresh scan after backup, and final installation and process checks. Windows verification is pending. See the [test matrix](TEST_MATRIX.md#bug-052-launch-revalidation-and-save-status). |

## BUG-051 Overview squeezed on 1000-1460 wide windows

| ID | Sev. | Finding | Status |
|---|---|---|---|
| BUG-051 | Low | Seen on the owner's PC (build 19, maximized, about 1456 wide) and in CI screenshots `overview-1-game.png` (1280x900) and `cyan-overview-1000x700-narrow.png` from run 50472327078: the Overview's two columns (3:2, `OverviewView.xaml`) left about 110 px for the tile value, so "Not checked" wrapped, and the "Needs you" Why text ran one or two words per line. | Fixed in PR #203: below a page width of 1040 the Overview is one column (game, Needs you, then the summary tiles); at 1040 and wider it keeps two equal columns. CI screenshots from run 50476478650 show both values on one line and Needs you under the game. The two-column layout is not in any CI screenshot, so it was not checked visually. See the [test matrix](TEST_MATRIX.md#bug-051-overview-squeezed-on-1000-1460-wide-windows). |

## BUG-050 My Mods status line not seen after Check files

| ID | Sev. | Finding | Status |
|---|---|---|---|
| BUG-050 | Low | On the owner's PC (build 19, 2026-12-19) the first Check files click showed no "Checked N file(s)" line, and the page stopped scrolling at the button row. Later runs of Check files and every Disable, Enable, Uninstall and Undo did show their line, sometimes only after a second scroll. `InstalledModsViewModel.CheckFiles` (`InstalledModsViewModel.cs:928-949`) always sets `LifecycleStatus`, and the line is bound in `MyModsView.xaml:467-469`. | Reproduced 2026-12-25 on installed `e5ded8d`: all 863 file hashes matched, but status clipped until a second scroll. Latest-main fixture `a49bfb2` failed the same geometry assertion. Local fix docks a bounded summary outside the scrolling list and hides it while a safety plan is pending. Red/green WPF harness passed both window sizes. PR #209 merged; [main CI 51760301059](https://github.com/Agent690/ObsidianMM/actions/runs/51760301059) green. Installed old build unchanged. See [test matrix](TEST_MATRIX.md#bug-050-my-mods-status-line-not-seen-after-check-files). |

## BUG-049 Undo uninstall loses load-order position and the "works" mark

| ID | Sev. | Finding | Status |
|---|---|---|---|
| BUG-049 | Low | On the owner's PC (build 19, 2026-12-19), undoing the uninstall of BNW No-Intro Fix put it last in the load order and showed it as "Not confirmed". `ModLifecycleService.RestoreUninstalledAsync` (`ModLifecycleService.cs:468-473`) registers a new mod version, which takes the next sort order (`SqliteModRepository.cs:93`). The uninstall snapshot (`SqliteModRepository.RemoveInstalled`) did not record the sort order or the owner's compatibility record. | Fixed in PR #202: the snapshot keeps the active profile's sort order and the installation's compatibility notes, and undo writes them back (`SqliteModRepository.RestoreDetails`). Undo entries saved before have neither and restore as before. See the [test matrix](TEST_MATRIX.md#bug-049-undo-uninstall-loses-load-order-position-and-the-works-mark). |

## BUG-048 Undo uninstall summary said no game files change

| ID | Sev. | Finding | Status |
|---|---|---|---|
| BUG-048 | Low | On the owner's PC (build 19, 2026-12-19), the Undo uninstall plan for BNW No-Intro Fix said "No game files change. Puts back 1 uninstalled mod." while its detail listed `Add b1\Content\Paks\~mods\No-Intro_P.pak`. `SafetyConfirmation.ForLifecycle` counted only deployment-plan steps, and a restored mod's files are deployed from the library copy outside them. | Fixed in PR #201: the files of each restored enabled mod count as added. See the [test matrix](TEST_MATRIX.md#bug-048-undo-uninstall-summary-said-no-game-files-change). |

## BUG-047 Watched-folder archives dated in the future

| ID | Sev. | Finding | Status |
|---|---|---|---|
| BUG-047 | Low | `DownloadFolderWatcher.ReconcileAsync` (`DownloadFolderWatcher.cs:153-156`) measured a file's age only from its modified time. An archive with a modified time in the future, for example copied from a PC with a wrong clock or saved by a tool that keeps the server's time, never counted as finished: it was never taken, and because it stayed "unstable" the folder was rescanned every 2 seconds for as long as ObsidianMM ran. Found in the owner-requested code audit (2026-12-14). Not linked to BUG-028: the owner's idle measurement did not record watched folders. | Fixed: age counts from the modified time or from when the file was first seen unchanged, whichever is earlier. A file must still stay unchanged for the minimum age. Tests: `DownloadFolderWatcherTests.An_archive_dated_in_the_future_is_taken_once_it_has_stayed_unchanged`, `…A_new_archive_still_waits_the_minimum_age_from_when_it_was_first_seen`. Before-run [49285989937](https://github.com/Agent690/ObsidianMM/actions/runs/49285989937) failed the first; after-run [49287252463](https://github.com/Agent690/ObsidianMM/actions/runs/49287252463) passed both. |

## BUG-046 Nexus download names that open Windows devices

| ID | Sev. | Finding | Status |
|---|---|---|---|
| BUG-046 | Medium | `NexusService.SafeFileName` (`NexusService.cs:272`) checked device names against the name without its last extension, so `CON.tar.gz` and `nul.mod.zip` passed; Windows reads the part before the first dot, so on Windows 10 these open the console or null device instead of a file. `CONIN$`, `CONOUT$`, `COM0`, `LPT0` and the superscript forms were missing, and trimming ran before characters were removed, so `mod.zip .` kept a trailing space. The name comes from the Nexus file list, which the mod's uploader writes. Found in the owner-requested code audit (2026-12-14). Archive entries were not affected: `ArchivePathRules` already reads the part before the first dot. | Fixed: the name is trimmed after characters are removed and must pass `ArchivePathRules.Normalize`, the same rules archive entries use; otherwise the download is saved as `nexus-<mod>-<file>.<ext>`. Tests: `NexusTests.Download_file_names_are_made_safe` (9 new cases). Before-run [49280950478](https://github.com/Agent690/ObsidianMM/actions/runs/49280950478) failed all 9; after-run [49282376478](https://github.com/Agent690/ObsidianMM/actions/runs/49282376478) passed. |

## BUG-045 Mod names from Nexus file names

| ID | Sev. | Finding | Status |
|---|---|---|---|
| BUG-045 | Low | A mod's name came straight from its archive's file name (`InstallService.ModName`, `InstallService.cs:386`), so Nexus downloads showed the mod id, the version twice, an upload time and a random suffix. Owner's screenshot of build 14 (Frameworks page, 2026-12-10): "Wukong Gun Mod 0.11.1 1586 0.11.1 2026-12-01T16-09Z DjwWjVVWX". | Fixed in PR #171 (`ModNamesTests`, `LifecycleTests.A_nexus_download_installs_under_a_tidy_name`, `…shown_tidy_and_left_unchanged_in_storage`; after-run 48549924860) |

## BUG-044 Stale Mod Doctor save-backup finding

- The 2026-12-10 02:20 Wukong diagnostics listed “Your saves have never been backed up” in Mod Doctor and recorded a verified six-file pre-launch backup in the same export. `CheckAndLaunchAsync` kept the report it built before the backup.
- After a verified launch backup, the current report drops its informational save-backup finding. Other findings and the original check time are retained. See the [test matrix](TEST_MATRIX.md#bug-044-stale-mod-doctor-save-backup-finding). BUG-052 supersedes this report update with a fresh scan after the backup.


## BUG-043 Download queue test cleanup race

| ID | Sev. | Finding | Status |
|---|---|---|---|
| BUG-043 | Low (tests only) | `DownloadQueueTests.Cancelling_a_queued_download_removes_it_from_the_queue` releases the download gate and returns without waiting for the queue's worker, so `StorageFixture.Dispose` (line 52) can try to delete the database while the worker still has it open: `IOException: The process cannot access the file 'obsidianmm.db'`. Seen once in run 48510081765 attempt 1; attempt 2 passed. The queue-capacity test had the same teardown pattern. | Both tests now await an idle queue before cleanup. [Windows verification](https://github.com/Agent690/ObsidianMM/actions/workflows/ci.yml?query=branch%3Afix%2Fdownload-queue-test-cleanup) |

## BUG-042 Field outlines

| ID | Sev. | Finding | Status |
|---|---|---|---|
| BUG-042 | Medium | Text boxes, password boxes and list boxes drew their edge with `BorderSubtleBrush`, the elevated surface colour (`ThemeService.cs:148`, `Controls.xaml:398,442,590`), so the edge did not show on raised panels and was faint elsewhere in all nine themes. WCAG 2.2 SC 1.4.11 asks for 3:1. Found while checking the V2 design kit. | Fixed in PR #157 (`ThemeTokens.ControlBorder`, `ControlBorderBrush`; after-run 48389009264) |

## BUG-040 and BUG-041 (from AUDIT-01)

| ID | Sev. | Finding | Status |
|---|---|---|---|
| BUG-040 | Medium | One game folder can be registered as two installations through an 8.3 short name, a `subst` drive or a junction (`InstallValidator.cs:31`, `Schema.cs:38`). Each gets its own lock and ownership table. See [SECURITY_AUDIT.md](SECURITY_AUDIT.md#11-edge-inputs-audit-01-2026-12-09), A1. | Fixed in PR #150 (`FolderIdentityTests`, `GamesViewModelTests`; after-run 48341379597) |
| BUG-041 | Low | A process running as the same user can hold the single-instance pipe open with no time limit, blocking link hand-over until restart (`SingleInstance.cs:53`). A2 in the same section. | Fixed in PR #151 (`SingleInstanceTests`; after-run 48347781456) |

## BUG-039 Reinstall preview

- Reinstall's preview showed only the removal (`ModLifecycleService.cs:592-596`); after the removal a new install plan was built and run (`:510`) without being compared with anything the user saw.
- Fixed: the preview lists the files to put back, and the rebuilt plan must match them. Tests in [TEST_MATRIX.md](TEST_MATRIX.md#bug-039-reinstall-preview).

## BUG-033 Reused transaction numbers

- After a database restore, transaction numbers repeat (`Schema.cs:119`). Backup folders `tx-{id}` collided (`SafeFiles.cs:116` CreateNew), so an uninstall failed; `DeploymentJournal.Complete` overwrote the earlier completed journal; and `Recover` could roll an interrupted change forward because a different change with the same number had committed.
- Fixed with per-run backup folders, non-overwriting journal completion and a plan-hash check in recovery. Tests in [TEST_MATRIX.md](TEST_MATRIX.md#bug-033-reused-transaction-numbers).

## BUG-032 On/off state saved with the files

- Disable and Enable committed the file change, then saved the mod's on/off state in a separate call (`ModLifecycleService.cs:421-428`). A crash between them left the database saying the opposite of the game folder, and startup recovery saw a committed change and did nothing more.
- Fixed with `EnabledChange` saved inside the commit transaction. Tests in [TEST_MATRIX.md](TEST_MATRIX.md#bug-032-onoff-state-saved-with-the-files). Uninstall, Reinstall and undo of an uninstall followed in PR #153 ([tests](TEST_MATRIX.md#bug-032-follow-up-uninstall-reinstall-and-undo-uninstall)); version-switch rollback now also uses the deployment commit to save the previous version’s enabled state. See the [Windows interruption cases](TEST_MATRIX.md#bug-032-version-switch-rollback).

## BUG-038 LICENSE and similar files

- Documentation was recognised by extension only (`FrameworkLayouts.cs:19`, `UnrealPackageClassifier.cs:27`). The B1CSharpLoader 1.2.0 release ships `LICENSE` with no extension, so the framework was refused as having unknown files; pak mods with `LICENSE`, `COPYING` and similar files were refused the same way.
- Fixed with `DocumentationNames`. Tests in [TEST_MATRIX.md](TEST_MATRIX.md#bug-038-license-and-similar-files).

## BUG-037 Archive worker report checked against disk

- The main process used the sandboxed archive worker's report as given (`ArchiveStager.cs:108`): file list, risk labels, sizes and hashes. A compromised or buggy worker could label a DLL as data, hide an extra file in staging, report a wrong hash, or report an installer as data.
- Fixed with `StagedFolderVerifier` (owner's patch). Tests in [TEST_MATRIX.md](TEST_MATRIX.md#bug-037-archive-worker-report-checked-against-disk).

## BUG-031 Maximum security after install

- Maximum security refused code only at install (`InstallPolicy.cs:119`). Enable, Reinstall, Repair, version switch, Vanilla Mode, profile switches and undo checked only `FrameworksAllowed` (`ModLifecycleService.cs:195,505,558`), so code installed under Balanced could be put back after switching to Maximum.
- Fixed with `LifecycleGame.Security` and one `CodeRefusal` check; removal and switch rollback are never blocked. Tests in [TEST_MATRIX.md](TEST_MATRIX.md#bug-031-maximum-security-after-install).

## BUG-030 Network time-outs

- HttpClient's 2-minute time-out (`NexusServices.cs:34`) arrives as a `TaskCanceledException` that no provider caught. The queue showed it as Cancelled and never retried (`NexusDownloadQueue.cs:369`); Frameworks and My Mods let it escape the command, so WPF closed the app; one unexpected exception stopped the download worker for good (`_worker ??=`); the release-list cap was skipped without Content-Length.
- Fixed as described in [HANDOVER.md](HANDOVER.md#bug-030-network-time-outs). Tests in [TEST_MATRIX.md](TEST_MATRIX.md#bug-030-network-time-outs).

## BUG-029 Single instance

- A second launch ran storage set-up and recovery against the running copy: it deleted imports in progress, stopped its downloads, marked a live change rolled back without the game lock, and crashed on `DeploymentRefusedException` if that copy was deploying (`App.xaml.cs:123,155`, `DeploymentCoordinator.cs:427-436,467`).
- Fixed with `InstanceLock`, `StartupGate` and `PendingLinks`; recovery skips a game another window holds. Tests in [TEST_MATRIX.md](TEST_MATRIX.md#bug-029-single-instance).

## BUG-034 Confirm profile deletion

- `ProfileRow.DeleteCommand` called the profile store on the first click. The test-first run confirmed immediate deletion and missing explicit automation names on row actions in three views.
- Profiles now request deletion and execute it only after separate confirmation. Profiles, Backups and watched-folder removal share a confirmation control. The active-profile database guard remains in place. [Windows regression run](https://github.com/Agent690/ObsidianMM/actions/runs/47417142216) · [Windows fix verification](https://github.com/Agent690/ObsidianMM/actions/runs/47419573429)

## Security council follow-up: MSIX bundles

The installer extension filter covered `.msix` and `.appxbundle` but did not include `.msixbundle`, which fell through as data. Added the bundle extension to the case-insensitive blocked set used during archive staging. The existing installer policy theory now covers this extension.

## Security council fixes

| Finding | Change |
|---|---|
| Framework provenance and scan wording | Use an unverified-code label for layout classification and explain Windows account permissions and the Balanced and Maximum policies at approval. |
| Shared profile relationships | Import the inactive profile selection only. Existing shared rules stay in place. The import tells the user to review source rules and add trusted ones through the editor. |
| External Nexus links | Hold a redacted destination for explicit confirmation. The signed link stays in memory. Dismiss clears it and a second external request cannot replace it during review. |
| Archive paths and download hosts | Refuse Windows short-name patterns and COM0/LPT0, extend blocked file types, and require exact Nexus and GitHub download hosts. |

## Obsidian Glass V2 — U03 Overview

The first Overview shipped in #78 (MISS-010). U03 addresses the cramped summary and makes Quick actions visible on the page when the shell rail is closed. Recent activity and storage figures remain open pending validated sources. See [TEST_MATRIX.md](TEST_MATRIX.md#u03-overview).

## Save recovery lifecycle

| ID | Sev. | Finding | Correction |
|---|---|---|---|
| BUG-025 | High | A fresh restore could replace an unresolved record. | Block unrelated restores. Confirm and revalidate an explicit return to the verified pre-restore snapshot. |
| BUG-026 | High | A pending restore's snapshots could be deleted. The in-process gate did not coordinate separate app instances. | Use a save-operation file lease. Refuse deletion of referenced snapshots and require confirmation for ordinary deletion. Retention stays inside the same lease. |
| BUG-027 | Medium | An invalid recovery record could escape startup recovery handling. | Validate the record before recovery and preserve it for review if unreadable or invalid. |

Status: all three fixed in 08043fa (2026-12-03, on `main`), with tests in `SaveBackupTests`; see the [test matrix](TEST_MATRIX.md#save-recovery-lifecycle).

Baseline: `main` at **521b14e** (2026-12-01). Found in the S00 audit by reading the code and the existing tests. **No runtime code was changed in S00.**

## Obsidian Glass V2 — U07 Nexus and Downloads

The queue row kept its original name and unknown size when the provider supplied them after the download began. The page also offered Retry after the queue lost the original link. U07 updates the row when metadata arrives, checks retry eligibility, and shows how to get another link. Account text previously described a stored key as a connection. The first U07 screenshots also showed a Cancel button on an expired job with no scheduled work, and the footer counted it as downloading. The follow-up hides Cancel on such rows and counts running transfers separately. See [TEST_MATRIX.md](TEST_MATRIX.md#u07-nexus-and-downloads).

## Undefined resource names (#95)

Found on 2026-12-03 while checking the Obsidian Glass V2 blueprint against the code.

| ID | Sev. | Area | Finding | Evidence | Status |
|---|---|---|---|---|---|
| BUG-024 | Medium | Diagnostics | `DiagnosticsView.xaml` used `DangerBrush` and `BorderBrush`, which no theme defines. WPF draws nothing for a missing key, so blocking Mod Doctor findings lost their red border and label, and the finding cards and the log box had no border. | `ResourceKeyTests.Every_dynamic_resource_a_view_uses_is_defined` (7 themes): run 47095095003 fails in all 7 | Fixed in #95 (run 47096233562): `ErrorBrush` and `BorderSubtleBrush` |
## Obsidian Glass V2 — U06 Games

Game cards lacked full-path copy controls, and long paths wrapped through the card. The scan gave text feedback without a progress indicator. The four new XAML checks failed on the baseline before this correction. See [TEST_MATRIX.md](TEST_MATRIX.md#u06-games) for the test and screenshot evidence.

## UI audit (#91, #94)

Found on 2026-12-03 by reading all 53 CI screenshots of `main` at 14813c9 (run 47083903463) and the XAML.

| ID | Sev. | Area | Finding | Evidence | Status |
|---|---|---|---|---|---|
| BUG-018 | Medium | Sidebar | After compact spacing was turned off (or Cancel), sidebar items kept the compact height (39 instead of 48 units) and their text was cut off. The new padding did not make them measure again. | Harness `CheckSidebarItems`: run 47091744062 fails at the screenshots; `ThemeService.RemeasureOpenWindows` | Fixed in #94 (run 47092961131) |
| BUG-019 | Low | My Mods | "Files in the game folder" hung below the details card's border instead of inside it. | `UiAuditXamlTests.The_mod_details_card_holds_its_file_list` | Fixed in #91 |
| BUG-020 | Low | Profiles | The drop-down lists under Mod relationships used the light Windows look on the dark theme. | `UiAuditXamlTests.Drop_down_lists_have_a_dark_style` | Fixed in #91 |
| BUG-021 | Low | Diagnostics | Long log lines ran off the right edge of the log box. | `UiAuditXamlTests.The_log_wraps_long_lines` | Fixed in #91 |
| BUG-022 | Low | Readability | Section titles were the same size as captions (13), so headings did not stand out, and 16 places set text to 13. | `ReadabilityTests.No_text_is_smaller_than_14`, `UiAuditXamlTests.Text_sizes_keep_titles_above_body_and_body_above_captions` | Fixed in #91 |
| BUG-023 | Low | Diagnostics | The "Check and launch" card has empty space under its buttons. Cosmetic. Cause: the launch status line was always visible, empty. | `diagnostics-1-doctor-and-storage.png` (run 47092961131); fixed in PR #122: RED run 47367925569, GREEN run 47369055814 ([TDD evidence](tdd/bug-023.tdd.md)) | Fixed |

## Obsidian Glass V2 — U08 Frameworks and Profiles

The Frameworks page displayed official GitHub links that the browser launcher silently refused. A game with no known layouts could still offer the archive shortcut. U08 limits the shortcut to offered layouts and allows only the declared framework homepages alongside existing Nexus Mods URLs. See [test evidence](TEST_MATRIX.md#u08-frameworks-and-profiles).

## Obsidian Glass V2 — U09 Backups and Diagnostics

The restore confirmation promised a fresh backup even when finishing interrupted-restore recovery uses an existing snapshot. Current-save measurement could also show zero after a failed measurement. The preview now distinguishes ordinary restore, blocked or unchanged plans, and pending recovery. The current-save size is omitted when the measurement has no positive result. See [test evidence](TEST_MATRIX.md#u09-backups-and-diagnostics).

## Obsidian Glass V2 — U12 Theme consistency

Crimson Shadow’s primary hover label measured 3.81:1, below 4.5:1. Its raw accent on an elevated surface measured about 2.81:1. The hover fill now moves away from the label colour. Interactive accent text uses `AccentTextBrush`, and shared outlines and progress use `FocusBrush`. See [test evidence](TEST_MATRIX.md#u12-theme-consistency).

## Obsidian Glass V2 — U13 DPI and performance

The single-line shell header clipped the verification chip in narrow windows. At smaller effective widths the same layout could clip the game or profile selector. The old high-DPI screenshot cases rendered more pixels while keeping the same logical layout size. The shell wraps and shortens its header at the tightest widths, constrains overlays, and reserves room for the scrollable page. The DPI cases shrink the logical client before rasterizing and check shell bounds and page-body height. See [test evidence](TEST_MATRIX.md#u13-dpi-and-performance).

## Obsidian Glass V2 — U10 Settings

The Settings page had no read-only summary of required protections and no preference for interface detail. U10 adds both through the Settings view and the existing appearance storage. [Test evidence](TEST_MATRIX.md#u10-settings) covers legacy preferences and confirms the safety panel has no switches.

## Appearance storage failures

| ID | Sev. | Area | Finding | Evidence | Status |
|---|---|---|---|---|---|
| BUG-016 | Medium | Per-game appearance | An exception from the game-theme store escaped game selection. | `AppearanceViewModel.UseGame`, `PerGameThemeTests.A_failed_theme_read_uses_the_shared_theme_and_keeps_the_saved_override` | Game selection uses the shared theme and reports the read error. The stored override can be loaded when the game is selected again. |
| BUG-017 | Medium | Appearance Apply | A failed game-theme write left the saved shared settings out of sync with the view model. Applying only a shared change also attempted an unchanged game-theme write. | `AppearanceViewModel.Apply`, `PerGameThemeTests` | Each successful write updates the saved state. Cancel restores the actual saved values, and Apply retries only pending changes. |

## Save-restore approval and rollback finalization (#87)

| ID | Sev. | Area | Finding | Evidence | Reproduced | Status |
|---|---|---|---|---|---|---|
| BUG-014 | Medium | Save restore | The save folder could change after preview and confirmation could apply a different restore plan. | `SaveBackupService`, `BackupsViewModel`, `SaveBackupTests` | New or changed saves, [before 47066953665](https://github.com/Agent690/ObsidianMM/actions/runs/47066953665) | The service now compares the exact previewed paths and hashes before writing or creating a pre-restore backup. A stale preview requires fresh approval. [After 47067281492](https://github.com/Agent690/ObsidianMM/actions/runs/47067281492) |
| BUG-015 | Medium | Deployment recovery | An already-finished rollback could leave SQLite marked running if finalization stopped partway. | `DeploymentJournal`, `DeploymentCoordinator`, `JournalDamageTests` | Startup and targeted recovery, [before 47066953665](https://github.com/Agent690/ObsidianMM/actions/runs/47066953665) | Recovery reconciles the stored state and archives a clean terminal rollback without replaying file changes. A damaged journal still blocks for review. [After 47067281492](https://github.com/Agent690/ObsidianMM/actions/runs/47067281492) |

## CQA-05 archive worker follow-up (#75)

| ID | Sev. | Area | Finding | Evidence | Reproduced | Status |
|---|---|---|---|---|---|---|
| BUG-013 | Low | Archive staging | An unavailable mutex caused extraction to throw without reporting retained staging. The existing retained-staging message gave no cleanup timing. | `ArchiveStager.cs`, `ArchiveWorker.cs`, `ArchiveCheckViewModel.cs` | Windows tests reproduced the refusal and message failures. [Before 46939238293](https://github.com/Agent690/ObsidianMM/actions/runs/46939238293) | Use a session-local mutex and preserve the refusal state through the worker. Startup retries cleanup once staging is free. [After 46940096005](https://github.com/Agent690/ObsidianMM/actions/runs/46940096005) |
| RISK-013 | Low | Archive staging | A session-local mutex cannot coordinate staging cleanup between Windows sessions sharing the same library. | Windows file-lease fixture in `ArchiveStagerTests` | Fixture models an independently held file lease. Two interactive sessions and older app versions were not tested. | A Windows filesystem lease protects updated workers and cleanup processes across sessions. Older builds use the global mutex only. [After 46940096005](https://github.com/Agent690/ObsidianMM/actions/runs/46940096005) |

## BUG-036 NuGet scan errors

- `.github/workflows/release-build.yml` accepted a report from a failed NuGet scanner and could print that no vulnerabilities were found. A forced scanner exit 17 with parseable JSON reproduced the misleading output in [Windows run 47417230828](https://github.com/Agent690/ObsidianMM/actions/runs/47417230828).
- Capture the native exit code before parsing. Require valid report JSON with checked projects and preserve the High/Critical threshold. [Normal Windows CI passed.](https://github.com/Agent690/ObsidianMM/actions/runs/47418014926)

## CQA-04 (2026-12-02, Codex: #66, #67, #68)

Codex's step-2 tickets from [NEXT_PHASE_ROADMAP.md](NEXT_PHASE_ROADMAP.md), merged on 2026-12-02. RISK-011 was never
assigned. Claude Code reviewed all three independently at 9feeb6c: no defect found (first recorded in #72, which #76
reverted).

| ID | Sev. | Area | Finding | Evidence | Reproduced | Status |
|---|---|---|---|---|---|---|
| BUG-011 | Low | Archive staging | A blocked worker could leave an archive check waiting indefinitely after Windows refused to stop it. | ArchiveWorker.cs, ArchiveStager.cs, ArchiveModels.cs, ArchiveCheckViewModel.cs, StorageServices.cs and archive worker and staging tests, commit d8e28bc | Yes, [test-first run 46911284759](https://github.com/Agent690/ObsidianMM/actions/runs/46911284759) | Waits up to 10 seconds after attempting to stop the worker, enough to give ordinary process shutdown time while bounding the extra wait. Logs and reports preserved staging. Cleanup skips it while extraction holds the staging lock. [Windows CI 46912676640](https://github.com/Agent690/ObsidianMM/actions/runs/46912676640). Merged as 34822b7 (#67). Independent review by Claude Code on 2026-12-02: no defect found. |
| BUG-012 | Low | Diagnostics | SQLite and database integrity exceptions escaped the Retry mod recovery command. | DiagnosticsViewModel.cs and DiagnosticsPagesTests.cs, commit 3b3ea17 | Yes, [test-first run 46911280750](https://github.com/Agent690/ObsidianMM/actions/runs/46911280750) | Reports the database error in Diagnostics, keeps the backups, clears the busy state and logs the exception locally. [Windows CI 46912680331](https://github.com/Agent690/ObsidianMM/actions/runs/46912680331). Merged as 2fb41ee (#66). Independent review by Claude Code on 2026-12-02: no defect found. |
| RISK-012 | Low | Release workflow | Workflow actions relied on movable major tags and the manual draft reused the NuGet cache written by CI. | .github/workflows/ci.yml, release-build.yml and release-draft.yml, commit f6a4443 | Source review | Pins all 11 action references to the commits behind their official tags. The manual draft disables setup-dotnet caching. CI retains it. [Windows CI 46911455678](https://github.com/Agent690/ObsidianMM/actions/runs/46911455678). Merged as 72af521 (#68). Independent review by Claude Code on 2026-12-02: no defect found. |

## CQA-03 (2026-12-02)

| ID | Sev. | Area | Finding | Evidence | Reproduced | Status |
|---|---|---|---|---|---|---|
| BUG-010 | Low | Deployment recovery | A crash after a temporary file was copied into the game folder but before its name was journaled left a hidden `.omm-<id>.tmp` that recovery did not know about, and so never removed. Recovery's own restore from a backup wrote an unjournaled temporary file too. No data was lost; the leftover was an orphaned copy. | `Deployment/DeploymentCoordinator.cs` `WriteTemporary`, `RestoreBackup` | Yes: six `CrashRecoveryTests` cases failed in run 46887664728 (crash between copy and record, three steps; a partly written file; a crash during recovery's restore; and the ownership control) | **Fixed** (D-022): the name is journaled before the copy; recovery removes a named plain file that never got a "written" record and leaves unnamed ones alone. Run 46888759706, PR #64 (merged as 70f02ed) |

## CQA-02 audit findings (2026-12-02)

Found by reading the code at `main` a4465e6 and running what can run on Linux without NuGet
([NEXT_PHASE_ROADMAP.md](NEXT_PHASE_ROADMAP.md), section 2). Branch `stabilization/cqa-02-audit-repairs`.

| ID | Sev. | Area | Finding | Evidence | Reproduced | Status |
|---|---|---|---|---|---|---|
| BUG-008 | Medium | My Mods | A check started from Downloads or Nexus (`ShellViewModel.CheckInMyMods`, `async void`) skipped the page's busy guard. A second check replaced the first's `CancellationTokenSource`. The first to finish disposed it and set it to null, the second's `finally` threw `NullReferenceException`, and the app closed. A check started during an install also cleared the install's busy flag. | `Desktop/ViewModels/ArchiveCheckViewModel.cs` `CheckAsync`; `ShellViewModel.cs` L59–63 | Test written: `MyModsViewModelTests.A_check_started_from_another_page_while_one_is_running_is_refused_and_the_running_one_finishes`. Passed on Windows (run 46882664777). Not run against `main` before the fix | Fixed: `CheckAsync` refuses while My Mods is busy, logs why and returns false; the page now also says so (`Check.Notice`, test `A_refused_check_says_so_on_the_page_until_the_next_check`: failed in run 46881529414, passed in run 46882664777) |
| BUG-009 | Low | Archive worker | `Process.Start` for the CQA-01 archive worker can throw `Win32Exception` (for example security software blocking child processes). No caller catches it, so it reached the `async void` handler and closed the app. A failed `Kill` could do the same. | `Desktop/Platform/ArchiveWorker.cs` | Not reproduced; no test makes `Process.Start` fail. The worker itself ran in the screenshot harness's archive checks (run 46882664777) | Fixed: reported as a refusal ("nothing was unpacked"); a failed `Kill` is tolerated and the wait still runs |
| RISK-009 | Low | Input validation | Validation patterns ended in `$`, which in .NET also matches before a final newline. The download key is checked after URL decoding, so `key=abc%0A` was accepted. A profile file's `archiveSha256` with a trailing newline was accepted (it is not checked for control characters). The secret-name and database-backup patterns had the same anchor. | `Providers/Nexus/NxmLink.cs`, `Core/Profiles/ProfileManifest.cs`, `Infrastructure/Security/DpapiSecretStore.cs`, `Infrastructure/Database/ObsidianDatabase.cs` | Yes: `ProfileManifestTests.Untrusted_files_are_rejected_with_a_reason("hash with a trailing newline")` fails on `main` (198/199) and passes after (199/199). `NexusTests` case added; both passed on Windows (run 46882664777) | Fixed: anchored with `\z` |
| RISK-010 | Low | Startup | Maintenance switches were honoured anywhere on the command line, even next to an `nxm://` link, which comes from a web page. `--measure` and `--screenshots` write files to a path given on the command line. Whether a browser can smuggle extra arguments through the `"%1"` handler was not tested. | `Desktop/App.xaml.cs` `OnStartup` | Not reproduced; no automated test. The app's own switches still work in CI (self-check, screenshots, measure: run 46882664777) | Hardened: with an `nxm://` argument present, every switch is ignored |

Follow-ups landed after this audit. CQA-03 fixed temporary-file journaling (BUG-010). CQA-04 bounded worker shutdown
(BUG-011), handled database errors during recovery retry (BUG-012), and pinned workflow actions (RISK-012).
[SECURITY_AUDIT.md](SECURITY_AUDIT.md#10-residual-risks-added-2026-12-02) describes the current worker restrictions.
See [the next-phase roadmap](NEXT_PHASE_ROADMAP.md#step-2-close-what-cqa-01-left-open-after-step-1) for the merged changes and evidence.

## CQA-01 independent review follow-ups

**Status: all nine repaired.** The repairs below were made in fd7320c, the same commit that added this table; the
column describes the repair, not open work. Tested on Linux, then verified on Windows in main run 46868214049 at
a4465e6: 943 tests passed (Core 198, Desktop 159, Integration 586), the startup self-check, and 51 installer and
package checks including the S07 upgrade cleanup. See [TEST_MATRIX.md, "CQA-01 repairs"](TEST_MATRIX.md#cqa-01-repairs).
The remaining real-world installer tests (upgrade over an older install on an ordinary PC) belong to S10 in the
[release checklist](RELEASE_CHECKLIST.md).

| Severity | Finding | Repair (fd7320c) |
|---|---|---|
| High | Save recovery rebuilt its deletion and overwrite set at startup, after saves might have changed. | Persist the approved paths and before/after hashes. Reject unexpected changes. Legacy markers without the original plan require review. Fixture tests cover interrupted restores, new saves and unexpected byte changes. |
| High | An I/O failure after ownership committed could unwind files while keeping committed owner rows. | Treat the database commit as final. Retry journal finalization at startup. A fixture injects an I/O failure after commit and checks both disk and ownership. |
| High | Startup rollback could change files while the game was running. | Defer rollback, keep deployment blocked, and offer a retry in Diagnostics. A fixture verifies no file changes until the process exits. |
| Medium | Cleanup treated a predictable or suffix-matching filename as proof of ownership. | Use per-operation temporary names, record verified deployment temps, and remove the save-folder suffix sweep. Leave unverified leftovers for review. |
| Medium | Inno upgrade cleanup validated manifest text without checking reparse points in the destination path. | Check plain paths and hold parent directories through file cleanup. Verify the compiled setup and upgrade behavior on Windows. |
| Medium | Nexus appended some partial responses without proving identity. | Require matching resource, validator, byte range and total before append. Mock HTTP covers ambiguous validators and ranges. |
| Medium | The archive deadline could not stop a blocked parser read. | Run desktop extraction in a separate process. On deadline or cancellation, stop the worker before cleaning staged files. The staging cancellation test uses an injected worker. Windows self-check exercises the actual worker. |
| Medium | Disabling or uninstalling NXM support discarded the prior association. | Save and restore prior values while the app owns the command. Use the same registry path from both uninstallers. Registry tests use isolated Windows keys and require Windows execution. |
| Build | Linux locked WPF restore used a different DPAPI dependency graph. | Select a dedicated lock file for cross-targeting, keeping the native Windows lock files. |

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
| BUG-006 | Medium | Mod lifecycle | **A partial bulk run did not say what it changed, ignored cancellation, and carried on after a change it could not undo.** Found in S06 while testing every stop point. When a bulk run stopped because the game started, the mods after the stop were not reported as not attempted, and the result had no "N of M changed" summary saying what Undo would restore. Cancelling did not stop the run: the next change was not reported as cancelled. When a change failed and its undo found a file it had not written, the run went on to the next mods instead of stopping for review. | `Deployment/ModLifecycleService.cs` `ApplyAsync`; `Desktop/ViewModels/MyModsViewModel.Lifecycle.cs` (before S06) | Yes: `LifecycleTests.A_bulk_run_stopped_because_the_game_started_says_what_changed_and_undo_restores_exactly_that` (4 stop points), `A_cancelled_bulk_run_keeps_what_changed_undoable` (4) and `A_change_that_could_not_be_undone_stops_the_run_and_says_it_needs_review` failed: 9 cases (run 46706696659) | **Fixed in S06.** The run checks for cancellation before each change and stops after a change that needs review; mods after a stop are reported "not attempted"; the result starts "N of M changed" and says what Undo restores ("Undo restores all 2."), or that a change needs review in Diagnostics first. Evidence: run 46708136949 |
| BUG-007 | High | Performance | **My Mods froze for minutes with many installed mods.** Found in S09 by the 10,000-record measurement. Opening My Mods with 10,000 installed mods took 101–121 s: WPF built every row, and the Frameworks page, which refreshes after every reload of the list, read each mod's files with its own database query (17.9–18.5 s per refresh, about three refreshes per open). Mod Doctor, dependency checks and the install preview's framework check read files the same way. | `Desktop/ViewModels/FrameworksViewModel.cs` `Refresh`; `Views/MyModsView.xaml` installed list | Yes: `--measure` search section, runs 46738279783 (open 120.7 s / 101.0 s) and 46742667005 (breakdown) | **Fixed in S09.** One query reads every installed mod's files (`IModRepository.GetInstalledFiles`, `LifecycleTests.Installed_files_read_at_once_are_the_same_as_reading_each_mod`); the list is virtualized and shows at most 200 rows. Open: 1.0 s, Frameworks refresh 95 ms (run 46746668270). Mod Doctor, dependency checks and the install preview use the same read; their timing was not measured |

### Root cause and fixing change

Status on 2026-12-02. "Fixed by" names the pull request and its merge commit on `main`; the before and after runs are
in each row above and in [TEST_MATRIX.md](TEST_MATRIX.md).

| ID | Status | Root cause | Fixed by |
|---|---|---|---|
| BUG-001 | Fixed (S02) | Save restore wrote files one by one with no journal of its own, so nothing at startup knew about an interrupted restore | #47 (a7b0352) |
| BUG-002 | Fixed (S02) | The journal reader stopped at the first unreadable line and trusted only the records before it | #47 (a7b0352) |
| BUG-003 | Fixed (S02) | Restore copied to the temp file without flushing it before the rename | #47 (a7b0352) |
| BUG-004 | Fixed (S02) | `Recover` did not treat a running transaction whose journal had no readable "begin" record as an orphan | #47 (a7b0352) |
| BUG-005 | Fixed (S02) | The files to delete came from the preview and were not re-hashed right before deletion | #47 (a7b0352) |
| BUG-006 | Fixed (S06) | `ModLifecycleService.ApplyAsync` did not check for cancellation between mods, did not mark mods after a stop as not attempted, did not stop after a change that needed review, and wrote no summary | #51 (merged at 723a1d3) |
| BUG-007 | Fixed (S09) | The Frameworks refresh read each installed mod's files with its own database query, and the installed list built a row for every mod | #55 (87b027e) |
| RISK-001 | Fixed (S01) | Links were checked by path, then the write used the path again (check-then-use) | #46 (80fed5c) |
| RISK-002 | Fixed (S01; partial runs in S06) | Bulk runs rebuilt each mod's plan just before running it without comparing it with the preview | #46 (80fed5c); #51 |
| RISK-003 | Not reproducible as written; limit gap fixed (S03) | Decoder memory limits were not set by ObsidianMM before each staging | #48 (1bb3039) |
| RISK-004 | Fixed (S05) | No integrity check at startup; `synchronous` left to the SQLite build's default | #50 (c80037b) |
| RISK-005 | Fixed (S04) | Nexus file lists carry no hash, and nothing else checked the downloaded bytes against Nexus's record | #49 (3855332) |
| RISK-006 | Fixed (S04) | One 30-minute `HttpClient` timeout covered the whole download instead of a read timeout | #49 (3855332) |
| RISK-007 | Fixed (S07 repairs) | The setup copied new files over old ones and had no manifest-based removal (a wildcard delete is unsafe and was never added) | #53 (4438484) |
| RISK-008 | Fixed (S07 repairs) | The build used whichever Inno Setup the runner had, or the latest from Chocolatey | #53 (4438484) |

## Risks

| ID | Sev. | Area | Finding | Evidence | How to confirm | Phase |
|---|---|---|---|---|---|---|
| RISK-001 | Medium | Deployment safety | **Link checks are path-based (TOCTOU).** Checks run by path (`EnsureNoLinksOnPath`, `EnsurePlainFile`), then the write uses the path again. A folder swapped for a junction in between would be followed. Blueprint §7 asks for handle-identity checks right before writes. Exploiting it needs write access to the game folder as the same user (THREAT_MODEL: same-user tampering is out of scope for prevention, in scope for detection). | `Deployment/SafeFiles.cs` L45–99; `DeploymentCoordinator.cs` L311–318, L366–373, L534–536 | `SwapTests` (5 cases) | **Fixed in S01.** Confirmed first: a swap before the temp write put a file outside the game folder (run 46654832425). Fix: `SafeFiles.HoldFolders` holds every folder from the game root to the target, without delete sharing, during each write and recovery undo. Hard-link variants not reproducible. Evidence: run 46656058378 |
| RISK-002 | Medium | Mod lifecycle | **Bulk runs don't execute the plan that was previewed.** In a bulk change (profile switch, several mods), each mod's plan is rebuilt just before it runs. The comment explains why, but the user approved a different plan. A run that fails part-way leaves some mods changed; that is reported per mod, and Undo is available. | `Deployment/ModLifecycleService.cs` L244–283 | `LifecycleTests.Bulk_run_refuses_a_change_that_no_longer_matches_its_preview` | **Fixed in S01.** Confirmed first: a shared file the preview kept was deleted (run 46654832425). Fix: `ModLifecycleService.PreviewDifference` (D-014). Evidence: run 46656058378 |
| RISK-003 | Medium | Archive security | **The 7z/RAR decoder may allocate memory before any byte limit applies.** A crafted archive can declare a very large LZMA dictionary, and SharpCompress allocates it while opening or extracting. The byte and time limits in `WriteFile` come too late to stop that. | `Infrastructure/Archives/ArchiveStager.cs` L189, L238–244 | `ArchiveCorpusTests` (11 cases, each under 256 MiB allocated and 60 s). **Not reproducible as written** with SharpCompress 0.50.11: it checks a declared LZMA, PPMd or RAR dictionary against `DictionarySizeLimits` (64 MiB) before allocating, and grows LZMA2 history only from decoded data. A 1.5 GiB LZMA2 dictionary, on the file data or on the header, staged within budget. **Real gap found:** those limits are process-wide; once raised elsewhere, a 1.5 GiB LZMA dictionary was accepted, and refusals were reported as "damaged" (run 46681351490) | **Fixed in S03.** `ArchiveStager` re-applies its own limits before every staging and reports `TooMuchMemory` with a clear message (D-016). Evidence: run 46682926920 |
| RISK-004 | Low | Database | **No integrity check at startup, and `synchronous` is not set explicitly.** It relies on the default of the bundled SQLite build. A damaged database is found only when a query fails. | `Infrastructure/Database/ObsidianDatabase.cs` L48–70 | `DatabaseIntegrityTests` (5). Before the fix (run 46698152089): a damaged table page went unnoticed and startup wrote to the file; a damaged header escaped as a raw `SqliteException`, which the app's startup handler does not catch (a crash); migration backups were never pruned (8 kept). `synchronous` was already FULL by the bundled SQLite's default (not reproducible), now set explicitly | **Fixed in S05.** `quick_check` before any write; `DatabaseDamagedException`; the app offers the latest migration backup and keeps the damaged file aside; 5 newest backups kept; `synchronous = FULL` on every connection (D-018). Evidence: run 46699516285 |
| RISK-005 | Low | Nexus downloads | **Downloads are verified by size only.** There is no comparison against a provider hash, so a corrupted but full-length file is accepted. It is later recorded by its own SHA-256 in the library. Check that the Nexus API actually exposes a usable file hash before designing this. | `Providers/Downloads/SafeDownloader.cs` L170–176 | **Checked first:** Nexus file lists carry no hash (official `Nexus-Mods/node-nexus-api` types, commit f3f9728); the only provider check is v1 `md5_search` (reverse lookup by MD5). Tests: `NexusTests.A_download_is_verified_against_the_MD5_Nexus_records_for_this_file`, `A_download_Nexus_does_not_confirm_is_deleted_and_not_imported` (×2), `When_Nexus_cannot_confirm_the_file_it_is_kept_and_marked_not_verified`; all failed before the fix (run 46688008436) | **Fixed in S04.** MD5 of the download checked with `md5_search`: not this mod file → deleted, not imported, job failed; Nexus unreachable → kept and marked "not verified" (D-017). Evidence: run 46689520759 |
| RISK-006 | Low | Nexus downloads | **Large slow downloads are cut off every 30 minutes.** The shared `HttpClient` timeout of 30 minutes covers the whole download. The download resumes next time, but the user sees a failure. | `Desktop/Composition/NexusServices.cs` L31 | `NexusTests.A_stalled_download_stops_after_the_read_timeout_and_keeps_what_arrived` and `A_download_is_streamed_so_the_size_limit_stops_it_early`, through an `HttpClient` as the app uses it. **Worse than described** (run 46688008436): the body was read fully into memory before anything was written (a 64 MiB body was read before a 1 MiB limit applied), so a cut-off download left nothing to resume | **Fixed in S04.** Bodies are streamed (`ResponseHeadersRead`); a 60-second read timeout replaces the 30-minute total and keeps what arrived; the `HttpClient` timeout (2 min) covers API calls and headers only. Evidence: run 46689520759 |
| RISK-007 | Low | Installer | **Upgrades leave files that a newer version no longer ships.** There is deliberately no wildcard pre-install delete, because deleting a folder by wildcard is unsafe. .NET loads assemblies through `deps.json`, so stale files should be inert. | `installer/ObsidianMM.iss` | `installer/ObsidianMM.iss`; `tools/release/test-installer.ps1`, upgrade step: before the fix a file only the previous `FILES.sha256` listed was still there after the upgrade (run 46725982746) | **Fixed in S07 (repairs).** The setup reads the previous `FILES.sha256` before installing and afterwards removes only files it listed that this version doesn't ship: plain relative paths inside the program folder, and only if their hash still matches; then folders that became empty. Changed files, user files and paths outside the folder are kept and named in the setup log. Evidence: run 46727776356 |
| RISK-008 | Low | Build / CI | **Inno Setup isn't pinned.** CI uses whatever version is preinstalled on the runner, or the latest from Chocolatey. | `tools/release/build-installer.ps1`; `.github/workflows/ci.yml` | `test-installer.ps1` requires the pinned version from a hash-checked download. Before the fix the setup was built with the runner's preinstalled `C:\Program Files (x86)\Inno Setup 6\ISCC.exe`, version unknown (reported 0.0.0.0) (run 46725982746) | **Fixed in S07 (repairs).** CI installs Inno Setup 6.7.4 from the official GitHub release, only if its SHA-256 matches the pinned value and its signature is Valid from Pyrsys B.V.; any other version is refused; Chocolatey is no longer used (D-020). Evidence: run 46727776356 |

## Missing functionality

| ID | Area | What is missing | Owner input needed | Phase |
|---|---|---|---|---|
| MISS-001 | Real-world | The owner reported a working mod on Wukong Steam build `21393610` on 2026-12-10. The full smoke checklist remains pending. Stellar Blade remains fixture-tested. | Run [SMOKE_TEST_WUKONG.md](../guides/SMOKE_TEST_WUKONG.md) | S10 |
| MISS-002 | Nexus | Public app registration and SSO. The app uses a personal API key, which is fine for testing only. | Register with Nexus Mods, or decide "testing only" **S04:** design note written: `NEXUS_SIGN_IN_DESIGN.md` (OAuth with PKCE after registration) | S04 (prep) / release |
| MISS-003 | Release | Code signing: releases are unsigned, with visible notice. **S07:** signing path built; it runs only with owner-provided secrets and only accepts signatures Windows reports Valid; self-tested with a throwaway certificate (run 46641886712). No real certificate tested | Decide: stay unsigned, or provide a certificate | Release |
| MISS-004 | Branding | **Closed in S08.** The owner merged the original cyan shard and Obsidian Pro in PR #100. All nine icon sizes were verified in the app EXE, setup EXE and MSI. Eight themes passed Windows contrast tests in run 47140244795. | — | S08 |
| MISS-005 | Save backups | No warning that Steam Cloud may overwrite a restored save. | — **Done in S02:** the restore preview mentions Steam Cloud for Steam games (`SaveBackupTests.The_restore_preview_mentions_Steam_Cloud_for_a_Steam_game`) | S02 or S10 |
| MISS-006 | Performance | No search across mod records, so the "10k records < 200 ms" target cannot be measured. **Done in S09:** search across installed mods (name, version, archive file name; every word must match). With 10,000 synthetic installed mods in `--measure`, the slowest of four searches took 57 ms on the CI runner (run 46746668270). Reference hardware not measured yet (owner) | — | S09 |
| MISS-007 | Stellar Blade | Mods that need UE4SS, and `LogicMods`, are refused: no reviewed framework profile exists. | Decide whether it is wanted | Later |
| MISS-008 | QA | Clean install and upgrade checks on supported consumer Windows configurations and reference-PC benchmarks are pending. Owner diagnostics cover an existing Windows installation. | Run the clean-install and installer scripts plus `--measure` | S10 |
| MISS-009 | Readability | **Text too small and blurry** (owner, 2026-12-02): captions down to 11 units, a wide glow, see-through panels and faint disabled controls. **Fixed in #74 (D-023):** a Size setting (default 115 %), solid panels, a thin glow, a 13-unit floor and 60 % disabled controls. Before: run 46932506019 (30 new cases fail); after: run 46933395642 | — | Readability |
| MISS-010 | Overview | **The Overview page was an empty placeholder** ("Planned for Phase 11", long after Phase 11), the right panel's Quick actions always said "None yet", and the top bar always said "Game status unknown". **Done in #78:** the page, quick actions and status. Before: run 46946307807 (7 new cases fail) | — | UI |
| MISS-011 | My Mods | **No details for an installed mod and no right-click menus** (DESIGN_SYSTEM.md: details pane, context menus). **Done in #79:** a read-only details pane with the mod's files in the game folder, and a right-click menu on every row. Before: run 46962817985 (11 new cases fail) | — | UI |
| MISS-012 | My Mods | **No way to narrow the installed list except the search** (DESIGN_SYSTEM.md: filters). **Done in #80:** filter chips with counts, combined with the search; kept per game while ObsidianMM runs (saving them between runs is not done). Before: run 46967340171 (5 new cases fail) | — | UI |
| MISS-013 | My Mods | **The installed list could not be sorted** (DESIGN_SYSTEM.md: sorting). **Done in #85:** sort chips; display order only, the load order never changes. Before: run 47061098554 (5 new cases fail) | — | UI |
| MISS-014 | My Mods | **Filters were forgotten when ObsidianMM closed** (DESIGN_SYSTEM.md: saved filters). **Done in #86:** each game's filter and sort are kept in the database. Before: run 47065364827 (5 new cases fail) | — | UI |
| MISS-015 | Appearance | **No density setting** (DESIGN_SYSTEM.md: density). **Done in #88:** "Compact spacing" in Settings → Appearance → Size tightens panels, buttons, sidebar items and list rows; saved with the other appearance settings. Before: run 47069668143 (10 new cases fail). After: run 47070907855, all green | — | UI |
| MISS-016 | Shell | **The game could only be changed on the Games page** (DESIGN_SYSTEM.md: quick game switch). **Done in #89:** the top bar's game chip opens a game switcher, and Ctrl+K offers "Switch to <game>". Before: run 47074138273 (10 new cases fail). After: run 47076429139, all green | — | UI |
| MISS-017 | Appearance | **One theme for every game** (DESIGN_SYSTEM.md: "optional per-game preference"). **Done in #90:** "Use this theme only for <game>" in Settings → Appearance; the theme follows the game in use. Before: run 47081539264 (10 new cases fail). After: run 47082681262, all green | — | UI |

## Maintainability

| ID | Area | Finding | Phase |
|---|---|---|---|
| MAINT-001 | Desktop | `MyModsViewModel` is about 1,800 lines across four partial files (archive check, install, lifecycle, verification). It is the largest change-risk area for new features. **Done in S06.** Measured first: one class of 1,991 lines in five partial files (commit c80037b). Now four child view models with unchanged member names: `ArchiveCheckViewModel` (441 lines), `InstallPreviewViewModel` (542), `VerificationPanelViewModel` (281) and `InstalledModsViewModel` (634, lifecycle and updates), sharing a `MyModsContext`; the page view model is 125 lines and resets every part when another game is chosen, in the same order as before. Behaviour unchanged: 917 tests pass and every My Mods screenshot matches the S05 baseline (runs 46710310567, 46713456510, 46716117607, 46718337261; TEST_MATRIX.md, "S06") | S06 |
| MAINT-002 | CI | `ShellHarness` (about 600 lines) drives every screenshot in one class. **Done in S09:** one file per page (`ShellHarness.<Page>.cs`); the core file is 262 lines; same screenshots (run 46746668270) | S09 |
