# Handover

## GitHub front page · 27 December 2026

- Branch `docs/github-front-page` from `15f2251667288452dd6c2096f7af93bcd45fdfcd` ([baseline CI](https://github.com/Agent690/ObsidianMM/actions/runs/52013067932)). Updated README, CONTRIBUTING, SECURITY, SUPPORT, docs/guides/USER_GUIDE.md and the stabilization handover, test matrix and bug tracker.
- Grouped install choices and screenshots, moved full build commands to Contributing and corrected the scope of Wukong evidence. License, assets, workflows and application files unchanged.
- Checks: source blob comparison, `git diff --check`, focused heading and PNG checks. Windows checks delegated to PR CI. Review the GitHub layout before merging. Stable release HOLD.

## Documentation review · 27 December 2026

- Scope: `docs/vnext-evidence-index` from `ca4757dc944d3566b25f49e8a1ba3b3afb1f4ff1`. Updated root and docs READMEs, docs/ARCHITECTURE.md and the stabilization CURRENT_STATUS, RELEASE_CHECKLIST, BUG_TRACKER, TEST_MATRIX and HANDOVER pages. No application or workflow changes.
- Evidence: [merged changes](CURRENT_STATUS.md#merged-vnext-changes) and hosted runs checked against PRs #212–215. BUG-055 now includes the post-merge run. Local fixture counts remain tied to the original tested code.
- Validation: Git blob comparison for eight source documents, `git diff --check` and a focused check of added relative links and headings. Windows build and tests were not run locally. Check the documentation PR's own CI before integration.
- Decision: documentation prepared for review. Stable release HOLD pending S07, S09, S10, S11 and owner decisions. No real-game testing or phase advancement.

## A01 application workflow pilot (2026-12-26)

- Local branch `vnext/a01-application-pilot`, exact green main base `65e1a646ffd61321d7f447c1f704ce096fb8e889` (A00 PR #212, hosted run 51949095464). Tested A01 code `2f4cae8fc0b9f342132253f2ca65b726518d5d60`. RED `bad6540423571f9b6afd4d1b5db080c404b79020`; pure GREEN `f88c2b252df560c5c283045426735231498c9371`; baseline characterization `26b6059`.
- `Application/Mods/ArchiveClassificationQuery.cs` owns pure ordered classification selection. `Desktop/Composition/ModServices.cs` supplies the existing classifier and game catalog. `ArchiveCheckViewModel` renders the returned active profile, displayed result and fallback fits; staging, targets, conflict checks, cleanup, install approval and writes remain in their original owners. No XAML, dependencies, schema, adapter, AI or appearance changes.
- Verified local Windows SDK 10.0.116 / locked restore: Release build 0 warnings/errors; 1,733 tests passed (265 Core, 425 Desktop, 1,043 Integration), 0 failed/skipped in the selected suite. Two live NXM registry tests deliberately excluded on the owner PC; full hosted CI remains pending. Format verification: 0 of 364 files. Startup self-check exit 0; fixture screenshot harness exit 0 with the same 261 PNG names and strict layout marker PASS. The screenshot harness ran before test-only review/import edits; production source remained identical.
- Claude Code implemented; Codex independently reviewed the actual diff with no blockers. Three low-severity test-coverage recommendations were addressed: fixed two-profile fixture, first NeedsChoice selection, active-game install preview invalidation. Final suite repeated after formatting. Known pre-existing full-page behavior: an unsupported active adapter throws in InstalledMods verification; isolated archive-check fallback is tested, not a claim that the entire page supports invalid installations.
- Local only. No push, install, game-file changes, new theme or A02. Owner review and hosted CI required; stable release HOLD. Evidence is in the team A01-evidence directory, including accepted-build.log, accepted-tests.log, final-format-verified.log, final-self-check.txt, final-screenshots and codex-independent-review.txt.


## A00 baseline: screenshot harness intended-layout fix (2026-12-26)

- Branch `vnext/a00-baseline`. Exact tested code commit `5245cfbee6cb3714ccea66fb58b2ad2bc0b42b77`; RED commit `6d923a781879ffdcac9d65609ba2fc6987b23117`; base main `ac752cf0001f4502b7f66c3d1650e79ecdf1d347` (PR #211, My Mods professional table workspace). Tracked as BUG-055 in the [bug tracker](BUG_TRACKER.md).
- Problem: hosted CI 51787534863 failed the screenshot job (259 PNGs, exit -532462766) while 1,710 hosted tests and the package/developer-tools jobs passed. The actual hosted runner monitor dimensions and hosted exception text were NOT captured. Likely cause: a small work area clamped the window below the intended capture size, so the layout was validated at the wrong size. Local unmodified base: 261 screenshots, 1,708 tests.
- Deterministic LOCAL SIMULATED reproduction (RED): a simulated clamped 1280 x 672 work area with intended 2048 x 1152 gave the same exit code and 259 images as hosted CI, with a precise `InvalidOperationException` (workspace 971, details below the list). Evidence strongly supports the same failure site; the hosted monitor being 1280 x 672 was not directly observed.
- Solution: the first two green approaches failed because of WPF size-trigger settling. Final fix pins synthetic host dimensions only during validated capture, uses normal Flush/arrange, runs strict geometry checks before render and restores in `finally`. Only the harness changed (`src/ObsidianMM.Desktop/Harness/ShellHarness.Dpi.cs` and related harness code); no product behavior, deployment, verification policy or game data. The stale RED comment in `ShellHarness.Dpi.cs` was reworded to describe validation inside the intended capture.
- Local validation (GREEN): locked restore succeeded earlier with SDK 10.0.116 and an isolated offline pinned package feed; Release build 0 warnings/errors; screenshot process exit 0 with the same 261-file manifest, wide table/side details and compact details-below marker PASS; `--self-check` exit 0; `dotnet format --verify-no-changes --no-restore --verbosity diagnostic` exit 0 (0 of 362 files formatted); tests with `FullyQualifiedName!~NxmRegistrationTests`: 265 Core + 419 Desktop + 1,024 Integration = 1,708 passed, 0 failed, 0 not executed. Two live registry tests excluded on the owner PC. See the [test matrix](TEST_MATRIX.md#a00-screenshot-harness-intended-layout-validation-2026-12-26).
- Review: independent exact-diff review (Codex) conditional APPROVE FOR OWNER REVIEW, no functional defects, only the stale RED comment, now corrected.
- Not done: no push, hosted CI rerun, app install, game-file change or A01 advance.
- Owner direction: a single basic neutral appearance with no selectable themes is a separate, later UI phase. The existing neutral branch is preserved and untouched here.
- **PASS local; HOLD hosted CI rerun on the pushed commit, owner review and stable release.**

## My Mods Professional Table Workspace (2026-12-25)

- Owner-approved layout on isolated branch `ui/mymods-professional-table-workspace` from exact main `0d91af07f84a0b0cc89a157491d7375b0984eba1` (tree `8fb53aa8d67f7a7eda406cab7ad38dd0a42f63ea`). Pinned archive, file, compatibility, update and undo commands; search any nonempty library; explicit version/files/compatibility columns; existing filter, sort, bulk, context menu, keyboard and virtualized row behavior. Existing details now sit beside the table on wide viewports and below on smaller viewports; nonprimary management controls sit below the table.
- Changed `src/ObsidianMM.Desktop/Views/MyModsView.xaml`, `ViewModels/InstalledModsViewModel.cs`, `Harness/ShellHarness.Dpi.cs`, `Harness/ShellHarness.MyMods.cs` (all under the Desktop project); `tests/ObsidianMM.Desktop.Tests/InstalledModsSearchTests.cs` and `tests/ObsidianMM.Integration.Tests/ProfessionalModWorkspaceTests.cs`. No deployment, verification policy, installed game, package dependency or installer changed.
- tests-first red: short-library search and three layout tests failed as expected. Root cause of later wide-layout regression: content-sized left-aligned stack measured 986 units, below wide threshold, and a trial viewport binding could become zero during navigation. Final solution uses the scroll content's native grid layout with a capped first column, not a self-referential viewport binding. No change to the existing reveal behavior.
- Final Windows fixture build: SDK 10.0.116, locked restore, `dotnet build ObsidianMM.slnx -c Release --no-restore` 0 warnings/errors; `dotnet test ObsidianMM.slnx -c Release --no-build --filter "FullyQualifiedName!~NxmRegistrationTests"` passed 1,708 (Core 265, Desktop 419, Integration 1,024). Two live registry registration tests deliberately excluded on the owner's PC; hosted CI should run the full suite. `ObsidianMM.exe --self-check` exit 0; `--screenshots <absolute fixture directory>` exit 0 with 261 captures, including actual wide and compact geometry, constrained Cancel and immediate integrity result.
- Installed owner's executable SHA-256 remains `29597621F0619123A2CB184CB2EB03A35D8779E21B8FE5387E3CA077F4D6A7EB`. All application execution in the redesign was synthetic fixtures; no new real-game qualification or installation. Existing theme resources and verification gates retained.
- Format verification exit 0. Two synthetic performance runs: startup 947/901 ms, working set 208.7/126.4 MiB, maximum search over 10,000 records 7.9/40.2 ms, maximum theme switch 0.5/11 ms. First idle sample 3.872% machine CPU had 315 Input operations and 37 layouts (Diagnostics); second quiet Overview sample 0%, no layouts. All five targets met on the quiet run; first sample is retained, not a qualifying idle run.
- **PASS local fixture layout and regression; HOLD hosted CI, owner visual acceptance, independent review and production release.** See [test matrix](TEST_MATRIX.md#my-mods-professional-table-workspace-2026-12-25).

## Repository organization and CI hygiene (2026-12-25)

- Base main `ca7052e`: [CI 51760301059](https://github.com/Agent690/ObsidianMM/actions/runs/51760301059) green. Owner approved documentation/CI optimization and a branch inventory, with **no deletion**. Isolated worktree `chore/repo-optimization-20261225`. No application, installer, test project, lock file, release or game-data change.
- Added [current status](CURRENT_STATUS.md) and links from README/docs index; reconciled the three recent merged bug fixes and the release checklist while retaining historical build 20 and local HOLD evidence. S07, final S09 acceptance, S10, S11 and Nexus approval remain open.
- CI missing-lock behavior: red fixture showed missing lock file generated but exited 0; restore failure also skipped lock-artifact upload. Fix exits nonzero after generation and always uploads available lock data. Four scripted fake-dotnet cases passed (healthy, missing, stale, failed regeneration), plus upload condition. Parsed workflow YAML and compared against base: all three jobs, steps, permissions, triggers, artifact identities and release draft workflow preserved.
- D-012 requires both release records; retained both. Local in-memory ZIP benchmark on the six real files from prior candidate `a49bfb2`: compression level 6 produced 163,700,650 bytes (4.161/3.923 s); level 0 produced 164,863,490 bytes (0.223/0.210 s, +0.71% size). All archived file SHA-256 hashes matched in both levels. Changed only the `ObsidianMM` final-folder outer compression to 0; hosted timing still unmeasured. No artifact or screenshot evidence removed.
- Local validation, temporary SDK 10.0.405 override restored afterward: locked restore of all ten projects, Release build (0 warnings/errors), format verification, all 1,706 tests (265 Core, 420 Desktop, 1,021 Integration, 0 failed/skipped), startup self-check exit 0. Documentation links and Git diff checks passed. No hosted CI run for this optimization patch yet.
- Inventory: at the audit, 192 remote branches, including main; 177 ancestor-merged, nine patch-equivalent non-ancestors, five unmatched-patch branches. Reserved main, release/revert/Dependabot branches and non-ancestors for preservation/review. 168 initial candidates require separate exact deletion approval and current tip/PR checks. All remote branches retained.

**PASS local documentation/CI fixture checks and application regression tests; HOLD hosted CI, push, owner merge and stable release.**

## BUG-050 Check files result visibility (2026-12-25)

- Isolated branch `fix/bug-050-status-visibility` from main `a49bfb2` (all three CI jobs passed, run 51751877865). Reproduced on owner-installed `e5ded8d` and then tested on the latest main with a synthetic fixture. Existing owner verification and five enabled mods retained; 863 installed mod files exact, 883 independently hashed game/save/framework files unchanged.
- Changed `src/ObsidianMM.Desktop/Views/MyModsView.xaml` and `src/ObsidianMM.Desktop/Harness/ShellHarness.MyMods.cs`. The status is no longer inside the scrolling list; the bounded, accessible summary stays visible and yields to pending safety confirmation. Fixture regression red at normal viewport, green there and at maximum-scale constrained layout. No command, game-file or safety-policy changes.
- Windows SDK 10.0.405 local-only override (not staged). `dotnet build src/ObsidianMM.Desktop/ObsidianMM.Desktop.csproj -c Release --no-restore` passed 0 warnings/errors; `dotnet format ObsidianMM.slnx --verify-no-changes --no-restore` 0 of 361 files changed; `dotnet test ObsidianMM.slnx -c Release --no-restore` 1706/1706 pass; `ObsidianMM.exe --self-check` exit 0; `ObsidianMM.exe --screenshots <absolute fixture directory>` exit 0, 259 screenshots. See [test matrix](TEST_MATRIX.md#bug-050-my-mods-status-line-not-seen-after-check-files).
- **PASS local fixture verification; HOLD remote CI and stable release.** No new real-game smoke test, clean consumer Windows upgrade, signing, independent sign-off, push, merge or publication. Live installed app not updated.

## BUG-054 Maximum UI scale exceeds per-monitor work area

- Physical DPI sweep passed all five Windows scales at app Size 115%; maximum 200%/150% reproduced shell overflow including inaccessible mouse Cancel. Original display restored to 100% and synthetic fixture closed without enabling mods.
- Branch stabilization/s09-monitor-workarea from local tree d31fbec4362c57b4e63444c2ccf4da6d211dbe2c, matching main c69ca948. MonitorWorkArea reads actual native work area and window DPI; MainWindow caps min/max and refreshes sizing and responsive layout. Pure sizing tests and actual WPF constrained-window/blocked-plan harness checks added.
- Release build clean, 1706 tests pass, self-check and 258 screenshot captures pass. Physical post-fix 200%/150% passed all ten pages, four overlays, scrolling and mouse Cancel on the owner PC, fixture 0 enabled, no deployed PAK. Restored Windows 100% and fixture Size 115%; both fixtures closed. CI remains HOLD; no real-game test, push, merge or release. See [test matrix](TEST_MATRIX.md#bug-054-maximum-ui-scale-exceeds-per-monitor-work-area).

## BUG-053 My Mods plan Cancel clipped at short window height

- Owner-approved S09 physical fixture testing on main baseline 9bd71ad. Both baseline performance probes met all five targets. Physical 100% at default 115% app Size reproduced a clipped Cancel when the blocked plan consumed the page.
- Change: MyModsView.xaml uses a fixed action row and an independently scrolling plan body; no command or security policy changes. ShellHarness.MyMods.cs records the narrow Cancel geometry regression: red before, green after. See [test matrix](TEST_MATRIX.md#bug-053-my-mods-plan-cancel-clipped-at-short-window-height) and [bug tracker](BUG_TRACKER.md#bug-053-my-mods-plan-cancel-clipped-at-short-window-height).
- Final local Release build 0 errors/warnings; 1697 xUnit tests passed, self-check 0, screenshot suite 0 (258 captures). Physical mouse cancellation after fix left fixture unchanged. Local uncommitted checkpoint only; separate CI review, remaining physical DPI scales and owner authorization are required before advancing. No pushed changes, real game launches or release.

## BUG-052 Pre-launch revalidation and diagnostics feedback

- Local branch `fix/pre-launch-revalidation` from `c93b2ee`. `DiagnosticsViewModel` holds the existing operation gate through the optional backup, runs Mod Doctor again after the backup, and rechecks the active selection, required paths, available build fingerprint and process state before invoking the launcher. `InstalledModsViewModel`, `ProfilesViewModel`, `BackupsViewModel` and `ViewModelServices` coordinate the affected entry points.
- `DiagnosticsView` and `OverviewViewModel` show check progress. `BackupsViewModel` and `BackupsView` describe detected folders as candidates and mark old snapshots. `ModDoctor` and `SaveSnapshots` share the seven-day age rule with the desktop UI. A new verified launch snapshot refreshes the Backups timeline.
- `DiagnosticsPagesTests` exercises timing and UI state with a fake launcher and temporary game files. `DiagnosticsTests` covers the missing and stale snapshot findings. See the [test matrix](TEST_MATRIX.md#bug-052-launch-revalidation-and-save-status).
- `git diff --check` passed. Both edited XAML files parsed as XML and static checks found the progress and stale-warning bindings. `dotnet build ObsidianMM.slnx --no-restore`, `dotnet test tests/ObsidianMM.Desktop.Tests/ObsidianMM.Desktop.Tests.csproj --filter 'FullyQualifiedName~DiagnosticsPagesTests|FullyQualifiedName~OverviewViewModelTests|FullyQualifiedName~QuickGameSwitchTests'`, and `dotnet test tests/ObsidianMM.Integration.Tests/ObsidianMM.Integration.Tests.csproj --filter 'FullyQualifiedName~DiagnosticsTests|FullyQualifiedName~SaveBackupTests'` returned 127 because the SDK is absent.
- **HOLD for Windows verification.** An existing Windows environment with the repository SDK is needed to run the isolated fixtures and confirm WPF behavior. Changes from external processes are still possible between the last checks and the OS launch.

## Build 20 release-candidate evidence (2026-12-19)

- Draft pre-release `v0.1.0-alpha.1-build.20` from `main` at `e5ded8d` (after PR #203), created by release-draft run 50486052349 (not published). CI on that commit: run 50485284923 (0 warnings, 1018/265/402, self-check 0).
- The automated release-candidate checklist items are ticked with build 20's evidence: gitleaks, vulnerability scan, licence allow-list and SBOM, zip, setup and MSI install tests, signing self-test and manifest, assembled final folder, SHA-256 in the notes.
- CHANGELOG: the BUG-048, BUG-049 and BUG-051 entries moved from "Unreleased" under 0.1.0-alpha.1, so the version item is ticked.
- BUG-025 and BUG-026 (High) now say they were fixed in 08043fa; no Critical or High item is open. That owner gate is left for the owner to tick.
- Still open: S07 to S11 phase items, Nexus decision, signing, owner approval and publishing.

## BUG-051 fixed (2026-12-19)

- PR #203: the Overview switches to one column below a page width of 1040 (`WidthBelowConverter`, bound to the page ScrollViewer's `ViewportWidth`), in the order game, Needs you, summary. Wider pages keep two equal columns.
- Before-runs 50474317147 and 50475897350 failed on the new tests; after-run 50476478650 passed (1018/265/402, self-check 0). CI screenshots checked by eye; the two-column layout is not in any screenshot (not verified visually).

## BUG-049 fixed (2026-12-19)

- PR #202: Undo uninstall puts the mod back in its load-order place and keeps its compatibility notes, including the owner's "works in game". Before-run 50470148384 failed on the two new tests; after-run 50471616020 passed (1015/265/397, self-check 0).
- The details travel in the uninstall snapshot (JSON in `LifecycleHistory`), so no migration. Entries from before restore as they did (guard test).
- BUG-050 stays open until it can be reproduced.

## BUG-048 to BUG-050: findings from the owner-PC smoke test (2026-12-19)

- BUG-048 fixed in PR #201 (before-run 50466185775 failed on the new test; after-run 50466904946 passed, 1012/265/397, self-check 0): the Undo uninstall summary counts the files it puts back.
- BUG-049 open: Undo uninstall registers a new version, so the mod goes last in load order and loses the owner's "works" record. A fix needs the uninstall snapshot to keep the sort order and the record; the snapshot is stored as JSON in history, so older entries would just lack them.
- BUG-050 open, not reproduced: the first Check files line was not seen on the owner's PC. No fix without a reproduction.

## S10 lifecycle smoke test on the owner's PC (2026-12-19)

With the owner's approval ("You do them on my PC", game closed), Claude used the owner's screen on installed build 19:

- Recorded "It works in game" for all five Wukong mods; every row shows "OK".
- On BNW No-Intro Fix 0.1: Check files, Disable, Enable, Uninstall and Undo uninstall all completed, each after reading its plan. The last Check files reported "Checked 863 file(s): all are exactly as installed". The mod ends installed and enabled.
- Three UI findings, not yet fixed (TEST_MATRIX S10, "Wukong mod lifecycle on the owner's PC"): the Undo uninstall summary says "No game files change" although it adds a file; Undo puts the mod last in load order and drops its confirmation; My Mods sometimes stops scrolling short of the status line. Each needs a failing test first.

## S09 on the owner's PC

- **Branch:** `docs/s09-reference-pc` from `598ae5b`. Docs only.
- **Why:** the owner asked on 2026-12-19 to check whether the application works, and chose "Safe run only".
- **What ran:** a script Claude wrote to `C:\Users\archa\Downloads\obsidianmm-safe-check.bat`, started from File Explorer, ran the installed build 19 twice with `--measure` (temporary profile, synthetic records). Results: [TEST_MATRIX.md, "Owner's reference PC, build 19"](TEST_MATRIX.md#owners-reference-pc-build-19-2026-12-19). All S09 targets met.
- **Also:** re-adds the S04 note and the old-branches record from commit e70fc82, which GitHub never attached to PR #198 before it merged.
- **Left on the owner's PC:** `obsidianmm-safe-check.bat`, `obsidianmm-check.txt` and the two `obsidianmm-measure-*.json` files in Downloads (the session cannot delete files there).
- **Not verified:** the source of the folder dialog during run 1; the U13 display-scale walk-through.
- **S10 update:** the owner re-shared the four 2026-12-10 diagnostics exports and confirmed that all five enabled mods worked in game; recorded in `TEST_MATRIX.md` (S10 gameplay row). Reading the exports, UE4SS v4.0.0 and WukongUE4SS were never enabled together (v4.0.0 installed 20:48 UTC after WukongUE4SS was uninstalled at 18:13, removed at 20:59, WukongUE4SS reinstalled at 21:00). A suggested Mod Doctor warning for two copies of one framework was not built: every accepted UE4SS layout installs `b1\Binaries\Win64\dwmapi.dll`, and `DeploymentCoordinator.cs:120-123` refuses a second copy with different content.

## Release candidate 0.1.0-alpha.1

- **Branch:** `release/0.1.0-alpha.1` from `38fe55d`. [PR #199](https://github.com/Agent690/ObsidianMM/pull/199).
- **Why:** the owner chose "Release candidate 0.1.0-alpha.1" on 2026-12-17 (RELEASE.md step 5).
- **Changed:** `InformationalVersion` in `Directory.Build.props` from `0.1.0-prealpha` to `0.1.0-alpha.1` (`Version` stays `0.1.0`); the CHANGELOG "Unreleased" entries moved under `0.1.0-alpha.1 · release candidate, not yet published`, with an empty "Unreleased" above for later changes; the release checklist's version item points at this PR.
- **What it changes for builds:** the next draft release is named `v0.1.0-alpha.1-build.<run>` and its files carry the new version. Nothing is published or signed.
- **Still open before a release:** S09 `--measure` on the owner's PC, S10 real-world tests, S11 independent sign-off, the Nexus decision, signing, the owner's approval in the release PR, and the owner publishing it.

## Code audit, second pass, 2026-12-17

- **Why:** the owner chose "Second audit pass" on 2026-12-17, to run while they test build 19. It covers areas the [first pass](#code-audit-2026-12-14) did not. Static review only.
- **Findings:** none.
- **Checked:**

| Area | What was checked | Where |
|---|---|---|
| Background work in view models | Every `Task.Run` is awaited inside a `try`; the one fire-and-forget call is the startup update check, which catches Nexus errors (auth, rate limit and network all derive from `NexusApiException`) and time-outs | `App.xaml.cs:221`, `InstalledModsViewModel.cs:1032-1065`, `NexusApiClient.cs:34-42` |
| Settings and key files | Written to a temporary file, then moved over the old one | `JsonAppearanceSettingsStore.cs:98-119`, `DpapiSecretStore.cs:54-63` |
| Files the user picks | Profile export and diagnostics report catch write failures and say so | `ProfilesViewModel.cs:460-468`, `DiagnosticsViewModel.cs:598-607` |
| Profile import | 1 MB limit before reading and again on the text; JSON depth 8, no comments or trailing commas; damaged JSON becomes a plain refusal | `ProfilesViewModel.cs:483-501`, `ProfileManifest.cs:91-106` |
| Framework downloads | Offered only with GitHub's SHA-256; kept only if it matches; the repository's release path is checked on the raw and the normalised address; allowlisted hosts; 512 MB limit | `FrameworkReleases.cs:17`, `:43-46`, `:123-141`, `:179`, `:209` |

- **Noted, not a defect:** the app does not mark `DispatcherUnhandledException` as handled (`App.xaml.cs:172`), so an exception a command fails to catch closes the window after logging. Every command reviewed catches its expected errors.
- **Not verified:** any of this on the owner's PC.

## Old branches

- **Why:** the owner approved deleting the 12 old branches on 2026-12-17.
- **Checked first:** eight had no changes missing from main (`git cherry`); three had one commit each that GitHub keeps through their closed PRs (#77, #117, #120: the branch tip equals `refs/pull/<n>/head`); `stabilization/s04-nexus-reliability` had a note pushed after PR #49 merged (b8b8031) that main lacked. That note is now in `TEST_MATRIX.md` (S04 section), checked against run 46688008436: the run is "cancelled", its "Windows build and test" job "failure", the release job "cancelled".
- **Not done by Claude:** this workspace's GitHub access refuses branch deletion (HTTP 403 on the API and on `git push --delete`). The owner deletes them on GitHub's Branches page.

## Bug tracker: CQA-01 follow-up status

- **Branch:** `docs/cqa01-tracker-status` from `38fe55d`. Docs only.
- **Why:** found in the 2026-12-17 check of incomplete work. The "CQA-01 independent review follow-ups" table in `BUG_TRACKER.md` had the column "Repair and evidence still needed", which read as nine open findings (three High). `git blame` shows the table was added by fd7320c, the commit that made those repairs, and `NEXT_PHASE_ROADMAP.md:18` records them verified on Windows (main run 46868214049).
- **Changed:** a status line above the table (all nine repaired in fd7320c, the Windows evidence, a link to `TEST_MATRIX.md`), and the column renamed "Repair (fd7320c)". No findings or repairs were reworded.
- **Not verified:** S10's real-world installer upgrade on an ordinary PC; it stays open in the release checklist.

## Glass notice panel

- **Branch:** `design/glass-notice` from `15cb065`. [PR #197](https://github.com/Agent690/ObsidianMM/pull/197).
- **Why:** last part of the owner's "first complete UI UX design" (2026-12-17). Kit #22 (notification) is a panel with an info icon; six pages showed the result of an action as a plain bold line.
- **Changed:**
  - New `Controls/Notice.cs` and implicit `ctl:Notice` style: info icon, elevated surface, wrapping text read out politely, collapses when the text is empty or null.
  - Used for `StatusText` on Profiles, Nexus, Downloads and Backups (their `HasStatus` was `StatusText.Length > 0`, so hiding on empty text is the same rule) and for `StatusMessage` on Games and Settings.
  - No dismiss button: the kit shows one, but the view models clear these messages themselves, and a dismiss would need new view-model state.
- **Compared, no change needed:** loading states. The striped indeterminate progress bar (`Controls.xaml`, `ProgressBar` style) already matches kit #15 and #24, and long tasks show in the Task Center (kit #23).
- **Evidence:** before-run [50033793473](https://github.com/Agent690/ObsidianMM/actions/runs/50033793473) failed the 7 new cases; after-run [50035195967](https://github.com/Agent690/ObsidianMM/actions/runs/50035195967) passed every job, self-check exit code 0.
- **Not verified:** the look on the owner's screen.
- **Glass kit components, final state:** styled and in use: 01–07, 11–13 (as tables), 15, 16, 19–23 (Task Center), 24 (progress). Not built on purpose (no screen needs them, or they would show figures ObsidianMM does not measure): 08 tabs, 09 breadcrumbs, 10 pagination, 14 list view, 17 charts, 18 dependency graphs.

## Glass search field

- **Branch:** `design/glass-search-field` from `acd2729`. [PR #196](https://github.com/Agent690/ObsidianMM/pull/196).
- **Why:** continues the owner's "first complete UI UX design" (2026-12-17). The Glass kit's search field (#06, `05_Component_References/06_Searchfield.png`) has a watermark, icon, clear action and Ctrl+F; My Mods' search was a plain `InputTextBox`.
- **Changed:**
  - New `Controls/SearchBox.cs`: a `TextBox` with `Placeholder` and `Shortcut`. `ClearCommand` empties it; Esc clears a search, and an empty box lets Esc reach the window (which closes menus). The shortcut is added to the window's input bindings while the box is loaded and focuses it.
  - `Themes/Controls.xaml`: implicit `ctl:SearchBox` style based on `InputTextBox`: search icon, placeholder and shortcut while empty, clear button once there is text, same hover, focus and disabled states.
  - `Views/MyModsView.xaml`: the search uses it ("Search installed mods…", Ctrl+F). The "Showing N of M" line below is unchanged.
- **Defect caught on the way:** the new style used `IconButton`, defined further down `Controls.xaml`. WPF resolves `StaticResource` top to bottom, so the packaged app failed its measurement run (run 50027678128) although every test passed. New test `Every_static_resource_in_the_control_library_is_defined_above_its_use` failed on it (run 50029216983); the style moved below `IconButton`.
- **Evidence:** before-run [50026203186](https://github.com/Agent690/ObsidianMM/actions/runs/50026203186) failed the 5 new search tests; after-run [50030558394](https://github.com/Agent690/ObsidianMM/actions/runs/50030558394) passed every job, including zip, setup and MSI tests, self-check exit code 0.
- **Not verified:** the look and Ctrl+F on the owner's screen.
- **Next:** compare notification banners and loading states with the kit.

## Glass tooltips and sliders

- **Branch:** `design/glass-tooltip-slider` from `4e485eb`. [PR #195](https://github.com/Agent690/ObsidianMM/pull/195).
- **Why:** the owner asked on 2026-12-17 to "first complete UI UX design". Comparing the Glass kit's 24 component references (`05_Component_References/All_24_Components.png`) with `Themes/Controls.xaml` found two components the app uses that still drew the Windows defaults: tooltips (kit #21; used in six views and `MainWindow.xaml`) and sliders (kit #05; the two in `SettingsView.xaml`).
- **Changed (`Themes/Controls.xaml`):**
  - `ToolTip`: elevated surface, theme text and border, 14 px text, wraps at 360 px, rounded corners.
  - `Slider`: thin rail filled with `PrimaryActionBrush` up to the value, `ElevatedBrush` after it, round thumb; hover and drag outline the slider, keyboard focus uses `FocusBrush`, disabled fades to 0.6. `PART_Track` keeps arrow keys, Page Up/Down and rail clicks working.
- **Evidence:** before-run [50017938555](https://github.com/Agent690/ObsidianMM/actions/runs/50017938555) failed both new tests; after-run [50020861798](https://github.com/Agent690/ObsidianMM/actions/runs/50020861798) passed everything, self-check exit code 0.
- **Not verified:** the look on the owner's screen; the CI screenshots could not be downloaded from this workspace.
- **Next:** check the remaining kit components the app uses (search field, toasts, loading states) against the references.

## .NET 11 libraries and SQLite licence review (PR #193)

- **Branch:** `deps/dotnet-runtime-11`, from Dependabot's #190. [PR #193](https://github.com/Agent690/ObsidianMM/pull/193).
- **Why:** Dependabot's #190 and #191 failed CI because Dependabot cannot restore the Windows-only Desktop and Desktop.Tests projects, so their lock files were not updated (runs 49324450326, 49324713711; NU1004). #191's fix is PR #192, merged. The owner asked on 2026-12-17 to fix the security-audit follow-up "Decide on #193", starting with the SQLite licence review.
- **Changed:**
  - Microsoft.Data.Sqlite 10.0.11 → 11.0.1, which brings SQLitePCLRaw 2.1.12 → 3.0.5 and the `SQLite` 3.53.4 package (SourceGear's native e_sqlite3 builds); Microsoft.Extensions.DependencyInjection 10.0.0 → 11.0.1. Lock files taken from CI's regenerated output (runs 49324450326, 50011303082).
  - `tools/release/license-review.json`: reviewed entry for `SQLite`. Its nuget.org licence page says "SQLite is Public Domain" and links https://sqlite.org/copyright.html, which dedicates SQLite to the public domain for any use with no conditions. It is not SourceGear's paid encryption edition (SQLite.Encrypted).
  - `tools/release/release-inventory.ps1` and `docs/RELEASE.md`: `blessing`, the SPDX id for SQLite's public-domain dedication, added to the licence allow-list.
- **Evidence:** release check failed on the missing licence before the review (run 50006267725); after it, all jobs passed (run 50011611340): tests 1000 + 265 + 392 passed, self-check exit code 0, inventory "SQLite 3.53.4 -> blessing (reviewed…)".
- **Owner decision still needed:** merging moves the database library and its SQLite engine to a new major version during stabilization, and adds `blessing` to the licence allow-list.
- **Not verified:** upgrading over an existing ObsidianMM database on the owner's PC.

## Code audit, 2026-12-14

- **Why:** the owner chose "Audit the codebase again" on 2026-12-14. Static review only; no code ran against a real game or real saves.
- **Findings, both fixed and merged:** [BUG-046](BUG_TRACKER.md#bug-046-nexus-download-names-that-open-windows-devices) (Nexus download names that open Windows devices, PR #187) and [BUG-047](BUG_TRACKER.md#bug-047-watched-folder-archives-dated-in-the-future) (watched-folder archives dated in the future, PR #188).
- **Checked, no defect found:**

| Area | What was checked | Where |
|---|---|---|
| Archive unpacking | Unknown and damaged archives become a refusal, not a crash | `ArchiveStager.cs:302-372`, `ArchiveCheckViewModel.cs:256-275` |
| Window event handlers | The one `async void` handler awaits a method that handles refusal, cancellation and read errors | `ShellViewModel.cs:93-97` |
| Content library | Links and over-limit files refused before copying; temporary copy removed | `FileContentLibrary.cs:36-110` |
| Folder watcher | Size limit equals the library's (8 GiB); scans serialised by one semaphore | `DownloadFolderWatcher.cs:16`, `:110`, `:196` |
| Save snapshot retention | Never removes the new snapshot, a pinned one or the one a restore depends on; runs only after verification | `SaveBackupService.cs:257`, `:275-282` |
| Archive cleanup | Deletes only plain files inside the archive folder (prefix ends with a separator) | `StorageManager.cs:58`, `:73` |
| Damaged stored data | Appearance settings, deployment journal, Vanilla Mode list, lifecycle history and partial-download records fall back safely; an undefined display-detail value is replaced | `JsonAppearanceSettingsStore.cs:84-88`, `AppearanceSettings.cs:44`, `DeploymentJournal.cs:173-175`, `SqliteLifecycleHistory.cs:52-58`, `:89-96`, `SafeDownloader.cs:249-261` |
| Nexus key | Sent only to `api.nexusmods.com`; redirects off; game domain, ids and key validated or escaped before use in a URL | `NexusServices.cs:26`, `NexusApiClient.cs:57`, `:204-211`, `NxmLink.cs:114-119`, `NexusApiClient.cs:175` |
| Path containment | Prefix checks include the separator | `StorageManager.cs:58`, `SaveBackupService.cs:415`, `FrameworkLayouts.cs:127`, `:264` |
| Shared files | Removing a mod leaves a file another mod still owns; a file changed outside ObsidianMM is never deleted; owners must agree before repair | `DeploymentCoordinator.cs:141-169`, `:201-210` |
| Interrupted changes | Recovery only deletes or restores a file whose hash matches what ObsidianMM wrote or backed up; anything else is reported and left | `DeploymentCoordinator.cs:666-740` |
| Stale plans | A plan is refused if it or any target file changed after the preview | `DeploymentCoordinator.cs:748-779` |

- **Noted, not a defect:** `FileOwners.normalized_path` uses SQLite `NOCASE`, which folds ASCII only (`Schema.cs:151`). Two mods whose file names differ only in non-ASCII letter case are not seen as the same owner, so the second install is refused ("A file that ObsidianMM did not install is already there"). Nothing is overwritten or deleted.
- **Not verified:** any of this on the owner's PC.

## BUG-047 Watched-folder archives dated in the future

- **Branch:** `fix/watcher-future-file-times` from `56fe19d`. [PR #188](https://github.com/Agent690/ObsidianMM/pull/188).
- **Why:** second finding of the owner-requested code audit (2026-12-14); see [BUG-047](BUG_TRACKER.md#bug-047-watched-folder-archives-dated-in-the-future).
- **Changed:** `DownloadFolderWatcher` remembers when it first saw each file in its current state and counts the minimum age from that time or the modified time, whichever is earlier.
- **Evidence:** before-run [49285989937](https://github.com/Agent690/ObsidianMM/actions/runs/49285989937) failed the new case; after-run [49287252463](https://github.com/Agent690/ObsidianMM/actions/runs/49287252463) passed everything, self-check exit code 0.
- **Checked in the audit, no defect found:** the content library refuses links and over-limit files before copying and removes its temporary copy (`FileContentLibrary.cs:36-110`); the watcher's size limit equals the library's (8 GiB), so an oversized file is skipped, not retried; scans are serialised by one semaphore.
- **Not verified:** a real file with a future time on the owner's PC.
- **Next:** continue the audit (installing and removing mods, save backups).

## BUG-046 Nexus download names that open Windows devices

- **Branch:** `fix/nexus-download-device-names` from `0bdc9af`. [PR #187](https://github.com/Agent690/ObsidianMM/pull/187).
- **Why:** the owner asked for a new code audit on 2026-12-14 ("Audit the codebase again"). This is its first finding; see [BUG-046](BUG_TRACKER.md#bug-046-nexus-download-names-that-open-windows-devices).
- **Changed:** `NexusService.SafeFileName` trims after removing characters and checks the name with `ArchivePathRules.Normalize`, the rules archive entries already use, instead of its own shorter device list.
- **Evidence:** before-run [49280950478](https://github.com/Agent690/ObsidianMM/actions/runs/49280950478) failed the 9 new cases; after-run [49282376478](https://github.com/Agent690/ObsidianMM/actions/runs/49282376478) passed everything, self-check exit code 0.
- **Checked in the audit, no defect found:** archive unpacking maps SharpCompress errors to a refusal (`ArchiveStager.cs:302-372`); the one `async void` handler (`ShellViewModel.cs:93`) awaits `CheckAsync`, which handles refusal, cancellation and read errors; GitHub release folders replace dots and spaces (`FrameworkReleases.SafeSegment`); `ModNames` regexes have a 250 ms timeout and bounded input.
- **Not verified:** a real Nexus download with such a name on Windows 10.
- **Next:** continue the audit.

## My Mods: Original Glass layout

- **Branch:** `design/mymods-glass` from `20a34db`. [PR #186](https://github.com/Agent690/ObsidianMM/pull/186).
- **Why:** completes the owner's 2026-12-13 choice "Redesign remaining pages": layout only, every button keeps its style. After this, no page uses the old plain section headings.
- **Changed:** Game verification, Installed mods and the archive check result each get an icon beside a level-2 `SectionTitleText` heading. The Vanilla Mode chip stays beside the Installed mods heading.
- **Kept:** all 26 button styles; `MyModsGlassXamlTests.Every_button_keeps_its_style` pins them and checks that no trigger switches a button's style.
- **Evidence:** before-run [49245526228](https://github.com/Agent690/ObsidianMM/actions/runs/49245526228) failed the 3 new heading cases (the button guard passed); after-run [49246811031](https://github.com/Agent690/ObsidianMM/actions/runs/49246811031) passed everything, self-check exit code 0.
- **Not verified:** the look on the owner's screen.
- **Next:** a draft build with all the redesigned pages for the owner to try, once this is merged.

## Profiles: Original Glass layout

- **Branch:** `design/profiles-glass` from `c7cddc7`. [PR #185](https://github.com/Agent690/ObsidianMM/pull/185).
- **Why:** continues the owner's 2026-12-13 choice "Redesign remaining pages": layout only, every button keeps its style.
- **Changed:**
  - Profiles, Last Known Good, Mod relationships and Share a profile each get an icon beside a level-2 `SectionTitleText` heading.
  - The Profiles heading carries the real number of profiles (`ProfilesViewModel.ProfilesTitle`, "Profiles · N").
  - Each profile row has an icon tile beside its name.
- **Kept:** every button style, and the trigger that makes New profile plain while a test profile is active (from #174). `ProfilesGlassXamlTests.Every_button_keeps_its_style` pins both.
- **Evidence:** before-run [49237336660](https://github.com/Agent690/ObsidianMM/actions/runs/49237336660) failed the 6 new cases (the button guard passed); after-run [49238629584](https://github.com/Agent690/ObsidianMM/actions/runs/49238629584) passed everything, self-check exit code 0.
- **Not verified:** the look on the owner's screen.
- **Next:** My Mods, the last page with the old headings.

## Nexus: Original Glass layout

- **Branch:** `design/nexus-glass` from `1823aa4`. [PR #184](https://github.com/Agent690/ObsidianMM/pull/184).
- **Why:** continues the owner's 2026-12-13 choice "Redesign remaining pages": layout only, every button keeps its style.
- **Changed:** Account and Download each get an icon beside a level-2 `SectionTitleText` heading.
- **Kept:** every button style, and the two triggers that make Add to queue or Confirm external download the main button once a key is saved (from #173). `NexusGlassXamlTests.Every_button_keeps_its_style` pins both.
- **Not taken from Glass:** an avatar or account picture, and premium or quota badges beyond what the Nexus API reports.
- **Evidence:** before-run [49233637787](https://github.com/Agent690/ObsidianMM/actions/runs/49233637787) failed the 2 new heading cases (the button guard passed); after-run [49234820272](https://github.com/Agent690/ObsidianMM/actions/runs/49234820272) passed everything, self-check exit code 0.
- **Not verified:** the look on the owner's screen.
- **Next:** Profiles, then My Mods.

## Frameworks: Original Glass layout

- **Branch:** `design/frameworks-glass` from `552019f`. [PR #183](https://github.com/Agent690/ObsidianMM/pull/183).
- **Why:** after Downloads, Backups, Diagnostics and Settings, Frameworks, Nexus, Profiles and My Mods still used the old plain headings. This continues the owner's 2026-12-13 choice "Redesign remaining pages": layout only, every button keeps its style.
- **Changed:**
  - "Framework compatibility" gets an icon beside a level-2 `SectionTitleText` heading.
  - Each framework card has an icon tile beside its name (a glyph, not art).
  - The file layout ("Layout: …") is shown in `MonoText`, with the full text as a tooltip.
  - Every button keeps its style; `FrameworksGlassXamlTests.Every_button_keeps_its_style` pins them (Check a framework archive… Primary, the rest Subtle).
- **Evidence:** before-run [49211478971](https://github.com/Agent690/ObsidianMM/actions/runs/49211478971) failed the 3 new layout cases (the button guard passed); after-run [49212484483](https://github.com/Agent690/ObsidianMM/actions/runs/49212484483) passed everything, self-check exit code 0.
- **Not verified:** the look on the owner's screen.
- **Next:** Nexus, Profiles, then My Mods, in the same way.

## Settings: Original Glass layout

- **Branch:** `design/settings-glass` from `0d29711`. [PR #182](https://github.com/Agent690/ObsidianMM/pull/182).
- **Owner decision (2026-12-13):** remaining pages are redesigned as layout only; every button keeps its style. This is the last of the four (Downloads #179, Backups #180, Diagnostics #181, Settings).
- **Changed:**
  - Interface detail, Theme, Size and Effects each get an icon beside a level-3 `SectionTitleText` heading, following the Glass reference `14_Settings.png`.
  - The theme list and the per-game theme option now sit in their own panel, like the other groups.
  - Required protections gets an icon beside its level-2 heading, and each of the four protections has its own icon. It stays read-only.
  - Every button keeps its style; `SettingsGlassXamlTests.Every_button_keeps_its_style` pins them (Apply Primary, Cancel and Reset to defaults Subtle).
- **Not taken from Glass:** the extra tabs (Games & Mods, Integrations, Advanced, About), accent colour picker, game library view, download, notification, backup and privacy settings, Save Changes, Clear Cache and game art. ObsidianMM has none of these settings, so showing them would be invented.
- **Evidence:** before-run [49153890031](https://github.com/Agent690/ObsidianMM/actions/runs/49153890031) failed the 7 new layout cases (the button guard passed); after-run [49154706583](https://github.com/Agent690/ObsidianMM/actions/runs/49154706583) passed everything, self-check exit code 0.
- **Not verified:** the look on the owner's screen.
## Diagnostics: Original Glass layout

- **Branch:** `design/diagnostics-glass` from `0d29711`. [PR #181](https://github.com/Agent690/ObsidianMM/pull/181).
- **Owner decision (2026-12-13):** remaining pages are redesigned as layout only; every button keeps its style.
- **Changed:**
  - Check and launch, Mod Doctor, Mod recovery, Storage and Log each get an icon beside a level-2 `SectionTitleText` heading, following the Glass reference `13_Diagnostics.png`.
  - The Mod Doctor heading carries the real number of findings (`DiagnosticsViewModel.DoctorTitle`: "Mod Doctor · 1 finding", "Mod Doctor · N findings"; plain "Mod Doctor" when there are none or checks have not run).
  - Storage is a table: a header row (Location, Size), then `TableRow` rows with the name and explanation, and the size at the end.
  - Every button keeps its style; `DiagnosticsGlassXamlTests.Every_button_keeps_its_style` pins them (Check and launch the game Accent, the remove-archives button Danger, the rest Subtle).
- **Not taken from Glass:** the health score ring, "OK"/"Valid"/"Clean" rows, the stat strip (installed count, disk free, repairable), Quick Scan, Repair Issues, Verify Installations, Clean Cache, scan time and game art. These are either invented numbers or features ObsidianMM does not have.
- **Evidence:** before-run [49131302904](https://github.com/Agent690/ObsidianMM/actions/runs/49131302904) failed the 7 new layout cases (the button guard passed); after-run [49132139366](https://github.com/Agent690/ObsidianMM/actions/runs/49132139366) passed everything, self-check exit code 0.
- **Not verified:** the look on the owner's screen.
- **Next:** Settings, in the same way.

## Backups: Original Glass layout

- **Branch:** `design/backups-glass` from `cb9183d`. [PR #180](https://github.com/Agent690/ObsidianMM/pull/180).
- **Owner decision (2026-12-13):** remaining pages are redesigned as layout only; every button keeps its style.
- **Changed:**
  - Save backups and Snapshot timeline each get an icon beside a level-2 `SectionTitleText` heading. The timeline heading carries the real count (`BackupsViewModel.SnapshotsTitle`, "Snapshot timeline · N"), following the Glass reference `08_Backups.png`.
  - Snapshots are a table: a header row (Snapshot, Created, Size), then `TableRow` rows with the name, kind and Pinned pill, the time, the size, and the actions at the end.
  - Every button keeps its style; `BackupsGlassXamlTests.Every_button_keeps_its_style` pins them (Restore Primary, Back up saves now Accent, Delete… Danger, the rest Subtle).
- **Not taken from Glass:** storage totals, coverage, Verify and Cleanup, scheduled backups, scope column, rollback simulation and game art. ObsidianMM has none of these, so showing them would be invented.
- **Evidence:** before-run [49113301531](https://github.com/Agent690/ObsidianMM/actions/runs/49113301531) failed the 4 new layout cases (the button guard passed); after-run [49114200374](https://github.com/Agent690/ObsidianMM/actions/runs/49114200374) passed everything, self-check exit code 0.
- **Not verified:** the look on the owner's screen.
- **Next:** Diagnostics, then Settings, in the same way.

## Downloads: Original Glass layout

- **Branch:** `design/downloads-glass` from `a945fd1`. [PR #179](https://github.com/Agent690/ObsidianMM/pull/179).
- **Owner decisions (2026-12-13):** after reverting #177 (#178), the owner chose to drop the one-main-button idea completely and to redesign the remaining pages (Downloads, Backups, Diagnostics, Settings) as layout only. Highlighted buttons stay where they were. The My Mods button-priority change is cancelled.
- **Changed:**
  - Queue, Watched folders and Found archives each get an icon beside a level-2 `SectionTitleText` heading, with real counts (`DownloadsViewModel.QueueTitle`, `FoundTitle`), following the Glass reference `10_Downloads.png`.
  - Found archives are a table: a header row (Archive, Details), then `TableRow` rows with the actions at the end.
  - Watched folder paths use `MonoText`, with the full path in the tooltip.
  - Every button keeps its style; `DownloadsGlassXamlTests.Every_button_keeps_its_style` pins them.
- **Not taken from Glass:** speeds, bandwidth chart, ETAs, total sizes, pause, Clear completed, Add download, game art, the queue tabs and the download settings (concurrency, speed limit, auto-install). ObsidianMM has no data or feature behind them.
- **Evidence:** before-run [49110332603](https://github.com/Agent690/ObsidianMM/actions/runs/49110332603) failed the 6 new layout cases (the button guard passed); after-run [49111106090](https://github.com/Agent690/ObsidianMM/actions/runs/49111106090) passed Core 265, Desktop 389, Integration 953 and the self-check.
- **Not verified:** the look on the owner's screen.

## BUG-032 version-switch rollback

- Branch: `fix/atomic-version-switch-rollback` from `bf01c2c`.
- Version-switch rollback commits the previous version’s enabled state with its restored files and ownership. Normal switch and rollback policy retain their existing behavior.
- The [test-only baseline](https://github.com/Agent690/ObsidianMM/actions/runs/48769998964) and [fix-branch Windows CI](https://github.com/Agent690/ObsidianMM/actions/workflows/ci.yml?query=branch%3Afix%2Fatomic-version-switch-rollback) run `dotnet build ObsidianMM.slnx --configuration Release --no-restore` and `dotnet test ObsidianMM.slnx --configuration Release --no-build`. See the [test matrix](TEST_MATRIX.md#bug-032-version-switch-rollback).
- This closes the database/file consistency gap in rollback. The release gates remain in the [release checklist](RELEASE_CHECKLIST.md).

## Frameworks primary action and page alignment

- **Branch:** `design/frameworks-alignment` from `a5419d9`. [PR #175](https://github.com/Agent690/ObsidianMM/pull/175).
- **Found by:** the owner's build 14 screenshot of Frameworks (2560 px wide, 2026-12-10).
- **Changed:**
  - **Alignment.** Nine pages (Backups, Diagnostics, Downloads, Frameworks, Games, Nexus Mods, Overview, Profiles, Settings) capped their content at 1100 units without an alignment, so on wide screens it sat centred under a left-aligned title. They now align left, as My Mods already did. `PageAlignmentXamlTests` checks every view.
  - **Frameworks.** "Download and check" becomes a normal button, so "Check a framework archive…" is the one primary action. "Download…" hides once the release list is showing, so there is one download control at a time.
- **Evidence:** before-run [48581505444](https://github.com/Agent690/ObsidianMM/actions/runs/48581505444) failed the 9 pages and the 2 Frameworks checks; after-run [48583285129](https://github.com/Agent690/ObsidianMM/actions/runs/48583285129) passed Core 265, Desktop 388, Integration 945 and the self-check.
- **Not verified:** the look on the owner's screen.
- **Still open from the same screenshot:** whether generic UE4SS releases should be hidden or flagged for Wukong (owner decision); the status bar cut off at the bottom of the window (not reproduced); and "Quick actions" in the right panel versus "Needs you" on Overview.

## Nexus Mods primary action

- The Nexus Mods page now highlights key setup while disconnected. After connection, it highlights Add to queue until an external link needs confirmation, then highlights Confirm external download.
- The change uses existing account and link state bindings. Download commands and consent checks are unchanged. See [the test matrix](TEST_MATRIX.md#nexus-mods-primary-action).

## BUG-045 Mod names from Nexus file names

- **Branch:** `fix/bug-044-mod-names` from `ea1e147`. The branch name says 044 because BUG-044 turned out to be taken by #168; the bug is BUG-045. [PR #171](https://github.com/Agent690/ObsidianMM/pull/171).
- **Found by:** the owner's build 14 screenshot of Frameworks, where an installed mod showed as "Wukong Gun Mod 0.11.1 1586 0.11.1 2026-12-01T16-09Z DjwWjVVWX".
- **Changed:**
  - New `ModNames` in Core. `FromArchive` drops the mod id, the repeated version, the upload time and the random suffix from Nexus download names, in both the classic `name-modid-version-unixtime` form and the newer `name modid version 2026-12-01T16-09Z suffix` form, and keeps the version once. Any other name is unchanged, with underscores still read as spaces.
  - `InstallService.ModName` uses it for new installs.
  - `SqliteModRepository.ListInstalled` applies `ModNames.Tidy` when reading, so mods installed by earlier builds show tidy names. What is stored is not changed, and the original file name stays in the details.
- **Evidence:** before-run [48548317665](https://github.com/Agent690/ObsidianMM/actions/runs/48548317665) failed the 9 Nexus cases, with 7 guards passing; after-run [48549924860](https://github.com/Agent690/ObsidianMM/actions/runs/48549924860) passed Core 265, Desktop 388, Integration 929 and the self-check.
- **Not verified:** the owner's exact original file names. The newer pattern was inferred from the name shown in the screenshot, which came from the file name with underscores replaced by spaces. If a real name differs, it stays as it was rather than being cut wrongly.
## Glass design reference screenshots

- The Windows screenshot harness captures every app page and the open My Mods details panel in Violet Unified at 2048 × 1152. The `glass-reference/` folder is included in the `ui-screenshots` CI artifact.
- Opening Mod Details scrolls its header into view. The Windows harness verifies that the revealed header fits inside the page viewport.
- Captures use the existing fixture game and mod. The owner’s display and a direct comparison with the source-kit images remain separate checks.
- [Windows verification for this branch](https://github.com/Agent690/ObsidianMM/actions/workflows/ci.yml?query=branch%3Aui%2Fglass-reference-captures).


## S10 owner gameplay evidence

- The owner reported that a Wukong mod worked in game on Steam build `21393610` on 2026-12-10. This records the owner result and updates the release checklist, roadmap, bug tracker, compatibility notes, release guide, and README.
- The [test matrix](TEST_MATRIX.md#s10-wukong-gameplay-and-consumer-windows) identifies the CI-tested Windows candidate and the remaining consumer clean-install and upgrade tests. S10 stays on HOLD for the outstanding checks.

## My Mods: Original Glass cover tile in the details header

- **Branch:** `design/my-mods-glass` from `0065ba2`. [PR #169](https://github.com/Agent690/ObsidianMM/pull/169). Combined kit rules: [DESIGN_SYSTEM.md](../DESIGN_SYSTEM.md#two-design-kits-combined-owner-decision-2026-12-10).
- **Changed:** the details panel header gets a cover tile with the mod's initials beside its name, as in the Glass reference `09_My_Mods.png`. It uses `InstalledModRow.Initials` and the shared `GameInitials` helper, and no artwork is shown.
- **Decision taken without an answer:** the owner was asked whether to replace the status line with the Glass page counters (Installed, Enabled, Disabled, Updates) and did not choose. The status line is kept, because the counters would repeat the same numbers. This can be revisited.
- **Not taken from Glass:** mod thumbnails, categories, "Last updated" ages, the Configure button, the Files, Dependencies, Conflicts and Notes tabs, "No conflicts detected" (ObsidianMM does not check file overlaps per mod in the details), and storage totals.
- **Evidence:** before-run [48536324553](https://github.com/Agent690/ObsidianMM/actions/runs/48536324553) failed the 2 new tests; after-run [48537577569](https://github.com/Agent690/ObsidianMM/actions/runs/48537577569) passed Core 250, Desktop 388, Integration 927 and the self-check.
- **Not verified:** the look on the owner's screen.

## BUG-044 Mod Doctor after a pre-launch save backup

- Branch: `fix/diagnostics-after-save-backup`, based on `b28daec`.
- Changes: `ModDoctor.cs`, `DiagnosticsViewModel.cs`, `DiagnosticsPagesTests.cs`, changelog, and stabilization records.
- Windows verification: [test-only baseline](https://github.com/Agent690/ObsidianMM/actions/runs/48533999371) and [fix-branch CI](https://github.com/Agent690/ObsidianMM/actions/workflows/ci.yml?query=branch%3Afix%2Fdiagnostics-after-save-backup). CI runs `dotnet build ObsidianMM.slnx --configuration Release --no-restore` and `dotnet test ObsidianMM.slnx --configuration Release --no-build`.
- This fix covers a stale diagnostics finding. Wukong gameplay confirmation is still tracked in the [release checklist](RELEASE_CHECKLIST.md).


## BUG-043 download queue test cleanup

- Branch: `fix/download-queue-test-cleanup` from `67e2384`.
- The cancellation and queue-capacity tests now wait for the queue to drain before fixture teardown. The cancellation test also checks that the first download completes and the cancelled job never reaches the provider.
- Changes: `DownloadQueueTests.cs`, this handover, the bug tracker, and the test matrix.
- The [original Windows run](https://github.com/Agent690/ObsidianMM/actions/runs/48510081765/attempts/1) failed in temporary database cleanup. The [Windows verification runs](https://github.com/Agent690/ObsidianMM/actions/workflows/ci.yml?query=branch%3Afix%2Fdownload-queue-test-cleanup) execute `dotnet build ObsidianMM.slnx --configuration Release --no-restore` and `dotnet test ObsidianMM.slnx --configuration Release --no-build` on this branch.
- Release gates are tracked in the [release checklist](RELEASE_CHECKLIST.md).


## Games: Original Glass cover tiles

- **Branch:** `design/games-glass` from `ee859a5`. [PR #166](https://github.com/Agent690/ObsidianMM/pull/166). Combined kit rules: [DESIGN_SYSTEM.md](../DESIGN_SYSTEM.md#two-design-kits-combined-owner-decision-2026-12-10).
- **Changed:**
  - Every card in Your games, Found on this PC and Found but not usable gets a cover tile with the game's initials beside its details, as in the Glass reference `02_Games.png`. No game art is shipped.
  - `GameInitials.Of` is now one shared helper, used by `InstalledGameItem`, `CandidateItem` and `OverviewViewModel`.
  - Copy path, Open folder, all bindings and the single primary button are unchanged.
- **Not taken from Glass:** game art and logos, store and engine filters, "Supported (High)" ratings, engine names, mod counts per card, the adapter table and Manage Adapters. ObsidianMM has no data or feature behind them.
- **Evidence:** before-run [48508801952](https://github.com/Agent690/ObsidianMM/actions/runs/48508801952) failed the 7 new cases (2 guards passed). After-run [48510081765](https://github.com/Agent690/ObsidianMM/actions/runs/48510081765) attempt 1 failed only the unrelated BUG-043; attempt 2 passed Core 250, Desktop 385, Integration 926 and the self-check.
- **Not verified:** the look on the owner's screen.

Check the [release checklist](RELEASE_CHECKLIST.md) for current gates. The entries below record implementation and validation at the time of each change.

## Repository documentation refresh

- **Branch:** `chore/repo-cleanup-and-docs-refresh`, based on `5921ff4`.
- **Scope:** Landing page, documentation index, changelog, release-status references, and contribution and support guidance. Existing paths and project configuration are retained.
- **Release evidence:** The December 10 Wukong diagnostics add process detection and verified save snapshots to S10. Gameplay and consumer Windows validation remain open.

## Overview: Original Glass header and tile icons

- **Branch:** `design/overview-glass`, built on `design/overview` (PR #162). [PR #164](https://github.com/Agent690/ObsidianMM/pull/164). Merge #162 first.
- **Owner decision (2026-12-10):** apply both kits together, the Original Glass look with the Violet Unified rules. The combined rules are in [DESIGN_SYSTEM.md](../DESIGN_SYSTEM.md#two-design-kits-combined-owner-decision-2026-12-10).
- **Changed:**
  - The active game becomes a Glass header: a cover tile with the game's initials (`OverviewViewModel.GameInitials`, "BW"; no game art ships), "CURRENT GAME", the name and details, the status and verification text in a `StatusStrip`, the launch options, then the action bar.
  - "Check and launch" is the one primary button; "Open verification" is a normal button.
  - Summary tiles get an icon from `IconFont` (`OverviewTile.Icon`).
  - No figures were added, and every binding and command is unchanged.
- **Not taken from Glass:** Skyrim art and logos, Mod Health Score, "Malware Scan: Clean", VFS deployment, storage totals, trends, and pages for features that do not exist.
- **Evidence:** before-run [48495607001](https://github.com/Agent690/ObsidianMM/actions/runs/48495607001) failed the 5 new tests; after-run [48496778235](https://github.com/Agent690/ObsidianMM/actions/runs/48496778235) passed Core 250, Desktop 379, Integration 923 and the self-check.
- **Not verified:** the look against the Glass reference `01_Overview.png`; no native screenshot comparison was run. The kit's 2048×1152 screenshot diff needs a Windows capture the CI harness does not take at that size yet.
## Design V2 Games

- **Branch:** `design/games` from `777f177`. [PR #163](https://github.com/Agent690/ObsidianMM/pull/163).
- **Changed:** following kit screen 02:
  - The last scan sits in a `StatusStrip`.
  - "Your games", "Found on this PC" and "Found but not usable" show their counts in level-2 `SectionTitleText` headings (`GamesViewModel.YourGamesTitle`, `FoundTitle`, `RejectedTitle`).
  - Folder paths use `MonoText`, still trimmed with the full path in the tooltip.
  - **Scan for games** is the one primary button; "Add game" and "Use new folder" become normal buttons.
- **Kept on purpose:** Copy path and Open folder stay as visible buttons on every card. An existing test (`Game_cards_truncate_paths_and_keep_the_full_path_available`) requires them, and the kit's ⋯ menu would have meant loosening it.
- **Evidence:** before-run [48488325752](https://github.com/Agent690/ObsidianMM/actions/runs/48488325752) failed the 7 new cases; after-run [48489502811](https://github.com/Agent690/ObsidianMM/actions/runs/48489502811) passed Core 250, Desktop 377, Integration 920 and the self-check.
- **Not verified:** the look on the owner's screen.

## Design V2 Overview

- **Branch:** `design/overview` from `ae44d46`. [PR #162](https://github.com/Agent690/ObsidianMM/pull/162).
- **Changed:** following kit screen 01:
  - "Quick actions" becomes **"Needs you · N"** (`OverviewViewModel.NeedsYouTitle`, read out politely when it changes). It is a table with an Item/Why header row and one row per step: what, why, and the action button.
  - Each action button is named with its item for screen readers (`OverviewStep.ActionName`, "Verify game: Verify Black Myth: Wukong").
  - Summary tiles use the shared `StatTile` and `StatNumberText` styles and keep their warning and good colours.
  - The active-game card and "Check and launch" are unchanged.
- **Not in this PR:** the kit's Recent activity list. ObsidianMM has no activity feed to show yet; it needs a data source first.
- **Evidence:** before-run [48483724833](https://github.com/Agent690/ObsidianMM/actions/runs/48483724833) failed the 6 new tests; after-run [48484935317](https://github.com/Agent690/ObsidianMM/actions/runs/48484935317) passed Core 250, Desktop 376, Integration 914 and the self-check.
- **Not verified:** the look on the owner's screen.

## Design V2 My Mods, part 3: details panel

- **Branch:** `design/my-mods-details`, built on `design/my-mods-status` (PR #160). [PR #161](https://github.com/Agent690/ObsidianMM/pull/161). Merge order: #158, #159, #160, #161.
- **Changed:** the details panel follows kit screen 03, with sections in this order:
  1. The mod's name and status line.
  2. **Checks:** every compatibility check with what to do, or "Not checked yet. Choose Check compatibility…".
  3. **Details:** version, status, archive and SHA-256 in the monospace style.
  4. **In game:** "Launch the game once, then say whether this mod worked." and both answers.
  5. **Files in the game folder,** in monospace.
  Each section heading is a level-4 heading for screen readers. Uninstall sits in an `ActionBar` at the bottom with "Shows the plan first." All bindings and commands are unchanged; this is layout only.
- **Evidence:** before-run [48412844627](https://github.com/Agent690/ObsidianMM/actions/runs/48412844627) failed the 5 new tests; after-run [48414441547](https://github.com/Agent690/ObsidianMM/actions/runs/48414441547) failed one of them because the test compared two separate parses (a test bug, fixed without changing what it checks); after-run [48416107645](https://github.com/Agent690/ObsidianMM/actions/runs/48416107645) passed Core 250, Desktop 373, Integration 911 and the self-check.
- **Not verified:** the look on the owner's screen.
- **My Mods redesign done** with this PR (rows, chips and strip, details). Next page, if the owner wants it: Overview.

## Design V2 My Mods, part 2: needs-review chip and status strip

- **Branch:** `design/my-mods-status`, built on `design/my-mods-rows` (PR #159, itself on #158). [PR #160](https://github.com/Agent690/ObsidianMM/pull/160). Merge order: #158, #159, #160.
- **Changed:**
  - **Needs review chip.** New filter `InstalledModFilter.NeedsReview` keeps mods whose compatibility check found a warning or a block (`InstalledModRow.NeedsReview`, now also what triggers the row's "Why?"). Like Updates and Pinned, the chip appears only when it has mods.
  - **Status strip.** `InstalledModsViewModel.StatusStripText` gives one line: "3 mods · 2 on · 1 off · 1 needs review". The review part is left out when nothing needs review. It counts every installed mod, whatever the search or filter shows. It sits above the search box in the shared `StatusStrip` style and is read out politely when it changes.
  - The chip labels Enabled and Disabled are kept; the kit's On and Off wording is used in the strip only.
- **Evidence:** before-run [48406234224](https://github.com/Agent690/ObsidianMM/actions/runs/48406234224) failed the 5 new cases, with 2 guards passing; after-run [48408004333](https://github.com/Agent690/ObsidianMM/actions/runs/48408004333) passed Core 250, Desktop 373, Integration 906 and the self-check.
- **Not verified:** the look on the owner's screen.
- **Next:** My Mods part 3, the details panel as the kit lays it out (checks, details and in-game confirmation as sections).

## Design V2 My Mods, part 1: rows

- **Branch:** `design/my-mods-rows`, built on `design/shared-patterns` (PR #158). [PR #159](https://github.com/Agent690/ObsidianMM/pull/159). Merge #158 first; if #159 goes first, #158 becomes empty.
- **Changed:** each installed-mod row follows the kit's screen 03: select box, an on/off switch, name with the status in words, at most one action, and a ⋯ button.
  - The switch is the new `ctl:PlanSwitch`, a button that runs `ToggleCommand` and shows `IsEnabled`. It never switches by itself: the plan still appears first and nothing changes until Apply. Its accessible name says what it will prepare ("Turn off Cool").
  - The one action comes from `InstalledModRow.RowAction`: Switch to this version, then Get update, then "Why?" for a compatibility warning or block (opens the details). Otherwise there is none.
  - The ⋯ button is the new `ctl:MenuButton`. It opens the row's existing right-click menu, which still has Details, Disable or Enable, Repair, Reinstall, Pin, the in-game answers, Mod page and Uninstall.
  - The details panel gains "It works in game" and "Doesn't work in game" side by side, and Uninstall as its danger button. The Delete key still prepares an uninstall.
- **Evidence:** before-run [48399101558](https://github.com/Agent690/ObsidianMM/actions/runs/48399101558) failed 13 new cases; after-run [48400509397](https://github.com/Agent690/ObsidianMM/actions/runs/48400509397) failed one existing test (the in-game buttons had left the row), fixed by putting them in the details panel; after-run [48402231153](https://github.com/Agent690/ObsidianMM/actions/runs/48402231153) passed Core 250, Desktop 367, Integration 905 and the self-check.
- **Not verified:** the look and the ⋯ menu opening under the button, on the owner's screen. `MenuButton` opening its menu has no automated test (no UI-thread test harness for controls in this repo).
- **Next:** My Mods part 2, filter chips with counts and the status strip.

## Design V2 step 3: shared page patterns

- **Branch:** `design/shared-patterns` from `ee0bb11`. [PR #158](https://github.com/Agent690/ObsidianMM/pull/158). Step 3 of the Violet Unified design kit order (theme, then shared styles, then one page per PR).
- **Changed:** `Themes/Controls.xaml` gains the kit patterns the app lacked: `StatusStrip`, `ActionBar`, `StatTile` and `StatNumberText`, `TableRow`, `TableHeaderRow` and `TableHeaderText`, `MonoText`, `KeyCap`, `StepDot` (plus `Done`, `Current`, `Failed`) and `GroupLabelText`. They use this app's theme brushes, not the kit's `OMM.*` keys, so they follow all nine themes. The kit's 12 and 13 point text is raised to 14 (`ReadabilityTests`). Buttons, chips, banners and status pills already existed and are kept. `Harness/ControlGallery.xaml` draws each new pattern with example data. No page uses them yet; that starts with the page PRs.
- **Evidence:** before-run [48392911467](https://github.com/Agent690/ObsidianMM/actions/runs/48392911467) failed the 21 new cases; after-run [48394700941](https://github.com/Agent690/ObsidianMM/actions/runs/48394700941) passed Core 250, Desktop 358, Integration 899 and the self-check. A new guard checks that every brush named in `Controls.xaml` is defined by `ThemeService`; it passed on the existing styles too.
- **Not verified:** the gallery screenshot itself. The `ui-screenshots` artifact of run 48394700941 could not be downloaded from this session (artifact storage host not reachable).

## BUG-042 Field outlines

- **Branch:** `fix/field-border-contrast` from `7581e69`. [PR #157](https://github.com/Agent690/ObsidianMM/pull/157). Design V2 step 2, found in step 1 (PR #156).
- **Changed:** new `ThemeTokens.ControlBorder`: the elevated surface colour lightened only until it reaches 3:1 on every surface (`ThemePalette.LightenUntil`, now internal). `ThemeService` adds `ControlBorderBrush`; `InputTextBox`, `InputPasswordBox` and the implicit `ComboBox` style use it. Panels, chips and other decorative edges keep `BorderSubtleBrush`.
- **Evidence:** before-run [48387495148](https://github.com/Agent690/ObsidianMM/actions/runs/48387495148) failed all 21 new cases; after-run [48389009264](https://github.com/Agent690/ObsidianMM/actions/runs/48389009264) passed Core 250, Desktop 358, Integration 877 and the self-check. Measured outlines: 3.01:1 (Neon Protocol) to 3.18:1 (Phantom Blood).
- **Not verified:** the look on the owner's screen. Checkboxes already use `TextSecondaryBrush` (above 4.5:1) and were not changed.

## Design V2 step 1: Violet Unified theme

- **Branch:** `design/violet-unified-theme` from `2a179c3`. [PR #156](https://github.com/Agent690/ObsidianMM/pull/156). Started on the owner's instruction (2026-12-10) to apply the ObsidianMM V2 Violet Unified design kit, following the kit's own order: theme first, then shared styles, then one page per PR.
- **Changed:** `ThemeCatalog` gains `violet` ("Violet Unified"): canvas `#0C0D15`, panel `#171925`, accent `#B9A1FF`, primary action `#9370F5` with dark text. Cyan stays the default. `PrimaryActionBrushTests` now picks the "original" themes as those without a primary-action override, so it keeps checking the same seven.
- **Evidence:** before-run [48377756610](https://github.com/Agent690/ObsidianMM/actions/runs/48377756610) failed the 3 new tests; after-run [48379546374](https://github.com/Agent690/ObsidianMM/actions/runs/48379546374) passed Core 241, Desktop 349, Integration 874 and the self-check.
- **Not verified:** how the theme looks on the owner's screen. The kit's WPF preview was not built (the kit says so itself).
- **Found, not fixed here:** text fields in every theme draw their edge with `BorderSubtleBrush`, which is the elevated surface colour (`ThemeService.cs:148`, `Controls.xaml:398`), so a field's outline is barely visible against the panel. WCAG 2.2 asks for 3:1 for the parts that identify a control. This is separate from the theme and needs its own test-first fix.

## BUG-032 follow-up: Uninstall, Reinstall and undo uninstall

- **Branch:** `fix/bug-032-uninstall-reinstall-commit` from `main` after #152. [PR #153](https://github.com/Agent690/ObsidianMM/pull/153).
- **Changed:** Uninstall's file removal, both commits of a Reinstall, and the deployment of an undone uninstall pass the on/off state to the same database commit as the files (`EnabledChange`), as Enable and Disable do since BUG-032; the separate `SetEnabled` calls after them are gone. Because the removal now saves the mod as off first, the uninstall snapshot keeps the state from before the uninstall (`WasEnabled = change.Mod.Enabled`), so Undo still deploys a mod that was on.
- **Evidence:** before-run [48359855954](https://github.com/Agent690/ObsidianMM/actions/runs/48359855954) failed the 4 new tests; after-run [48361338333](https://github.com/Agent690/ObsidianMM/actions/runs/48361338333) passed them but broke undo of an uninstall in 3 existing tests (the snapshot took the new "off" state), fixed in the next commit; after-run [48362885749](https://github.com/Agent690/ObsidianMM/actions/runs/48362885749) passed Core 238, Desktop 344, Integration 874 and the self-check.
- **Not in this PR:** the version-switch rollback (`ModLifecycleService`, `DeployFromLibraryAsync(..., rollback: true)` followed by `SetEnabled`) still saves the on/off state separately. It needs a crash test inside a failed switch first.

## Undo uninstall preview (follow-up to BUG-039)

- **Branch:** `fix/undo-uninstall-plan-check` from `a6c2fd3`. [PR #152](https://github.com/Agent690/ObsidianMM/pull/152).
- **Finding:** no plan check is needed when applying. `RestoreUninstalledAsync` deploys exactly the snapshot's file records: `StageAsync` matches each by hash and size in the verified library copy or refuses (`ModLifecycleService.cs:661`), and `PlanInstall` only writes or shares those files or refuses (`DeploymentCoordinator.PlanInstall`). The gap was the preview: it showed only the mod's name. The BUG-039 entry below said the preview already listed the files; that was wrong.
- **Changed:** the undo preview lists each file a restored mod puts back (`InstalledModsViewModel`, restore lines). Mods that were disabled are registered only, so no files are listed for them.
- **Evidence:** before-run [48352540362](https://github.com/Agent690/ObsidianMM/actions/runs/48352540362) failed the new test; after-run [48354960643](https://github.com/Agent690/ObsidianMM/actions/runs/48354960643) passed Core 238, Desktop 344, Integration 870 and the self-check.

## BUG-041 Pipe held open by a stalled sender

- **Branch:** `fix/bug-041-pipe-read-timeout` from `b162264`. [PR #151](https://github.com/Agent690/ObsidianMM/pull/151). Last finding from AUDIT-01.
- **Changed:** `SingleInstance.Listen` gives each connection 2 seconds to send and close (a linked token with `CancelAfter`). A sender that runs out of time is dropped with whatever it sent, and the listener waits for the next one. An internal constructor (pipe name, read limit) and `TrySend(pipeName, message)` let tests use their own pipe; the app still uses the per-user pipe name.
- **Evidence:** before-run [48346162826](https://github.com/Agent690/ObsidianMM/actions/runs/48346162826) failed the 2 stalled-sender tests (the guard passed); after-run [48347781456](https://github.com/Agent690/ObsidianMM/actions/runs/48347781456) passed Core 238, Desktop 343, Integration 870 and the self-check.
- **Not verified:** a real second launch handing a link over on the owner's PC; the tests use the same pipe code with a test pipe name.

## BUG-040 One game folder added twice

- **Branch:** `fix/bug-040-same-folder-twice` from `cf1e565`, with `audit/edge-inputs` merged in (PR #149, where BUG-040 was found). [PR #150](https://github.com/Agent690/ObsidianMM/pull/150).
- **Changed:** new `FolderIdentity.IsSameFolder` (`src/ObsidianMM.Games/FolderIdentity.cs`) compares the volume serial number and file id on Windows, so 8.3 short names, `subst` drives and junctions on the way resolve to one folder; missing folders fall back to comparing full paths. `GamesViewModel.Add` and `ConfirmMove` check every stored installation first and say which one already uses the folder. Stored paths keep the spelling the user chose. `ObsidianMM.Games` now allows unsafe blocks for the `LibraryImport` generator, as `ObsidianMM.Deployment` already does.
- **Evidence:** before-run [48337603945](https://github.com/Agent690/ObsidianMM/actions/runs/48337603945) failed the 3 new junction tests; after-run [48339483179](https://github.com/Agent690/ObsidianMM/actions/runs/48339483179) passed them but failed the 2 view-model tests' clean-up (the recursive delete met the junction), fixed in the next commit; after-run [48341379597](https://github.com/Agent690/ObsidianMM/actions/runs/48341379597) passed Core 238, Desktop 340, Integration 870 and the self-check.
- **Not verified:** the 8.3 case (short names are off on the CI volume, so the test returns early) and `subst` drives (not tested, because it would change a machine-wide drive mapping). Both go through the same file-id check as the junction case.

## AUDIT-01 Edge inputs

- **Branch:** `audit/edge-inputs` from `cf1e565`. Documents only. Last item of the Claude Code fix brief.
- **Result:** archive names, archive links (zip), archive size and shape, the worker report, junctions inside the game folder, the named pipe and nxm:// links hold, each with code and test evidence in [SECURITY_AUDIT.md section 11](SECURITY_AUDIT.md#11-edge-inputs-audit-01-2026-12-09).
- **Findings:** BUG-040 (Medium, one game folder registered twice) and BUG-041 (Low, pipe can be held open by a same-user process). Both open.
- **Not verified:** RAR and 7z link entries have no test; a link that reached disk is still refused by `StagedFolderVerifier`.

## BUG-039 Reinstall preview

- **Branch:** `fix/bug-039-rebuilt-plan-check` from `84c2f49`. [PR #148](https://github.com/Agent690/ObsidianMM/pull/148). Claude Code brief, finding 6.
- **Changed:** the Reinstall preview stages the library copy, lists the files it will put back in a note and keeps them in `ModChange.Files`. After the removal, `DeployFromLibraryAsync` compares the rebuilt install plan with them (`DifferenceFromFiles`, as for version switches); on a difference nothing is put back, the mod stays disabled and the message says to review it again. Switch rollback stays exempt.
- **Evidence:** before-run [48323637197](https://github.com/Agent690/ObsidianMM/actions/runs/48323637197) failed the 2 new tests (the guard passed); after-run 48325104327 failed only on `dotnet format` (a long line, split in the next commit); after-run [48326738931](https://github.com/Agent690/ObsidianMM/actions/runs/48326738931) passed Core 238, Desktop 338, Integration 865, self-check and the release jobs.
- **Not in this PR:** undo of an uninstall re-registers the mod and deploys from its snapshot without the same check; its preview listed only the mod's name (corrected 2026-12-09; see "Undo uninstall preview" above).

## BUG-033 Reused transaction numbers

- **Branch:** `fix/bug-033-unique-tx-artifacts` from `7d97104`. [PR #147](https://github.com/Agent690/ObsidianMM/pull/147). Claude Code brief, finding 9.
- **Changed, no schema change:** each `Execute` gets a run id and writes backups to `tx-{id}-{run}` (older `tx-{id}` folders stay readable, because undo reads the full path from the journal). `DeploymentJournal.Complete` never overwrites an earlier completed journal. `IDeploymentStore.GetPlanHash`: `Recover` trusts the database's state for change N only when the plan hashes match; otherwise it undoes the journal by its own records and leaves the other change's row alone. Journals without a plan hash keep the old behaviour.
- **Why not AUTOINCREMENT:** a restored database brings back its own `sqlite_sequence`, so numbers would still repeat, and rebuilding `Transactions` under foreign keys is a migration risk.
- **Evidence:** before-run [48317764661](https://github.com/Agent690/ObsidianMM/actions/runs/48317764661) failed the 3 new tests; after-run [48319431070](https://github.com/Agent690/ObsidianMM/actions/runs/48319431070) passed Core 238, Desktop 338, Integration 862 (all crash-recovery tests included), self-check and the release jobs.
- **Not verified:** a real database restore on the owner's PC.

## BUG-032 On/off state saved with the files

- **Branch:** `fix/bug-032-commit-enabled-state` from `eea261c`. [PR #146](https://github.com/Agent690/ObsidianMM/pull/146). Claude Code brief, finding 8.
- **Changed:** `EnabledChange` (Core) carries a mod's new on/off state. `SqliteDeploymentStore.Commit` saves it in the same database transaction as ownership and the committed state; `DeploymentCoordinator.Execute` passes it through; Disable and Enable in `ModLifecycleService` use it instead of a separate `SetEnabled`.
- **Evidence:** before-run [48312217712](https://github.com/Agent690/ObsidianMM/actions/runs/48312217712) failed the two crash tests; after-run [48313871012](https://github.com/Agent690/ObsidianMM/actions/runs/48313871012) passed Core 238, Desktop 338, Integration 859, self-check and the release jobs.
- **Did not reproduce:** the audit said Mod Doctor's Repair would put a disabled mod back after such a crash. `LifecycleTests.After_a_crash_while_disabling_a_repair_never_puts_the_mod_back` passed before the fix too; it stays as a guard.
- **Not in this PR:** Uninstall and Reinstall still save the mod record separately from the file commit (`RemoveInstalled`, `SetEnabled` after redeploy).

## BUG-038 LICENSE and similar files

- **Branch:** `fix/bug-038-license-files` from `70733e7`. [PR #145](https://github.com/Agent690/ObsidianMM/pull/145). Found while checking the owner's Nexus downloads on 5 Dec 2026.
- **Changed:** `DocumentationNames` (Games) matches LICENSE, LICENCE, COPYING, NOTICE, README, CHANGELOG, CHANGES, AUTHORS and CREDITS without an extension by exact name. `FrameworkLayouts` and `UnrealPackageClassifier` list them as ignored and never install them. Any other file without an extension still stops the install.
- **Effect:** the B1CSharpLoader 1.2.0 release from Nexus (which ships `LICENSE`) is recognised as the C# loader framework instead of being refused.
- **Evidence:** before-run [48307172884](https://github.com/Agent690/ObsidianMM/actions/runs/48307172884) failed the 6 new cases (the guard passed); after-run [48308652474](https://github.com/Agent690/ObsidianMM/actions/runs/48308652474) passed Core 238, Desktop 338, Integration 856, self-check and the release jobs.
- **Not verified:** installing the real B1CSharpLoader 1.2.0 archive in ObsidianMM on the owner's PC.

## BUG-037 Archive worker report checked against disk

- **Branch:** `fix/verify-staged-files` from `3564057`. [PR #143](https://github.com/Agent690/ObsidianMM/pull/143). The owner's patch `fix1-verify-staged-files.patch`, applied unchanged and split test-first.
- **Changed:** `StagedFolderVerifier` (Infrastructure) lists the staging folder in the main process without following links and requires the worker's file list to match it exactly. Every record is rebuilt from disk (path rules, risk from `FileTypePolicy`, size, SHA-256). Links and blocked types refuse the archive. `ArchiveStager` runs it before the virus scan.
- **Also on this branch:** the lock-file fix from [PR #144](https://github.com/Agent690/ObsidianMM/pull/144) (SharpCompress 0.50.12), without which nothing on `main` restores. The same commit is in #144.
- **Evidence:** before-run [48299760279](https://github.com/Agent690/ObsidianMM/actions/runs/48299760279) failed the 5 new tests only; after-run [48301319646](https://github.com/Agent690/ObsidianMM/actions/runs/48301319646) passed Core 238, Desktop 338, Integration 849, self-check and the release job, which stages real archives through the real worker.
- **Not verified:** speed on very large archives (every file is hashed a second time in the main process).

## BUG-031 Maximum security after install

- **Branch:** `fix/bug-031-maximum-everywhere` from `3fe0523`. [PR #138](https://github.com/Agent690/ObsidianMM/pull/138). Claude Code brief, finding 5.
- **Owner decision used:** when the virus scan cannot run, today's rule stays (blocks only under Maximum, a review item otherwise). Unchanged here.
- **Changed:** `LifecycleGame.Security` is filled from Settings by My Mods (also used by Profiles). `ModLifecycleService.CodeRefusal` is the single check for adding code: Enable, Reinstall, Repair, version switch, Vanilla Mode off, profile switches and undo are refused under Maximum. Disable and Uninstall are never blocked; rolling back a failed version switch is exempt so it always finishes.
- **Evidence:** before-run [47505406775](https://github.com/Agent690/ObsidianMM/actions/runs/47505406775) failed the 5 new tests (the 2 guard tests passed); after-run [47506039207](https://github.com/Agent690/ObsidianMM/actions/runs/47506039207) passed Core 238, Desktop 338, Integration 844, self-check and the release jobs.
- **Not covered by a test:** the version-switch path (a switch needs two Nexus-linked versions of one mod); it uses the same check. Not verified on the owner's PC.
- **Not in this PR:** binding approvals to rebuilt plans (finding 6).

## BUG-030 Network time-outs

- **Branch:** `fix/bug-030-timeouts` from `09613e2`. [PR #136](https://github.com/Agent690/ObsidianMM/pull/136). Taken over from the Codex lane at the owner's request; replaces #131 (release list only, reverted in #133) and re-uses its release-list change.
- **Changed:** `HttpCancellation.IsUserCancel` separates the caller's own cancel from HttpClient's time-out. `NexusApiClient`, `SafeDownloader` and `GitHubFrameworkReleases` turn a time-out into their own errors. The download queue retries a time-out, fails only the affected download on an unexpected error and restarts a stopped worker. Frameworks and My Mods show a message instead of letting the time-out close the app. The release list stops at 4 MB while reading.
- **Evidence:** before-run [47430356900](https://github.com/Agent690/ObsidianMM/actions/runs/47430356900) failed the 9 new tests only (the caller-cancel guard passed); after-run [47431476635](https://github.com/Agent690/ObsidianMM/actions/runs/47431476635) passed Core 238, Desktop 329, Integration 833 and self-check.
- **Left out on purpose:** `LastCheckedUtc` is still set after a failed check, as `UpdateTests.The_check_skips_pinned_mods_and_stops_at_the_rate_limit` requires. BUG-029 has merged in #135. The `App.xaml.cs` backstop remains a separate follow-up.
- **Not verified:** a real stalled connection on the owner's PC.

## BUG-029 Single instance (re-applied)

- **Branch:** `fix/bug-029-reland` from `09613e2`. [PR #135](https://github.com/Agent690/ObsidianMM/pull/135). Same change as #130, merged as #132 and reverted in #134 (no reason recorded).
- **Owner decision used:** a second launch brings the open window to the front.
- **Changed:** `InstanceLock` holds `State\instance.lock` for the life of the owner process, checked after the CI and archive-worker branches in `App.xaml.cs`. A second copy hands its link or an activate message to the open window through `StartupGate` and exits without touching storage. The pipe listens before storage set-up; `PendingLinks` keeps up to 8 messages until the window exists. `DeploymentCoordinator.Recover` takes the game lock in the orphan sweep and skips a game another window holds. Error handlers are registered before storage set-up.
- **Evidence:** before-run [47429969663](https://github.com/Agent690/ObsidianMM/actions/runs/47429969663) failed the 10 new tests only; after-run [47431119013](https://github.com/Agent690/ObsidianMM/actions/runs/47431119013) passed Core 238, Desktop 334, Integration 831, self-check and the ZIP first and second start.
- **Not verified:** two real launches on a Windows desktop (window focus, link hand-over timing).
- **Kept on purpose:** a second external link during review is still ignored (`NexusViewModelTests.External_link_needs_confirmation_and_keeps_credentials_out_of_the_review`).

## BUG-034 Confirm profile deletion

- Branch `fix/bug-034-profile-delete-confirm` from `167bb42`. Profiles, Backups and Downloads share the confirmation control in `Controls/ConfirmButton.cs` and `Themes/Controls.xaml`. The pages keep ownership of the pending action.
- A profile is deleted only after confirmation. Keep leaves its choices in place. The store still refuses active-profile deletion. Stopping a folder watch requires confirmation and keeps existing files. Snapshot deletion still uses its existing safeguards.
- Status: [Windows CI passed 1,390 tests and packaging](https://github.com/Agent690/ObsidianMM/actions/runs/47419573429). HOLD for owner review. See [TEST_MATRIX.md](TEST_MATRIX.md#bug-034-confirm-profile-deletion).

## Security council follow-up: MSIX bundles

- Branch `fix/council-msixbundle-filter` from `c9b922b`.
- `FileTypePolicy.cs` blocks Windows MSIX app bundles. `ArchiveRulesTests.cs` covers a mixed-case Windows path with that extension.
- The policy inspection confirmed the missing entry on main. Windows build and test evidence is pending in the PR checks. S10, S11 and production signing remain release gates.

## Security council fixes

- **Branch:** `fix/security-council-hardening` from `84d529f`.
- **Changed:** `FrameworkLayouts.cs` and My Mods mark provenance as unverified when checking a layout and explain code permissions and scan policy at approval. `ProfileTransfer.cs` preserves shared rules on import. `NexusViewModel.cs`, the application’s NXM handler and Nexus view require confirmation for external links. The archive validators and download host lists have stricter rules.
- **Status:** Merged in [PR #124](https://github.com/Agent690/ObsidianMM/pull/124) as `c9b922b`. The [Windows run on main](https://github.com/Agent690/ObsidianMM/actions/runs/47392536418) passed all 1,384 tests, startup self-check, UI rendering and the ZIP, Setup and MSI lifecycle checks. Release remains on HOLD for S10 consumer Windows and in-game validation, S11 independent sign-off and production signing.
- **Framework provenance:** The built-in download still checks the release digest before handing off to My Mods. The archive preview displays its conservative label because it does not carry that evidence forward.
- **Follow-up:** Reconciled the completed CQA-03/CQA-04 items in [NEXT_PHASE_ROADMAP.md](NEXT_PHASE_ROADMAP.md) and the partial S10 evidence in [ROADMAP.md](ROADMAP.md). This update changes stabilization records only.

## Obsidian Glass V2 — U03 Overview

- **Branch and baseline:** `ui/u03-overview` from `c73e2e4`. U02 shell and U11 Task Center are merged.
- **Changed:** `Views/OverviewView.xaml` groups the active game and two-by-two summary beside a dedicated Quick actions column. Quick actions take the full page width before a game is added. The existing verification, launch, backup-before-launch and next-step bindings drive the page.
- **Evidence:** `Harness/ShellHarness.cs` adds no-game and large-interface screenshots alongside the existing standard and narrow fixture screenshots. Commands and status still come from the existing view models.
- **Status:** Windows checks and Overview visual review passed on `f95dea7`. HOLD for owner review in [PR #103](https://github.com/Agent690/ObsidianMM/pull/103). See [TEST_MATRIX.md](TEST_MATRIX.md#u03-overview).
- **Open scope:** Recent activity and storage usage need a validated data source and empty-state design before they are displayed. The Overview has no load-order control.
- **Merged:** [PR #103](https://github.com/Agent690/ObsidianMM/pull/103) as `dc7cd44` on 2026-12-03; the HOLD above is cleared.

## Release readiness documentation

- **Branch:** `docs/stabilization-readiness` from `cb83419`. Build 9 remains a private testing draft.
- **Changed:** Updated the README and game compatibility notes, scoped the Wukong smoke-test guide to an asset-only mod, and clarified S10 evidence in the release checklist and bug tracker.
- **Evidence:** The owner-provided diagnostics dated 2026-12-04 record verification of Wukong build `21393610`, mod operations, and verified save backups. The report does not confirm a mod loaded in game or identify the exact ObsidianMM commit.
- **Checks:** `git diff --check` passed. A local scan using the repository's Markdown link rules resolved all 183 relative links across 38 tracked Markdown files.
- **Status:** HOLD for the in-game smoke test, consumer Windows install checks, U13 display and benchmark evidence, independent review and production signing.

## Where things stand (BUG-023, 2026-12-04)

- **Agent:** Claude Code
- **Phase:** a test-first fix of BUG-023, chosen by the owner on 2026-12-04
- **Branch:** `fix/bug-023-diagnostics-spacing` from `main` at 97fbda5 (#119). PR #122
- **Completed:** the Diagnostics launch status line is shown only when it has text (`HasLaunchStatus`), so the Check and
  launch card ends below its buttons. TDD evidence: [tdd/bug-023.tdd.md](tdd/bug-023.tdd.md)
- **Tests:** RED run 47367925569 (exactly the 2 new cases fail, for the intended reasons); GREEN run 47369055814, all
  three jobs green: Core 222, Desktop 323, Integration 819, self-check exit 0. `diagnostics-1-doctor-and-storage.png`
  read before and after
- **Not verified:** coverage (CI collects none)
- **Next required action:** the owner reviews #122 once its description no longer says "Not ready to merge"
- **Owner approval:** needed to merge

## Earlier: archive worker sandbox (2026-12-04)

- **Agent:** Claude Code
- **Phase:** post-V1 backlog item "restricted parser worker" (THREAT_MODEL), chosen by the owner on 2026-12-04
- **Branch:** `feature/archive-worker-sandbox` from `main` at 9288292 (#115). PR #116
- **Completed:** `Platform/WorkerSandbox.cs`: labels a folder so a low-integrity process may write there; a job object
  (kill on close, one process, 1 GB per process, die on unhandled exception, no clipboard, desktop, display, system
  parameter or exit-Windows calls); lowers a token to low integrity. `ArchiveWorker`: the parent labels the staging folder
  and puts the worker in the job before sending the request; the worker lowers itself through the new
  `ArchiveStager.BeforeDecoding` hook (after its staging lock and lease, which live in the staging root it can no longer
  write to, and before it reads the archive), reports its integrity level, and the parent uses only a "Low" result. Any
  failure to restrict refuses the archive. SECURITY_AUDIT §10 and THREAT_MODEL updated
- **Residual risk (not done):** no AppContainer, so the worker can still read the user's files and use the network. The
  job omits the global-atom and USER-handle UI limits, which could break WPF's start-up in the worker
- **Tests:** before: run 47343865105 (all 7 new cases fail; the control run outside the job passes). The first
  tests-first run, 47343486446, did not compile (no implicit `System.IO` in the Desktop tests). After: run 47344954412
  (CS0102: constants named like the structs), then run 47345184006, all three jobs green: Core 222, Desktop 322,
  Integration 818, self-check exit 0
- **End-to-end evidence:** the screenshot harness and the self-check run with the real worker (`UseArchiveWorker =
  true`, App.xaml.cs). The harness checks and installs the UE4SS fixture through it (`ShellHarness.Frameworks.cs`,
  `frameworks-3-ue4ss-installed.png`); an extraction from a worker that was not at low integrity is refused, so that
  install shows the sandbox engaged on the Windows runner
- **Not verified:** on the owner's PC; with security software that hooks child processes; large 7z archives through
  the worker (the corpus tests run in-process)
- **Merged:** #116 as 33fc0f0. Main CI run 47346626398 at 33fc0f0: all three jobs green, Core 222, Desktop 322,
  Integration 818, self-check exit 0. This entry's record commit (dadb1ae) was pushed after the merge and arrives
  through a separate records PR
- **Open:** #117 (opened by the owner from `feature/framework-download`) repeats records that #115 already put on
  `main` and conflicts with it; it can be closed without merging
- **Next required action (owner):** the PC steps in "Earlier: after #113 and #114" (try Download… and Check
  compatibility, U13 `--measure` and scaling); S07 signing; S10; S11 and U14 reviewer

## Earlier: after #113 and #114, 2026-12-04

- **Agent:** Claude Code (records only; no code changed)
- **State:** the compatibility check (#113, merged as 28c4066) and the framework download (#114, merged as b1e04c7)
  are on `main`. Main CI run 47337708063 at b1e04c7: all three jobs green, Core 222, Desktop 317,
  Integration 816, self-check exit 0
- **Next required action (owner):** on the real PC with the game closed, try Frameworks → Download… and My Mods →
  Check compatibility, and choose "It works in game" on the UE4SS version that works. U13 still needs the two
  `--measure` runs and the display-scaling check; U14 needs U13 and a reviewer; S07 signing, S10 and S11 as before
- **No agent should start a ticket until the owner says so**

## Earlier: framework download (2026-12-04, merged as b1e04c7)

- **Agent:** Claude Code
- **Phase:** a feature the owner asked for on 2026-12-04 ("you add auto download or download option?", then "start next
  step"). The owner chose GitHub's published SHA-256 as the proof a file is genuine, and stable releases only
- **Branch:** `feature/framework-download` from `main` at 919ba2a (#112). PR #114. Independent of #113
- **Completed:** `Providers/GitHub/FrameworkReleases.cs`: `GitHubFrameworkReleases` lists stable releases of the
  repository the profile names (`FrameworkProfile.ReleaseRepository`, `ReleaseAssetPattern`; set for Wukong's UE4SS and
  CSharpLoader), only the framework's own asset, only from that repository's release-download address, no token. A file
  is downloaded only with a GitHub SHA-256 and kept only if it matches. The Frameworks page has Download… (the list;
  newest with a checksum chosen; the installed one marked) and Download and check (downloads, verifies, opens My Mods'
  check). Installing still needs the preview, the code consent and Apply. SECURITY_AUDIT §4a records the new source
- **Not verified:** the real GitHub API and asset names. This session can't call GitHub's API for those repositories,
  so the B1CSharpLoader asset pattern is based on the owner's file name `B1CSharpLoader-0.0.8.zip`, and whether GitHub
  publishes digests for older assets is unknown (releases without one are listed but can't be downloaded). The
  download list was not screenshotted: the harness has no network. Nothing was downloaded on the owner's PC
- **Tests:** before: run 47335246487 (15 new cases fail; 4 guard cases pass: no checksum or no service means no
  download, a foreign address and no repository mean an empty list). The first tests-first run, 47334828038, did not
  compile (a missing `using` in the test). After: run 47336418389, all three jobs green: Core 222, Desktop 317,
  Integration 816, self-check exit 0. `frameworks-3-ue4ss-installed.png` read (Download… on the card)
- **Merged:** #114 as b1e04c7 (this entry's record commit, abfc71b, was pushed after the merge and arrives here)

Read this first when continuing stabilization, whether you are Claude Code, Codex or a person.

## Earlier: compatibility check (2026-12-04, merged as 28c4066)

- **Agent:** Claude Code
- **Phase:** a feature the owner asked for on 2026-12-04 after Black Myth: Wukong crashed with B1CSharpLoader 0.0.8 and
  UE4SS v4.0.0 enabled: "a compatibility check feature to verify mod/game version matching, system and mode support, and
  any required tools or files". Scope chosen by the owner: build, frameworks and files, system, known-good versions;
  missing needs block (as today), the rest warns; shown before install and enable, per mod, on Diagnostics, with a refresh
- **Branch:** `feature/compatibility-check` from `main` at 919ba2a (#112). PR #113
- **Completed:**
  - `CompatibilityChecker` (`ObsidianMM.Deployment`, read only), per installed mod: the game build (your "It works in
    game" and the new "Doesn't work in game" notes; confirmed only on an earlier build is a warning); what it needs (its
    framework, declared requirements and conflicts; a framework found installed by hand is a warning); its files (only
    from the button; missing or changed ones block); for a framework, the versions confirmed on this build. This PC:
    64-bit Windows 10/11, the verification and framework folder checks, free space on the game drive
  - It decides nothing: enabling without a requirement is still refused by `ModLifecycleService.CheckDependencies`, and
    launch is still blocked by Mod Doctor's existing blockers
  - `ICompatibilityStore.ListForBuild` (no schema change). Known-good versions are versions still in My Mods, enabled or
    disabled: uninstall deletes a registration's notes (`SqliteModRepository.RemoveInstalled`, existing behaviour)
  - Mod Doctor: two new warnings, `compatibility-broken` and `framework-version`
  - My Mods: a status pill and the reason on each row; every check with what to do in the details; Check compatibility
    (with files), its summary and this PC; "Doesn't work in game"; a Compatibility line in the Safety confirmation for
    enable and install
- **Not done:** the DirectX (or other render) mode. No game config key for it is verified, and the blueprint forbids
  made-up data. Nexus pages carry no machine-readable game version, so "mod made for build X" is not checked either
- **Tests:** before: run 47328783047 (34 new cases fail; `The_check_changes_nothing` passes as a guard). The first
  tests-first run, 47328272521, stopped at `dotnet format`. After: run 47330052147 (CS0120: `System` is a property name
  inside the report), 47330283917 (format), 47330670382 (four tests assumed confirmations survive uninstall; they don't,
  by design; the tests now keep the confirmed version disabled, assertions unchanged). Last run 47331740213, all three
  jobs green: Core 222, Desktop 310, Integration 804, self-check exit 0. `mymods-18-compatibility.png` read
- **Not verified:** `mymods-19-compatibility-details.png` shows the same view as 18: the details pane is below the
  fold, so its look is checked by tests only. Nothing was run against the owner's real game
- **Merged:** #113 as 28c4066

## Earlier: Obsidian Glass V2 after U12 (2026-12-04)

- **Agent:** Claude Code (records only; no code changed)
- **State:** U00–U12 are merged. `main` is at `31ec12c` (#110); [run 47306958493](https://github.com/Agent690/ObsidianMM/actions/runs/47306958493)
  passed all three jobs: Core 217, Desktop 300, Integration 783, startup self-check exit code 0
- **Next required action (owner):** U13 DPI and performance needs the owner's PC; U14 independent audit needs U13 first
  and a third reviewer named by the owner. Stabilization: S07 release HOLD for signing; S09 HOLD for the owner's
  `--measure`; S10 and S11 not started (owner's PC and games; a reviewer other than Claude)
- **Open owner decisions:** heading sizes; what "Required scan" means; `ui/` branch names; the right-hand drawer;
  Safety Mode semantics
- **Owner housekeeping:** delete `ci/ui-audit-tests-first`; the R02 delete script; R03
- **No agent should start a ticket until the owner says so**

## Earlier: Obsidian Glass V2: U05 Safety UX (2026-12-04, merged as a45bd22)

- **Agent:** Claude Code
- **Phase:** Obsidian Glass V2, ticket U05; the owner said "Yes start U05, Safety UX" on 2026-12-04
- **Branch:** `ui/u05-safety` from `main` after #101 (merged as 5d997f7) and #105. PR #107
- **Completed:** one Safety Confirmation (`ViewModels/SafetyConfirmation.cs`) shown from one DataTemplate in
  `Themes/Controls.xaml`: title, what changes (game files added, removed, repaired; shared files; mods left alone; the
  profile or Vanilla Mode that follows), checks, and what is backed up first. A refused change shows an error `Banner`
  with what happened, what it means and what to do. Shown in the pinned My Mods plan bar (uninstall, enable, disable,
  version switch, Vanilla Mode, undo, profile switch), the install and update preview, and the Backups restore preview.
  It only describes the plan the services made; Apply, Install, Restore and Cancel are the same commands as before
- **Evidence for the wording:** removed files are backed up first and each file's hash is checked before it changes
  (`DeploymentCoordinator.cs` lines 341–392); a restore first snapshots the current saves (`SaveBackupService`,
  `SnapshotKind.BeforeRestore`, line 496)
- **Deviation from the blueprint:** "backup size" is shown as a file count. Plans carry no byte sizes
  (`PlannedStep` in `DeploymentModels.cs`), and U05 adds no service changes
- **Tests:** before: run 47197924199 (all 14 new cases fail). After: run 47199078249 failed one existing test
  (`ControlLibraryXamlTests`: my nested keyless Banner style made a second implicit Banner style); fixed with a template
  trigger. Last run 47200447095, all green: Core 209, Desktop 283, Integration 778, self-check exit 0. Screenshots
  `mymods-17-plan-bar.png`, `backups-2-restore-preview.png` and `gallery-cyan-100.png` read
- **Not verified:** the install preview's confirmation in a screenshot (the harness has no install-preview step that I
  read); a real refused plan from the services (the refused state is shown in the gallery only)
- **Merged:** #107 as a45bd22 on 2026-12-03

## Obsidian Glass V2 — U08 Frameworks and Profiles

- **Agent and branch:** Codex, `ui/u08-frameworks-profiles` from `a45bd22`, [PR #108](https://github.com/Agent690/ObsidianMM/pull/108). U02 and U05 are merged.
- **Changed:** Frameworks compatibility messages, read-only Required badges and separate per-preview code consent on My Mods. Profiles marks the active and test profiles, labels the existing preview commands, and keeps Delete visibly destructive.
- **Fixed:** The browser launcher permits the exact framework homepages in the shipped game profiles. The Frameworks archive shortcut is unavailable when the selected game has no known layouts.
- **Status:** HOLD for Windows verification and owner review. See [TEST_MATRIX.md](TEST_MATRIX.md#u08-frameworks-and-profiles).
- **Merged:** [PR #108](https://github.com/Agent690/ObsidianMM/pull/108) as `9ae02af` on 2026-12-04; the HOLD above is cleared.

### Profiles primary action follow-up

The Profiles page highlights New profile in normal mode and Preview return while a test profile is active. Row-level Preview switch actions use the secondary style and still open the existing review plan. [Windows verification](https://github.com/Agent690/ObsidianMM/actions/workflows/ci.yml?query=branch%3Aui%2Fprofiles-primary-action)


## Obsidian Glass V2 — U09 Backups and Diagnostics

- **Agent and branch:** Codex, `ui/u09-backups-diagnostics` from `9ae02af`, [PR #109](https://github.com/Agent690/ObsidianMM/pull/109). U05 and U08 are merged.
- **Changed:** Snapshot timeline, pinned restore preview and recovery wording, Mod Doctor severity groups, recovery card, and fixture coverage.
- **Result:** Actions stay visible while the restore plan scrolls. Interrupted-restore recovery identifies the existing pre-restore snapshot. Diagnostic recovery, findings actions and report export use their existing commands.
- **Status:** Windows CI and screenshot review passed on `f2c59df`. HOLD for owner review. See [TEST_MATRIX.md](TEST_MATRIX.md#u09-backups-and-diagnostics).
- **Merged:** [PR #109](https://github.com/Agent690/ObsidianMM/pull/109) as `c125239` on 2026-12-04; the HOLD above is cleared.

## Obsidian Glass V2 — U12 Theme consistency

- **Agent and branch:** Codex, `ui/u12-theme-consistency` from `c125239`, [PR #110](https://github.com/Agent690/ObsidianMM/pull/110). U09 is merged.
- **Changed:** Primary hover fill, link and update text brushes, and shared focus, selection and progress indicators. All eight identity palettes and saved theme IDs are preserved.
- **Result:** Crimson Shadow’s primary hover contrast rose from 3.81:1 to 7.05:1. Links and update captions use the text-contrast accent. Shared outlines and progress use the focus-contrast accent.
- **Status:** Windows CI and screenshot review passed on `ceaf14e`. HOLD for owner review. See [TEST_MATRIX.md](TEST_MATRIX.md#u12-theme-consistency).
- **Merged:** [PR #110](https://github.com/Agent690/ObsidianMM/pull/110) as `31ec12c` on 2026-12-04; the HOLD above is cleared.

## Obsidian Glass V2 — U13 DPI and performance

- **Branch and baseline:** `ui/u13-dpi-perf` from `31ec12c` after U12 merged. [PR #111](https://github.com/Agent690/ObsidianMM/pull/111).
- **Changed:** `MainWindow.xaml` wraps the shell header and status fields and fits switchers, the command palette and Task Center to the available space. `Views/PageView.xaml` uses a smaller heading gap when the sidebar is compact. `Harness/ShellHarness*.cs` adds fixed-pixel viewport screenshots and shell bounds checks.
- **Status:** Windows CI and the simulated DPI screenshot review passed on `fa20823`. HOLD for the owner’s Windows display and reference-PC performance run. See [TEST_MATRIX.md](TEST_MATRIX.md#u13-dpi-and-performance).

## Earlier: Obsidian Glass V2: U04 My Mods list (2026-12-03, merged as 5d997f7)

- **Agent:** Claude Code
- **Phase:** Obsidian Glass V2, ticket U04; the owner said "start next step" on 2026-12-03
- **Branch:** `ui/u04-mymods` from `main` at 8ae79c3 (after #98, #99 and #100); main merged in again at c73e2e4 (#102). PR #101
- **Completed:** the installed-mod list is a virtualized ListBox (recycling, still at most 200 rows shown since S09);
  the arrow keys move between rows and the row the keyboard is on has an accent border. Enter opens its details, Space
  selects it, Delete prepares its uninstall plan; nothing changes until Apply. Column headers with a box that selects or
  clears every row shown (hidden rows are never selected). A bulk bar while mods are selected: "2 selected", Enable,
  Disable, Uninstall selected (red) and Clear selection; Check files, Repair all and Vanilla stay below the list.
  Uninstall in the right-click menu is the red `DangerMenuItem`. The planned change is pinned at the bottom of the page,
  outside the scrolling part, in a column as wide as the page's (at most 1100); its lines scroll past 240 units
- **Changed files:** `InstalledModsViewModel.cs`, `Views/MyModsView.xaml`, `Themes/Controls.xaml` (`DangerMenuItem`,
  `ModRowItem`), the screenshot harness; `MyModsListTests` (Desktop), `MyModsListXamlTests` (Integration), both new
- **Tests:** before: run 47149589523 (all 20 new cases fail). After: run 47151028129, then two layout fixes to my own
  change (bulk-bar buttons lost their outline on the same background; the plan bar's width), last run 47154389689, all
  green: Core 209, Desktop 266, Integration 762, self-check exit 0. `mymods-16-selection.png` and
  `mymods-17-plan-bar.png` read
- **Not verified:** the keys (arrows, Enter, Space, Delete) and the right-click menu on a real desktop: the harness runs
  the commands; WPF's own Space handling in a ListBox may compete with the key binding. 10,000 mods: the list still
  builds at most 200 rows and recycles them, as S09 measured; not re-measured here
- **Merged:** #101 as 5d997f7

## S08 complete — cyan shard and Obsidian Pro (2026-12-03)

- **Branch:** `stabilization/s08-obsidian-pro` from `4fa9e62`.
- **Changed:** original cyan shard source in `branding/`; shared app and installer icon in `Assets/ObsidianMM.ico`; Obsidian Pro's primary button colours, theme resources and tests.
- **Result:** The eighth theme adds gold primary buttons and keeps the cyan focus colour. The icon is shared by the app, window, sidebar and both installers.
- **Status:** The owner merged [PR #100](https://github.com/Agent690/ObsidianMM/pull/100) as `8ae79c3`. [Windows CI](https://github.com/Agent690/ObsidianMM/actions/runs/47140244795) passed 1,217 tests. Production signing remains a release gate. The next validation is the [S09 reference-PC measurement](TEST_MATRIX.md#s09-reference-pc-measurement).

## Obsidian Glass V2 — U06 Games

- **Agent and branch:** Codex, `ui/u06-games` from `c73e2e4`, [PR #104](https://github.com/Agent690/ObsidianMM/pull/104). U02 is merged. U03 is still in review and the owner started U06 separately.
- **Completed:** Game cards show folder status, current game, source and build where available. Paths use one line with a full tooltip and Copy path action. Open folder uses the existing Explorer service after revalidating the install. Missing and rejected locations remain copyable. Moved games continue to require confirmation.
- **Changed paths:** Games view and view model, shell actions and composition, the Games screenshot harness, and focused desktop and XAML tests.
- **Evidence and outstanding work:** [TEST_MATRIX.md](TEST_MATRIX.md#u06-games). Windows verification and screenshot review passed on `fee0870`. HOLD for owner review. Tests use synthetic game folders.
- **Merged:** [PR #104](https://github.com/Agent690/ObsidianMM/pull/104) as `5b4c6bd` on 2026-12-03; the HOLD above is cleared.

## Earlier: Obsidian Glass V2: U11 Task Center (2026-12-03)

- **Agent:** Claude Code
- **Phase:** Obsidian Glass V2, ticket U11; the owner said "start next step" on 2026-12-03
- **Branch:** `ui/u11-task-center`, built on `ui/u02-shell`; main (with #96 and #97) merged in. PR #98, merged as 667dc5a
- **Completed:** a Tasks button in the top bar ("Tasks", or "Tasks 2" while two run) opens the Task Center, a drawer on
  the right, closed by default; Escape, a click outside, its close button or the Game or Profile drop-down closes it.
  Tabs Active, Queued, Completed and Failed with counts (the U01 segmented control); each task shows its name, a status
  pill in the source's words and its progress or reason. Real tasks only: the download queue and a change being
  applied on My Mods while it runs. Cancel and Retry are the queue's own commands and appear only where they apply;
  there is no pause, because the queue has none (cancelling keeps the partial file). The right panel stays as it is:
  turning it into the drawer is still an owner decision in the blueprint
- **Also fixed:** the Tasks button had pushed "Verified on this PC" off the top bar at 1280 wide. The search button is
  now "Search · Ctrl+K" (full wording in its tooltip and name), and the harness fails any 1280-wide screenshot at the
  default size whose top-bar chips don't fit (`CheckTopBarFits`)
- **Changed files:** `TaskCenterViewModel.cs`, `ShellViewModel.cs`, `MainWindow.xaml`, `MainWindow.xaml.cs`, the
  screenshot harness; `TaskCenterTests` (Desktop), `TaskCenterXamlTests` (Integration), both new; two
  `DownloadsViewModelTests` fakes became internal and count retries
- **Tests:** before: run 47113149516 (17 new cases fail; the no-Pause case passes). Top-bar check first: run 47115878974
  (screenshot step fails). After: run 47116874258, all green: Core 207, Desktop 256, Integration 741, self-check exit 0;
  `task-center.png` read before and after the top-bar fix
- **Not verified:** the drawer with real downloads (the harness's queue is empty, so the screenshot shows empty tabs;
  the tests cover grouping, cancel and retry); mouse and keyboard on a real desktop. No notifications tab yet: the
  blueprint's done-when for U11 doesn't require it
- **Next required action:** none
- **Owner approval:** given: #98 merged on 2026-12-03

## Obsidian Glass V2 — U07 Nexus and Downloads

- **Agent and branch:** Codex, `ui/u07-nexus-downloads` from `dc7cd44`, [PR #105](https://github.com/Agent690/ObsidianMM/pull/105). U02 and U11 are merged.
- **Changed:** Nexus account and download cards, their view models, shared Task Center presentation, the queue’s retry-eligibility query, and fixtures and tests.
- **Result:** Nexus labels a saved personal testing key separately from the last checked account and offers manual browser downloads. The Downloads page shows progress and recorded issues, and offers Retry only when the queue has a usable link. Downloads and Task Center share status mapping and existing commands.
- **Status:** Windows CI and the fixture screenshot review passed on `77488a6`. HOLD for owner review. See [TEST_MATRIX.md](TEST_MATRIX.md#u07-nexus-and-downloads). Public Nexus registration and OAuth remain pending.
- **Merged:** [PR #105](https://github.com/Agent690/ObsidianMM/pull/105) as `947d092` on 2026-12-03; the HOLD above is cleared.

## Earlier: Obsidian Glass V2: U02 shell frame (2026-12-03)

- **Agent:** Claude Code
- **Phase:** Obsidian Glass V2, ticket U02; the owner said "start" on 2026-12-03
- **Branch:** `ui/u02-shell`, built on `ui/u01-controls` (#96); PR #97, merged as f1991f6
- **Completed:** sidebar logo (the placeholder icon until the logo is approved, MISS-004) beside the wordmark; below
  1100 units of room (after the interface size) the sidebar shows icons only (72 wide; page names stay as tooltips);
  labelled "Game" and "Profile" drop-downs in the top bar. The Profile one runs the same switch as the Profiles page
  (a plan on My Mods first), can't choose the active profile, waits while a change is being applied, and opens the
  Profiles page from "Add or manage profiles"; opening one drop-down closes the other, and Escape or a click outside
  closes them. A status bar shows Ready or "Applying a change…", game, profile, installed and enabled mods, running
  tasks, active downloads and the verification status, all bound to `ShellViewModel`; nothing is a sample
- **Changed files:** `ShellViewModel.cs`, `MainWindow.xaml`, `MainWindow.xaml.cs`, `Themes/Controls.xaml` (nav tooltip),
  the screenshot harness; `ShellFrameTests` (Desktop), `ShellFrameXamlTests` (Integration), both new; two test fakes in
  `ProfilesViewModelTests` became internal
- **Tests:** before: run 47106203911 (the new test file did not compile: a missing `using`), then 47107343995 (all 25 new
  cases fail). After: run 47108640492, all green: Core 207, Desktop 249, Integration 730, self-check exit 0;
  `overview-1-game.png`, `cyan-overview-1000x700-narrow.png` and `shell-profile-switcher.png` read
- **Not verified:** the drop-downs and the collapsing sidebar by mouse and keyboard on a real desktop. In the two
  Overview screenshots the Game chip shows "Black Myth: \" cut off right after the harness switches back from Stellar
  Blade, while `shell-profile-switcher.png` shows the full name; this looks like the harness's stale layout, not the app,
  but it is not verified. The Tasks count stays "No tasks running" until the Task Center (U11) fills the task list
- **Next required action:** none
- **Owner approval:** given: #97 merged on 2026-12-03

## Obsidian Glass V2 — U10 Settings

- **Agent and branch:** Codex, `ui/u10-settings` from `5b4c6bd`, [PR #106](https://github.com/Agent690/ObsidianMM/pull/106). U02 is merged.
- **Changed:** Settings view and navigation, appearance preferences and JSON storage, the screenshot harness, and focused XAML, appearance and persistence tests.
- **Result:** Appearance and Security & Safety are separate sections. Simple, Advanced and Expert change appearance detail. Existing files default to Expert to preserve visible controls. Required protections are explained with read-only badges.
- **Status:** Windows CI and the Settings screenshot review passed on `341f492`. HOLD for owner review. See [TEST_MATRIX.md](TEST_MATRIX.md#u10-settings). U08 and U09 still depend on U05 Safety UX.
- **Merged:** [PR #106](https://github.com/Agent690/ObsidianMM/pull/106) as `9ed7bb8` on 2026-12-03; the HOLD above is cleared.

## Earlier: Obsidian Glass V2: U00 baseline and U01 control library (2026-12-03)

- **Agent:** Claude Code
- **Phase:** Obsidian Glass V2 (the UI/UX blueprint), tickets U00 and U01; the owner said "start" on 2026-12-03
- **Branch:** `ui/u01-controls` from `main` at ef3af83 (main merged in after #95); PR #96, merged as 9ff08fa. The blueprint names
  `ui/` branches; CLAUDE.md still names `stabilization/sNN-...` for phases (owner decision in the blueprint)
- **Completed (U01):** in `Themes/Controls.xaml` and `Controls/`: PrimaryButton (AccentButton under its V2 name) on the
  new `PrimaryActionBrush` (the accent in every theme, so nothing changes on screen), DangerButton, IconButton,
  SplitButton, a themed CheckBox, RequiredBadge, SegmentedControl, StatusPill, ProgressBar (indeterminate = still stripes,
  no animation), Banner (what happened, what it means, what to do); InputTextBox and InputPasswordBox gain hover, focus,
  disabled and error states. Uninstall, Uninstall selected and Delete (Profiles, Backups) use DangerButton; the top
  bar's right-panel button uses IconButton. No service or ViewModel behaviour changed
- **Completed (U00):** the harness renders every page in all 7 themes at 100 % and in Obsidian Cyan at 150 % into
  `ui-screenshots/baseline` (80 PNGs, kept as the CI artifact of the run; not committed, not in the log) and fails if any
  is missing. The control gallery (`Harness/ControlGallery.xaml`) is drawn in all 7 themes and at 150 % (`gallery-*.png`,
  in the log). The CI screenshot step may take 7 minutes instead of 2; it took 38 s
- **Baseline run:** 47104342610 on c187dc9 (artifact `ui-screenshots`, kept 90 days by GitHub's default)
- **Tests:** see TEST_MATRIX.md, "Obsidian Glass V2: U00 + U01". After: run 47104342610, all green: Core 207, Desktop 242,
  Integration 712, self-check exit 0
- **Not verified:** hover, pressed and keyboard-focus states on screen (a still picture can't show them; the tests check
  their triggers); the SplitButton menu opening by mouse or Alt+Down on a real desktop; 8 themes (only 7 exist until the
  owner chooses the eighth); the baseline PNGs themselves (artifacts can't be downloaded from this workspace; the log lists
  all 80 with their sizes)
- **Next required action:** none
- **Owner approval:** given: #96 merged on 2026-12-03

## Earlier: undefined resource names (2026-12-03)

- **Agent:** Claude Code
- **Branch:** `fix/danger-brush` from `main` at 16ce19c; PR #95, merged as 5b8906b
- **Completed:** BUG-024. Diagnostics used `DangerBrush` and `BorderBrush`, which no theme defines, so blocking Mod
  Doctor findings were not red and the finding cards and log had no border. They now use `ErrorBrush` and
  `BorderSubtleBrush`. `ResourceKeyTests` checks every `{DynamicResource}` in every theme from now on
- **Tests:** before: run 47095095003 (fails in all 7 themes). After: run 47096233562, all green: Core 207, Desktop 235,
  Integration 671, self-check exit 0
- **Not verified:** a blocking finding on screen (no fixture produces one; the test covers the colour)
- **Note:** the Obsidian Glass V2 blueprint names this colour `DangerBrush`; the code uses `ErrorBrush`. One name should be
  chosen before U01
- **Owner approval:** given: #95 merged on 2026-12-03

## Security follow-up — save recovery lifecycle (2026-12-03)

- **Branch:** `fix/save-recovery-lifecycle`, based on `f1991f6`.
- **Changed:** `SaveBackupService.cs`, `SaveSnapshots.cs`, the Backups view and view model, and their regression tests.
- **Result:** A file lease in the state folder serializes save operations across updated instances. Unresolved recovery blocks unrelated restores and protects its source and pre-restore snapshots. An explicitly approved return to the verified pre-restore snapshot remains available when it covers the affected saves. Backups requires confirmation before deleting a snapshot.
- **Limits:** Earlier app builds do not take this lease. A damaged record or an incomplete pre-restore snapshot requires review. Real Windows and game smoke tests remain open.
- **Status:** [PR #99](https://github.com/Agent690/ObsidianMM/pull/99) passed [Windows CI](https://github.com/Agent690/ObsidianMM/actions/runs/47119529265) at `08043fa` with 1,193 tests. See [TEST_MATRIX.md](TEST_MATRIX.md#save-recovery-lifecycle). Stable release remains HOLD.

## Earlier: UI audit and sidebar spacing (2026-12-03)

- **Agent:** Claude Code
- **Phase:** not a stabilization phase; the owner asked for a UI audit with text-size fixes
- **Branches:** `fix/ui-audit` (PR #91, merged as ae4cb28) and `fix/sidebar-spacing` (PR #94, merged as ef3af83)
- **Completed:** text sizes raised (captions 14, body and window text 15, section titles 15, page titles 26; no text
  below 14); the sidebar list no longer virtualizes; the mod details card holds its file list; dark drop-down lists;
  the Diagnostics log wraps; a long game name in the top bar ends in "…". #94: sidebar items keep their height after
  compact spacing is turned off (BUG-018), with a harness check on every screenshot. BUG-018 to BUG-023
- **Tests:** see TEST_MATRIX.md, "UI audit". After #94: run 47092961131, all green: Core 207, Desktop 228,
  Integration 671, self-check exit 0
- **Not verified:** turning compact spacing on and off by hand on a real Windows desktop; BUG-023 (empty space in the
  Check and launch card) is open
- **Owner action:** delete the temporary branch `ci/ui-audit-tests-first`
- **Owner approval:** given: #94 merged on 2026-12-03

## Earlier: appearance storage failures (2026-12-03)

- **Agent:** Codex
- **Branch:** `fix/appearance-storage-failures` from `main` at `14813c9`.
- **Changed:** `AppearanceViewModel.cs`, `PerGameThemeTests.cs`, the changelog and stabilization records.
- **Result:** A failed game-theme read keeps the saved override and shows the shared theme. Apply skips unchanged settings. If the shared settings save and the game theme fails, the status reports both outcomes. Retry and Cancel use the saved state.
- **Evidence:** [Windows CI 47086879052](https://github.com/Agent690/ObsidianMM/actions/runs/47086879052) on `7f59f10` passed all 1,098 tests, startup self-check and packaging. See [TEST_MATRIX.md](TEST_MATRIX.md#appearance-storage-failures) for the local commands and injected failure cases.
- **Release:** HOLD pending signing, Windows 10/11 desktop checks and real-game evidence.

## Earlier: theme per game (2026-12-03)

- **Agent:** Claude Code
- **Phase:** not a stabilization phase; optional UI work from "What is left" (DESIGN_SYSTEM.md: "optional per-game
  preference"), MISS-017
- **Branch:** `feature/per-game-theme` from `main` at 0640e84
- **Pull request:** #90, merged as `14813c9`.
- **Completed:** Settings → Appearance shows "Use this theme only for <game>" while a game is in use. Apply keeps the
  selected theme for that game alone; other games keep the shared theme; size, spacing, glow and reduced effects stay
  shared. Turning it off previews the shared theme, and Apply forgets the game's theme. Switching game shows that game's
  theme or the shared one; an unapplied preview is discarded and the page says so; an unknown saved theme falls back to
  the shared one. Kept in the Settings table (`SqliteGameThemeStore`, key `appearance.game_theme.<game id>`). Apply now
  also reports database errors. Appearance only
- **Changed files:** `Core/Appearance/GameThemes.cs` (new), `SqliteGameThemeStore.cs` (new), `SettingKeys.cs`,
  `GameServices.cs`, `AppearanceViewModel.cs`, `ShellViewModel.cs`, `SettingsView.xaml`, the screenshot harness;
  `PerGameThemeTests` (Desktop), `SqliteGameThemeStoreTests`, `PerGameThemeXamlTests` (Integration), all new
- **Tests:** before: run 47081539264 (10 of 13 new cases fail; 3 pass against the placeholders). After: run
  47082681262, all green: Core 207, Desktop 224, Integration 663, self-check exit 0;
  `settings-game-theme-stellar-blade.png` read, and the harness checks that Wukong shows the shared theme afterwards
- **Not verified:** a real restart on Windows (covered by a new store on the same database in the Integration test)
- **Owner approval:** #90 merged on 2026-12-03.

## Earlier: quick game switch (2026-12-03)

- **Agent:** Claude Code
- **Phase:** not a stabilization phase; optional UI work from "What is left" (DESIGN_SYSTEM.md: quick game switch), MISS-016
- **Branch:** `feature/quick-game-switch` from `main` at af28fb9
- **Pull request:** #89, merged as 0640e84
- **Completed:** the game chip in the top bar opens a panel listing every added game with its status and folder; the
  game in use says "In use". Choosing another game does what **Use this game** on the Games page does and closes the
  panel; a click outside or Escape closes it without a change; "Add or manage games" opens the Games page. Ctrl+K
  offers "Switch to <game>" for each other game that can be chosen (the palette now takes commands that are built
  each time it filters). A missing game or the one in use can't be chosen, and switching waits while My Mods is
  applying a change. Display and choice of game only; no game files are touched
- **Changed files:** `ShellViewModel.cs`, `CommandPaletteViewModel.cs`, `MainWindow.xaml`, `MainWindow.xaml.cs`, the
  screenshot harness; `QuickGameSwitchTests` (Desktop), `QuickGameSwitchXamlTests` (Integration), both new
- **Tests:** before: run 47074138273 (all 10 new cases fail). After: run 47076429139, all green: Core 207, Desktop 217,
  Integration 657, self-check exit 0; `game-switcher-open.png` and `stellar-blade-1-two-games.png` read (Stellar
  Blade is now chosen through the switcher in the harness)
- **Not verified:** mouse and keyboard use of the panel on a real Windows desktop (the harness runs the commands)
- **Next required action:** none
- **Owner approval:** given: #89 merged on 2026-12-03

## Earlier: compact or comfortable spacing (2026-12-03)

- **Agent:** Claude Code
- **Phase:** not a stabilization phase; optional UI work from "What is left" (DESIGN_SYSTEM.md: density), MISS-015
- **Branch:** `feature/density` from `main` at 8153d13
- **Pull request:** #88, merged as af28fb9
- **Completed:** Settings → Appearance → Size has a "Compact spacing" check box. It previews live, Apply keeps it and
  Cancel restores it, like the other appearance settings; it is saved in `appearance.json` as `"compact"`, and files
  without it stay comfortable. `ThemeService` sets `PanelPadding`, `ButtonPadding`, `NavItemPadding`, `RowPadding` and
  `RowMargin`; comfortable keeps the earlier values, compact is tighter. Glass panels, buttons, sidebar items and the
  My Mods and Downloads rows use them. Text size is unchanged; the Size slider still scales everything
- **Changed files:** `AppearanceSettings` (Core), `JsonAppearanceSettingsStore.cs`, `ThemeService.cs`,
  `AppearanceViewModel.cs`, `Controls.xaml`, `MyModsView.xaml`, `DownloadsView.xaml`, `SettingsView.xaml`, the
  screenshot harness; `ThemeTests`, `JsonAppearanceSettingsStoreTests`, `AppearanceViewModelTests`, `ThemeServiceTests`,
  `DensityXamlTests` (new)
- **Tests:** before: run 47069668143 (Desktop 3 and Integration 7 new cases fail; the Core default test passes against
  the new record parameter). After: run 47070907855, all green: Core 207, Desktop 212, Integration 652, self-check
  exit 0; `cyan-settings-compact.png` read next to `cyan-settings-size-default.png` (sidebar, panels and buttons closer
  together, text the same size)
- **Not verified:** compact spacing on a real Windows display at every Size setting (only 115 % was captured)
- **Next required action:** none
- **Owner approval:** given: #88 merged on 2026-12-03

## Earlier: My Mods remembers filter and sort (2026-12-03)

- **Agent:** Claude Code
- **Phase:** not a stabilization phase; optional UI work from "What is left" (DESIGN_SYSTEM.md: saved filters), MISS-014
- **Branch:** `feature/mymods-view-memory` from `main` at 1b8d5d6
- **Pull request:** #86, merged as 8153d13
- **Completed:** each game's filter and sort are saved when chosen and restored the next time that game is shown,
  also after a restart (`SqliteModListViewStore`, Settings key `mymods.view.<installation id>`). A saved name that
  isn't today's filter or sort is ignored (All, Load order). Sort is now per game, like the filter. Display only
- **Changed files:** `Core/Installation/ModListView.cs` (new), `SqliteModListViewStore.cs` (new), `SettingKeys.cs`,
  `GameServices.cs`, `MyModsViewModel.cs`, `InstalledModsViewModel.cs`; `MyModsViewMemoryTests`,
  `SqliteModListViewStoreTests` (new)
- **Tests:** before: run 47065364827 (5 new cases fail; the fallback theory passes against the placeholder). After: run 47066405614, all
  green: Core 206, Desktop 209, Integration 641, self-check exit 0
- **Not verified:** a real restart on Windows (covered by a new store on the same database in the Integration test)
- **Next required action:** none
- **Owner approval:** given: #86 merged on 2026-12-03

## Earlier: My Mods sorting (2026-12-03)

- **Agent:** Claude Code
- **Phase:** not a stabilization phase; optional UI work from "What is left" (DESIGN_SYSTEM.md: sorting), MISS-013
- **Branch:** `feature/mymods-sorting` from `main` at 8438c6a
- **Pull request:** #85, merged as 1b8d5d6
- **Completed:** sort chips under the filter chips (Load order by default, Name, Enabled first, and Updates first when a
  mod has an update), with the search and the filter. Display only: the installed list the load order comes from is
  never reordered, and a note says so while another order is chosen. Kept for every game while ObsidianMM runs
- **Changed files:** `InstalledModSort.cs` (new), `InstalledModsViewModel.cs`, `MyModsView.xaml`, the screenshot
  harness; `MyModsSortTests` (new)
- **Tests:** before: run 47061098554 (5 new cases fail; the Updates-first case passes against the placeholder). After:
  run 47062076762, all green: Core 206, Desktop 203, Integration 639, self-check exit 0; `mymods-15-sort-name.png` read
- **Not verified:** a real game
- **Next required action:** none
- **Owner approval:** given: #85 merged on 2026-12-03

## Earlier: records reordered, R06 (2026-12-03)

- **Agent:** Claude Code
- **Phase:** repository organization R06 (the [R00 report](https://claude.ai/artifact/3XUyPo5VNHJzbp8k3oDsXL),
  section 6); documents only
- **Branch:** `docs/r06-records` from `main` at c1009ec; #84, merged as 8438c6a
- **State of `main`:** c1009ec. #78 (Overview), #79 (My Mods details), #80/#81 (filters), #82 (R01) and #83 (archive
  worker wording) are merged. No pull request is open
- **Completed:** HANDOVER, BUG_TRACKER and TEST_MATRIX are in date order, newest first, with one current entry here.
  The CQA-04 entries that four parallel PRs and the #76 revert had scattered are gathered (BUG_TRACKER and
  TEST_MATRIX: one CQA-04 section each), CQA-05 sits beside them, the Missing table is in ID order, and the phase log
  has CQA-03 to CQA-05 rows. No entry was deleted; only headings, order and statuses changed
- **IDs in use:** BUG-013, RISK-013, MISS-012, MAINT-002; RISK-011 was never assigned
- **Next required action:** owner items in "What is left"
- **Owner approval:** given: #84 merged on 2026-12-03

## Where things stand (save-restore approval and rollback finalization, 2026-12-03)

- **Agent:** Codex
- **Phase:** Owner-requested safety follow-up. S11 remains open.
- **Branch:** `fix/save-restore-and-rollback-safety`
- **Starting commit:** main at 1b8d5d6
- **Latest implementation commit:** 2f97f0a
- **Pull request:** [#87](https://github.com/Agent690/ObsidianMM/pull/87), ready for review
- **Completed:** Save restore checks the approved paths and hashes before making changes. Recovery can finish an already-recorded rollback without writing game files.
- **Changed files:** `SaveSnapshots.cs`, `SaveBackupService.cs`, `BackupsViewModel.cs`, `DeploymentJournal.cs`, `DeploymentCoordinator.cs`, and the save and recovery tests.
- **Confirmed defects:** BUG-014 and BUG-015. Four test-first fixture cases failed. [Before 47066953665](https://github.com/Agent690/ObsidianMM/actions/runs/47066953665)
- **Tests:** All Windows CI jobs passed (Core 206, Desktop 203, Integration 643). Locked restore, Release cross-build (zero warnings and errors), Core 206, Integration 643 and formatting passed on Linux. Desktop and Windows-specific assertions ran in CI. [After 47067281492](https://github.com/Agent690/ObsidianMM/actions/runs/47067281492)
- **Remaining problems:** Real-game and consumer Windows verification remain open.
- **Security risks:** None introduced by these changes.
- **Next required action:** Owner review. PASS for PR verification. HOLD for merge and release.
- **Owner approval:** Waiting

## Earlier: archive worker wording (2026-12-03)

- **Agent:** Claude Code
- **Phase:** none; documents only. The open item of NEXT_PHASE_ROADMAP.md step 2 (#69, reverted in #70)
- **Branch:** `docs/archive-worker-wording` from `main` at e473d5d; #83, merged as c1009ec
- **Completed:** SECURITY_AUDIT.md §10, THREAT_MODEL.md (restricted parser worker row) and README.md (known
  limitations) now say that archive parsing runs in a separate worker process with the same user rights, which the app
  can stop, and that it is not a sandbox. The worker is used in both production start paths (`App.xaml.cs`,
  `UseArchiveWorker = true` at lines 95 and 136)
- **Requested by:** the owner's unfinished-work report of 2026-12-03 ("Correct the documentation so it accurately
  describes the implementation and its residual risks")
- **Tests:** documents only; the CI documentation-link check covers the links
- **Next required action:** none
- **Owner approval:** given: #83 merged as c1009ec on 2026-12-03

## Earlier: My Mods details pane and right-click menu, #79 updated to main (2026-12-03)

- **Agent:** Claude Code
- **Phase:** not a stabilization phase; second item of the owner-requested incomplete-UI work (MISS-011)
- **Branch:** `feature/mymods-details`, first from `main` at d9ddf9a; `main` at 2ef696c (with #78) merged in (no rebase,
  no force-push)
- **Pull request:** #79, merged as e473d5d
- **Completed:** each installed mod has a "Details" link and a right-click menu with Details and the row's own actions
  (each still shows its plan first); the read-only details pane shows version, status, archive, SHA-256, update and
  compatibility notes, and the files the mod put in the game folder (up to 200, then "…and N more")
- **Merge with `main`:** conflicts in `Controls.xaml` (the menu styles and `main`'s `FilterChip` both sat before
  `LinkButton`), the screenshot harness (details and filter screenshots both kept, details first) and the four
  records. `Controls.xaml` is `main`'s file with the two menu styles added. `MyModsView.xaml` and
  `InstalledModsViewModel.cs` merged on their own and keep both the filters (#80) and the details pane
- **Changed files:** `IModLifecycle.ListFiles` (default: none) and `ModLifecycleService`, `InstalledModsViewModel`,
  `InstalledModRow`, `MyModsView.xaml`, `Controls.xaml` (menu styles), the screenshot harness; `MyModsDetailsTests`,
  `MyModsViewTests` (new), `LifecycleFlowTests.FakeLifecycle.ListFiles`; HANDOVER, BUG_TRACKER, TEST_MATRIX, CHANGELOG
- **Tests:** before: run 46962817985 (11 new cases fail). After the merge with `main` (5382d75): run 47055570136,
  all green: Core 206, Desktop 197, Integration 639, self-check exit 0
- **Not verified:** the right-click menu's look (WPF screenshots don't capture popups); a real game
- **Next required action:** none
- **Owner approval:** given: #79 merged on 2026-12-03

## Earlier: Overview page, #78 updated to main (2026-12-03)

- **Agent:** Claude Code
- **Phase:** not a stabilization phase; first item of the owner-requested incomplete-UI work (MISS-010)
- **Branch:** `feature/overview-page`, first from `main` at 4853f4b; `main` at c824316 merged in (no rebase, no
  force-push)
- **Pull request:** #78, merged as 2ef696c
- **Completed:** the Overview page shows the active game and whether it is verified (installs are a dry run until
  then), a summary of installed mods, updates, the newest save snapshot and Mod Doctor, "Check and launch" with "back
  up saves first" (the Diagnostics page's own commands), and the next steps, each opening the page that does it. The
  right panel's Quick actions list the same steps instead of "None yet", and the top bar shows the game's status
  instead of "Game status unknown"
- **Merge with `main`:** conflicts only in `MainWindow.xaml` (#74 wrapped the window in a scaling host and indented
  it) and the four records. `MainWindow.xaml` is `main`'s, with the two Overview changes applied again (the view's
  resource dictionary and the Quick actions panel). The records are `main`'s plus this work's entries
- **Changed files:** `OverviewViewModel.cs` (new), `Views/OverviewView.xaml` (new), `ShellViewModel.cs`,
  `DiagnosticsViewModel.cs` (`HasReport`), `PageCatalog.cs` (summary), `MainWindow.xaml`, the screenshot harness;
  `OverviewViewModelTests` (new), one assertion in `AppearanceViewModelTests`; HANDOVER, BUG_TRACKER, TEST_MATRIX,
  CHANGELOG
- **Tests:** before: run 46946307807 (7 new cases fail). After the merge with `main` (be23430): runs 46977705773
  (pull request) and 46977692669 (branch), all green: Core 206, Desktop 192, Integration 631, self-check exit 0
- **Records reconciled here:** #74, #75, #80/#81 and the CQA-03/CQA-04 entries now say merged; the CQA-04 review
  outcome lost with #76 is summarised again in BUG_TRACKER.md
- **Not verified:** a real game and a real launch from the page; a physical monitor
- **Next required action:** none (#79 updated next)
- **Owner approval:** given: #78 merged on 2026-12-03

## Earlier: My Mods filter chips (2026-12-03)

- **Agent:** Claude Code
- **Phase:** not a stabilization phase; third item of the owner-requested incomplete-UI work (after #78 and #79)
- **Branch:** `feature/mymods-filters` from `main` at f6e267d
- **Pull request:** #80, merged as 45b2467 before its last two commits; those (the filter screenshot and this
  evidence) follow in #81
- **Completed:** filter chips above the installed list (All, Enabled, Disabled, and Updates or Pinned when a mod has
  one), with counts, combined with the search; bulk actions still use only the shown, selected mods; each game keeps
  its filter while ObsidianMM runs, not between runs (MISS-012)
- **Changed files:** `InstalledModFilter.cs` (new), `InstalledModsViewModel.cs`, `MyModsView.xaml`, `Controls.xaml`
  (`FilterChip`), the screenshot harness; `MyModsFilterTests` (new)
- **Tests:** run 46967340171 before (5 new cases fail), run 46970470795 after; `mymods-14-filter-disabled.png` read
- **Not verified:** a real game
- **Next required action:** none (#81 merged as 955eaa3)
- **Owner approval:** given: #80 and #81 merged on 2026-12-03

## Earlier: readability: larger interface, solid panels, thinner glow (2026-12-02)

- **Agent:** Claude Code
- **Phase:** not a stabilization phase; the owner asked for larger text and UI and less blur
- **Branch:** `fix/ui-readability-scale` from `main` at 4853f4b (after #71 was reverted in #73)
- **Pull request:** #74, merged as f6e267d
- **Completed:** Settings → Appearance → Size (100–150 %, default 115 %) scales the whole window; text uses Ideal
  formatting when scaled; panels and the palette backdrop are solid; the glow is a thin halo; no text below 13 and
  disabled controls at 60 %; the top bar's chips give way to the search box in narrow windows (D-023, MISS-009)
- **Changed files:** `AppearanceSettings.cs`, `JsonAppearanceSettingsStore.cs`, `ThemeService.cs`,
  `AppearanceViewModel.cs`, `ShellViewModel.cs`, `MainWindow.xaml`, `Controls.xaml`, `SettingsView.xaml`, three other
  views (font floor), the screenshot harness; tests in Core, Desktop and Integration (`ReadabilityTests`); DECISIONS,
  DESIGN_SYSTEM, CHANGELOG, this ledger, BUG_TRACKER, TEST_MATRIX
- **Tests:** run 46932506019 before (30 new cases fail), run 46933395642 after (**1009 pass**: Core 206, Desktop 178,
  Integration 625; all three jobs green). Screenshots read from run 46933395642
- **Not verified:** how text looks on a real monitor at Windows display scaling above 100 %; only CI screenshots
- **Next required action:** none; a physical-monitor check is still not verified
- **Owner approval:** given: #74 merged on 2026-12-02

## Earlier: CQA-05 archive worker follow-up (2026-12-02)

- **Agent:** Codex
- **Phase:** CQA-05 Part B
- **Branch:** `stabilization/cqa-05-worker-notes`
- **Starting commit:** main at 9e34319
- **Latest implementation commit:** 34c5f6c
- **Pull request:** [#75](https://github.com/Agent690/ObsidianMM/pull/75), merged as d9ddf9a
- **Completed:** Use a Windows session-local mutex and a filesystem lease that protects active extraction across sessions. Return a staging-preserving refusal when the lock is unavailable, carry that state through the worker response, and explain when startup cleanup retries.
- **Changed files:** `ArchiveStager.cs`, `ArchiveWorker.cs`, `ArchiveCheckViewModel.cs`, their Integration and Desktop tests, and the stabilization evidence.
- **Confirmed defects:** BUG-013. The test-first Windows run reproduced lock and wording failures. [Run 46939238293](https://github.com/Agent690/ObsidianMM/actions/runs/46939238293)
- **Tests:** Windows build and test, Developer tools and Release candidate passed after the fix (Core 199, Desktop 165, Integration 599). Locked restore, format and Release cross-build passed on Linux with zero build warnings or errors. Core reported 199 passes and Integration reported 599. The Windows-only lease assertions and Desktop tests were not run locally. [Run 46940096005](https://github.com/Agent690/ObsidianMM/actions/runs/46940096005)
- **Remaining problems:** B3 keeps the timeout refusal when shutdown fails following cancellation. That message reports that the worker may still be active. Ordinary cancellation remains unchanged.
- **Security risks:** RISK-013. The Windows fixture models a held file lock without requiring a second interactive session. Cross-session interoperability with older builds that use only the global mutex remains unverified.
- **Next required action:** none
- **Owner approval:** given: #75 merged on 2026-12-02

## BUG-036 NuGet scan errors

- Branch `ci/bug-036-vulnerability-exit-code` from `167bb42`. Only the shared release workflow and records changed.
- The [test-first Windows run](https://github.com/Agent690/ObsidianMM/actions/runs/47417230828) logged no known vulnerable packages after the simulated scanner exit 17. The regression assertion then failed the step.
- The workflow now checks the native exit code and requires a parseable version 1 report with checked projects. High and Critical advisories remain blocking. Lower severities are reported.
- Status: Normal [Windows CI 47418014926](https://github.com/Agent690/ObsidianMM/actions/runs/47418014926) passed. HOLD for owner review. See [TEST_MATRIX.md](TEST_MATRIX.md#bug-036-nuget-scan-errors).

## Earlier: CQA-04, Pin GitHub Actions and isolate release draft caches (2026-12-02)

- **Agent:** Codex
- **Phase:** NEXT_PHASE_ROADMAP.md step 2
- **Branch:** `chore/cqa-04-pin-actions`
- **Starting commit:** main at acd4888
- **Latest implementation commit:** f6a4443
- **Pull request:** #68, merged as 72af521
- **Completed:** Pins all 11 action references to the commits behind their official tags. The manual draft disables setup-dotnet caching. CI retains it.
- **Changed files:** .github/workflows/ci.yml, release-build.yml and release-draft.yml, HANDOVER.md, BUG_TRACKER.md and TEST_MATRIX.md
- **Confirmed defects:** None. RISK-012 was identified by workflow inspection.
- **Tests:** [Before 46894255904](https://github.com/Agent690/ObsidianMM/actions/runs/46894255904) and [after 46911455678](https://github.com/Agent690/ObsidianMM/actions/runs/46911455678). Core 199, Desktop 161, Integration 593 passed after. Linux runtime checks used the identical application sources on PR #69. Workflow lint passed on this branch. Linux SDK 10.0.100 Release build passed. Core 199 and Integration 593 reported as passed. Desktop and Windows-only integration assertions are not verified locally.
- **Remaining problems:** The owner-only Draft release run is not verified. It was not dispatched.
- **Security risks:** Draft execution with caching disabled still requires the owner to exercise the manual workflow.
- **Next required action:** none. Claude Code reviewed #66, #67 and #68 on 2026-12-02 at 9feeb6c: no defect found (recorded in #72, which #76 reverted; summary in BUG_TRACKER.md, CQA-04)
- **Owner approval:** given: merged on 2026-12-02

## Earlier: CQA-04, Bound archive worker shutdown (2026-12-02)

- **Agent:** Codex
- **Phase:** NEXT_PHASE_ROADMAP.md step 2
- **Branch:** `stabilization/cqa-04-worker-wait`
- **Starting commit:** main at acd4888
- **Latest implementation commit:** d8e28bc
- **Pull request:** #67, merged as 34822b7
- **Completed:** Waits up to 10 seconds after attempting to stop the worker, enough to give ordinary process shutdown time while bounding the extra wait. Logs and reports preserved staging. Cleanup skips it while extraction holds the staging lock.
- **Changed files:** ArchiveWorker.cs, ArchiveStager.cs, ArchiveModels.cs, ArchiveCheckViewModel.cs, StorageServices.cs and archive worker and staging tests, HANDOVER.md, BUG_TRACKER.md and TEST_MATRIX.md
- **Confirmed defects:** BUG-011. The shutdown watchdog expired in the test-first Windows run ([run 46911284759](https://github.com/Agent690/ObsidianMM/actions/runs/46911284759)).
- **Tests:** [Before 46911284759](https://github.com/Agent690/ObsidianMM/actions/runs/46911284759) and [after 46912676640](https://github.com/Agent690/ObsidianMM/actions/runs/46912676640). Core 199, Desktop 162, Integration 595 passed after. Linux SDK 10.0.100 Release build passed. Core 199 and Integration 595 reported as passed. Desktop and Windows-only integration assertions are not verified locally.
- **Remaining problems:** No testing on a real game or consumer Windows.
- **Security risks:** The worker still has the same user rights as the app. Sandboxing remains in the post-V1 backlog.
- **Next required action:** none. Claude Code reviewed #66, #67 and #68 on 2026-12-02 at 9feeb6c: no defect found (recorded in #72, which #76 reverted; summary in BUG_TRACKER.md, CQA-04)
- **Owner approval:** given: merged on 2026-12-02

## Earlier: CQA-04, Handle database errors during recovery retries (2026-12-02)

- **Agent:** Codex
- **Phase:** NEXT_PHASE_ROADMAP.md step 2
- **Branch:** `stabilization/cqa-04-retry-errors`
- **Starting commit:** main at acd4888
- **Latest implementation commit:** 3b3ea17
- **Pull request:** #66, merged as 2fb41ee
- **Completed:** Reports the database error in Diagnostics, keeps the backups, clears the busy state and logs the exception locally.
- **Changed files:** DiagnosticsViewModel.cs and DiagnosticsPagesTests.cs, HANDOVER.md, BUG_TRACKER.md and TEST_MATRIX.md
- **Confirmed defects:** BUG-012. Both database exceptions escaped in the test-first Windows run ([run 46911280750](https://github.com/Agent690/ObsidianMM/actions/runs/46911280750)).
- **Tests:** [Before 46911280750](https://github.com/Agent690/ObsidianMM/actions/runs/46911280750) and [after 46912680331](https://github.com/Agent690/ObsidianMM/actions/runs/46912680331). Core 199, Desktop 163, Integration 593 passed after. Linux SDK 10.0.100 Release build passed. Core 199 and Integration 593 reported as passed. Desktop and Windows-only integration assertions are not verified locally.
- **Remaining problems:** No testing on a real game or consumer Windows.
- **Security risks:** None new.
- **Next required action:** none. Claude Code reviewed #66, #67 and #68 on 2026-12-02 at 9feeb6c: no defect found (recorded in #72, which #76 reverted; summary in BUG_TRACKER.md, CQA-04)
- **Owner approval:** given: merged on 2026-12-02

## Earlier: CQA-03, temporary files journaled first (2026-12-02)

- **Agent:** Claude Code
- **Phase:** NEXT_PHASE_ROADMAP.md step 2, the Claude Code item
- **Branch:** `stabilization/cqa-03-journal-temp`
- **Starting commit:** `main` at bcd2487
- **Latest commit:** 439d487 (merged as 70f02ed; `main` run 46890022195 green). These evidence lines followed in #65
- **Pull request:** #64, merged
- **Completed:** `WriteTemporary` and recovery's `RestoreBackup` journal a temporary file's name before writing it; recovery
  removes a named, plain, never-completed temporary file and leaves unnamed ones alone (D-022)
- **Changed files:** `Deployment/DeploymentCoordinator.cs`, `DeploymentJournal.cs`, `FaultInjection.cs`;
  `CrashRecoveryTests`; DECISIONS, BUG_TRACKER, TEST_MATRIX, NEXT_PHASE_ROADMAP, CHANGELOG, this ledger
- **Confirmed defects:** BUG-010 (Low), six failing cases in run 46887664728
- **Tests:** run 46887664728 before (6 fail), run 46888759706 after (**953 pass**, all jobs green)
- **Remaining problems:** the rest of step 2 is assigned to Codex in NEXT_PHASE_ROADMAP.md (bounded wait in
  `ArchiveWorker`, `RetryRecoveryAsync` error coverage, SECURITY_AUDIT §10 wording, pinned actions)
- **Security risks:** none new. An extra journal record per step (about 0.1 KB)
- **Next required action:** Codex's step 2 tickets; owner holds in step 3
- **Owner approval:** given: #64 merged on 2026-12-02

## Earlier: CQA-02 audit repairs (2026-12-02)

- **Agent:** Claude Code (cloud workspace, no NuGet)
- **Branch:** `stabilization/cqa-02-audit-repairs` from `main` at a4465e6
- **Completed:** a code and security audit of the repository, focused on the CQA-01 changes that have only run on
  Linux; four fixes (BUG-008, BUG-009, RISK-009, RISK-010); [NEXT_PHASE_ROADMAP.md](NEXT_PHASE_ROADMAP.md), with
  work split between Codex and Claude Code
- **Changed files:** `ArchiveCheckViewModel.cs`, `ArchiveWorker.cs`, `App.xaml.cs`, `NxmLink.cs`,
  `ProfileManifest.cs`, `DpapiSecretStore.cs`, `ObsidianDatabase.cs`; tests in `MyModsViewModelTests`,
  `ProfileManifestTests`, `NexusTests`; this ledger, BUG_TRACKER, TEST_MATRIX, CHANGELOG
- **Tests:** see TEST_MATRIX.md, "CQA-02". Core 199/199 locally. Windows CI in PR #62: run 46881529414 (the new
  refusal-message test fails as intended), run 46882664777 **all green, 947 tests**
- **Release gate:** HOLD. (Corrected 2026-12-02: CI was already working again; CQA-01 passed on Windows in main run
  46868214049. CQA-02 passed on Windows in run 46882664777, PR #62.) Still on hold for the owner items in ROADMAP.md.
- **Pull request:** #62, applied from the patch with `git am` (042c48f), plus a visible message for a refused check
  and corrected documents. **Merged** at 7a591ca (96ac381); `main` run 46883782715 green. These evidence lines came
  one minute after the merge, in #63
- **Next required action:** the owner restores CI; then NEXT_PHASE_ROADMAP.md step 1
- **Owner approval:** given: #62 merged on 2026-12-02

## Earlier: CQA-01 repairs (2026-12-02)

- **Branch** `stabilization/cqa-01-repairs` from `main` at `7f0b1a4`, which includes documentation PR #58.
- **Scope** Deployment journal and filesystem safety, save restore, archive staging, Nexus download resume, NXM association,
  installer cleanup, cross-target build and the release ledger. See [BUG_TRACKER.md](BUG_TRACKER.md).
- **Release gate** HOLD. GitHub Actions run 46852994853 still failed before starting jobs. GitHub reported a failed payment or
  a spending limit. A fresh Windows build, Desktop and registry tests, self-check, and installer checks are pending.
  **Later verified:** main run 46868214049 at a4465e6 (contains CQA-01) passed build, formatting, 943 tests, the
  startup self-check, screenshots and the installer checks.
  Reference-PC performance, real games, and the other owner release decisions remain open.
- **Recovery behavior** Close the game before retrying mod recovery in Diagnostics. An interrupted save restore stops for
  review if it sees unexpected changes or predates the saved-plan format. Retain old or unverified temporary files for review.
- **PR cleanup** The earlier distribution PR #45 was closed as superseded. Its branch was kept.
- **Evidence** See [TEST_MATRIX.md](TEST_MATRIX.md) for commands and results.

## Earlier: documentation reorganization (2026-12-02)

- **Agent:** Claude Code
- **Phase:** documentation work between S09 and the owner-dependent phases; not a stabilization phase
- **Branch:** `docs/professional-organization`
- **Starting commit:** `main` at 5116e0c
- **Latest commit:** see PR #58 (the last commit before this entry was 4865eb7)
- **Pull request:** #58, merged as 7f0b1a4
- **Completed:** inventory and [completed plan](../history/DOCUMENTATION_PLAN.md); stale facts corrected; four documents moved with `git mv`;
  ten Mermaid diagrams in ARCHITECTURE.md; one table per game in GAME_COMPATIBILITY.md; the three V3.3 specs reflowed with
  their words unchanged and an implementation status; SECURITY_AUDIT sections 9 and 10; ROADMAP gates; BUG_TRACKER root
  causes; development/ guides with the handover template; user guide; SUPPORT.md
- **Changed files:** documentation only. No file under `src/`, `tests/`, `installer/`, `tools/` or `.github/` changed
- **Confirmed defects:** none new. Stale statements fixed: the zip called "portable", ARCHITECTURE before S06/S09,
  two progress ledgers, CLAUDE.md naming S01 as next
- **Tests:** local link check (a port of `tools/dev/test-doc-links.ps1`): PASS. Mermaid: 10 of 10 parse with mermaid
  11.17.2. Tables: 37 checked, all well-formed. **CI: NOT RUN**: since 2026-12-01 21:42 UTC GitHub doesn't start any job
  ("recent account payments have failed or your spending limit needs to be increased")
- **Remaining problems:** CI was blocked by billing; CODE_OF_CONDUCT.md needs a contact; PR #45 was still open at the time
- **Security risks:** none changed; residual risks are now listed in SECURITY_AUDIT section 10
- **Next required action:** the owner resolves GitHub billing and the remaining release decisions
- **Owner approval:** plan approved ("start next step", 2026-12-02); the pull request was merged

## Earlier: end of S09 without the reference-PC run (2026-12-02)

- **Branch:** `stabilization/s09-performance`, PR #55 into `main`. Merged (87b027e). PR #54 (the same branch, opened
  while #53 was still open) was merged into the S07 repairs branch at 8b999f9 only.
- **MISS-006 done.** Search across installed mods (D-021). `--measure` now writes 10,000 synthetic installed mods to its
  throwaway database: the slowest search took 57 ms on the CI runner (target < 200 ms on reference hardware).
- **BUG-007 found and fixed.** Before, opening My Mods with 10,000 mods took 101–121 s: every row was built, and the
  Frameworks page read each mod's files with its own query after every reload (about 18 s per refresh). Now one query
  reads them all, and the list is virtualized with at most 200 rows: about 1.0 s.
- **MAINT-002 done.** `ShellHarness` screenshots are one file per page; same screenshots.
- **Evidence:** final run **46746668270**: all jobs green, **934 tests pass** (TEST_MATRIX.md, "S09").
- **Not verified:** `--measure` on the owner's reference PC (the last S09 item; it needs the owner). The installed-row
  text renders very slightly differently inside the new scroll area (at most 4 of 255 levels, invisible).
- **Owner, to finish S09:** on the reference PC, unzip the release zip from run 46746668270's artifacts and run
  `ObsidianMM.exe --measure C:\full\path\measure.json` twice; send both files. It uses a throwaway data folder and touches
  no game.

## Earlier: end of S07 repairs (2026-12-02)

- **Branch:** `stabilization/s07-installer-repairs`, PR #53 into `main`. Merged (4438484).
- **RISK-008 fixed.** Tests first (run 46725982746) showed the setup was built with the runner's preinstalled Inno Setup,
  version unknown. CI now installs Inno Setup 6.7.4 from the official release, only with the pinned SHA-256 and a Valid
  Pyrsys B.V. signature; Chocolatey is no longer used (D-020).
- **RISK-007 fixed.** Tests first showed an upgrade left a file only the previous version shipped. The setup now removes
  files the previous `FILES.sha256` listed that this version doesn't ship, only inside the program folder and only if
  unchanged, plus folders that became empty. Changed files and files the user added are kept.
- **Evidence:** run **46727776356**: all jobs green, 917 tests pass, every installer check passes (TEST_MATRIX.md,
  "S07 installer repairs").
- **Not verified:** an upgrade between two real released versions (it is simulated); the setup log lines naming removed
  and kept files were not read (the log is in the run's artifact). Still open in S07: the final installer icon, after S08.

## Earlier: end of S06 (2026-12-02)

- **Branch:** `stabilization/s06-mod-lifecycle`. PR #51 was merged at 723a1d3, an intermediate commit whose build fails
  (CS8602, `main` run 46715361297). PR #52 carried the rest (the build fix, split step 4 and the documents). Merged
  (dedfbe4; `main` run 46725413960 green).
- **Partial bulk runs (BUG-006, found by the tests first).** Every stop point of a four-mod run was tested (run
  46706696659, 9 failing cases). Before the fix, the mods after a stop were not reported as not attempted, there was no
  "N of M changed" summary, cancelling did not stop the run, and the run carried on after a change it could not undo.
- **Now:** the run checks for cancellation before each change and stops after a change that needs review. The result
  reads, for example, "2 of 4 changed; 0 failed, 2 not attempted. Undo restores all 2.", and My Mods shows each mod as
  "Done", "Not changed" or "Failed". Evidence: run **46708136949**, 917 tests pass.
- **My Mods split (MAINT-001).** `MyModsViewModel` (1,991 lines in five partial files) is now a 125-line page that
  creates four parts with unchanged member names: `Check` (archive check), `Install` (install preview), `Verification`
  and `Installed` (installed mods, lifecycle and updates). They share `MyModsContext` (game in use, log, one busy flag).
  The view binds each block to its part. Done in four steps, each on its own green run (46710310567, 46713456510,
  46716117607, 46718337261), all 917 tests passing, every My Mods screenshot identical to S05 outside clock-time lines
  (TEST_MATRIX.md, "S06", says how this was compared and what was checked only by eye).
- **Not verified:** the screenshot comparison script is not in the repository, so CI does not repeat it. Nothing was run
  against a real game.

## Earlier: end of S05 (2026-12-01)

- **Branch:** `stabilization/s05-database-reliability`, PR #50. Merged.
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
  because CI runs automatically only for pull requests into `main`. Merged.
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

## What is left (2026-12-03)

1. **Owner, repository:** apply the `Protect main` ruleset and repository settings (R03, R00 report section 5); run
   the R02 branch-deletion script; decide on `fix/resolve-readability-pr-74` and
   `stabilization/s04-nexus-reliability`, each with one commit not on `main`.
2. **S08 branding:** the gold-gear logo files and confirmation of the rights to them, and the eighth theme
   (MISS-004, D-005). The S07 installer icon follows from it.
3. **S09:** the reference-PC `--measure` run (owner).
4. **Decisions:** MISS-002 (Nexus registration), MISS-003 (signing).
5. **Optional UI:** task history, notification centre and Simple/Advanced/Expert views (DESIGN_SYSTEM.md).
6. **S10–S11** follow the roadmap. S10 needs the owner's PC and real games.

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
| CQA-05 | `stabilization/cqa-05-worker-notes` (#75, merged as d9ddf9a; Codex) | BUG-013 fixed; RISK-013 open | Before: run 46939238293. After: run 46940096005 |
| CQA-04 | #66 (2fb41ee), #67 (34822b7), #68 (72af521); Codex; reviewed by Claude Code | BUG-011, BUG-012 fixed; RISK-012 hardened | After all three: `main` run 46921318235 |
| CQA-03 | `stabilization/cqa-03-journal-temp` (#64, merged as 70f02ed) | BUG-010 fixed (D-022) | Before: run 46887664728. After: run 46888759706 |
| S00 | `stabilization/s00-baseline` (#40, merged) | Docs only; audit complete | Run 46617634522 (baseline) plus the S00 branch run (see the PR) |
| S09 | `stabilization/s09-performance` (#54 merged into the S07 branch only; #55, merged) | MISS-006 done (57 ms search, 10k records, CI); BUG-007 fixed; MAINT-002 done; reference PC open | Before: run 46738279783 (8 new cases fail; open 101–121 s). After: run 46746668270 (934 pass; open 1.0 s) |
| S07 repairs | `stabilization/s07-installer-repairs` (#53, merged) | RISK-007 and RISK-008 fixed | Before: run 46725982746 (2 new checks fail). After: run 46727776356 (all green, 917 pass) |
| S06 | `stabilization/s06-mod-lifecycle` (#51, merged at 723a1d3; #52, merged) | BUG-006 fixed (partial runs explicit, cancellation, stop for review); MAINT-001 done (My Mods split in four parts) | Before: run 46706696659 (9 new cases fail). After: run 46708136949 (917 pass). Split: runs 46710310567, 46713456510, 46716117607, 46718337261 (917 pass, screenshots unchanged) |
| S05 | `stabilization/s05-database-reliability` (#50, merged) | RISK-004 fixed (integrity check, restore, retention, synchronous) | Before: run 46698152089 (4 of 5 new cases fail). After: run 46699516285 (908 pass) |
| S04 | `stabilization/s04-nexus-reliability` (#49, merged) | RISK-005 and RISK-006 fixed; sign-in design note | Before: run 46688008436 (6 new cases fail). After: run 46689520759 (903 pass) |
| S03 | `stabilization/s03-archive-security` (#48) | RISK-003 not reproducible as written; process-wide limit gap fixed; corpus in CI | Before: run 46681351490 (3 of 11 new cases fail). After: run 46682926920 (897 pass) |
| S02 | `stabilization/s02-crash-recovery` (#47, merged) | BUG-001 to BUG-005 fixed | Before: run 46659930061 (13 new cases fail). After: run 46661188296 (886 pass) |
| S01 | `stabilization/s01-deployment-safety` (#46, merged) | RISK-001 and RISK-002 fixed; hard links not reproducible | Before: run 46654832425 (3 new tests fail). After: run 46656058378 (873 pass) |
| S07 | `stabilization/s07-distribution` (#41, merged); `stabilization/s07-release-folder` | Setup, zip and MSI from one build; branding placeholder; signing path; packaging tests in CI | Run 46641886712 |

## VNext A02a: bundled game-adapter foundation (26 Dec 2026)

- Scope: schema v1 compiled-in descriptors for the existing Wukong and Stellar Blade profiles, in the existing order. `GameProfiles.All` derives from `Adapters`; the desktop composition uses one `BundledPackageClassifier` for the A01 query and `InstallService`. The unchanged Unreal classifier receives only canonical registered profile data. An otherwise-identical verification-flag clone is accepted; unknown IDs, noncanonical profiles, unsupported versions/kinds fail closed. Capabilities are descriptive, not deployment authority.
- Base `4e06b0d`; tests-first `dbf2b42`; verified implementation `810d38f`. Claude Code wrote the implementation and strengthened the tests after Codex's independent static review of the supplied patch (no blocking findings; the reviewer's direct workspace provisioning failed). Root independently checked the worktree and ran the full local gate. Both review findings were addressed: real DI consumers share the dispatcher, and refusals have zero targets/requirements plus a fixed path-free diagnostic and empty fingerprint.
- Local gate: locked restore already passed; pinned SDK 10.0.116, Release build 0 warnings/errors; 1,926 fixture tests passed (265 Core, 427 Desktop, 1,234 Integration; two live Windows registry cases intentionally excluded); format 0/369; startup self-check exit 0; 261 screenshot names unchanged and strict wide/compact layout PASS. Evidence kept in the owner's separate A02a-evidence folder (`review-final-build.log`, `review-final-tests.log` and TRX, `review-final-format.log`, `review-final-self-check.txt`, `review-final-screenshots.log`, independent static review).
- Local only. Hosted CI, owner review/merge, third-game qualification, physical game/consumer acceptance and signed release are not complete. No new adapter, UI/theme, database, scan/deployment rule or live game/save changes. Stable release HOLD.

## A03a - compatibility evidence freshness (local verification, 26 December 2026)
- **Scope:** A03a only, baseline main 6d11069ae1eecc15270687488dbafe58b90338e2, tested code 1f23455230f8c783cf96fccebd505562af503e79. No database schema migration, new game adapter, deployment/launch approval policy change, UI layout/theme change or release. A02b/A03b-d are deferred.
- One pure evaluator accepts only the latest noninvalidated exact owner evidence on a known matching build. Historical positive evidence, disabled registrations and unaccepted/unknown evidence are not current confirmation. Negative evidence warns; it never grants execution authority. Explicit known build observations invalidate only known differing-build rows for the same installation; pure queries never invalidate. The UI refreshes compatibility, Diagnostics/pre-launch detection and owner recording; stale or disabled/removed rows cannot record. No claim of game loading or actual disk compatibility from owner evidence.
- **Test-first evidence:** initial 30-case RED 23 failures / 7 characterizations; initial GREEN 30/30. Independent Codex supplied-source review HOLD (3 high/3 medium), correction RED 29 failures / 38 passing, GREEN 67/67. Coordinator added seven failing guard/whitespace tests, all passed after corrections (74/74). Second independent supplied-source review found two remaining gaps (final pre-launch fingerprint and disabled own-row confirmation); both reproduced RED and verified GREEN 76/76. Four fallback badge characterizations complete 80/80. Direct reviewer workspace provisioning failed; independent static patch findings were addressed and coordinator verified final behavior. No claim of an independent final PASS verdict.
- **Final Windows fixture gate:** pinned SDK 10.0.116, locked restore, Release build 0 warnings / 0 errors, 2,006 tests passed (265 Core, 465 Desktop, 1,276 Integration), 0 failed; two live Windows NxmRegistrationTests intentionally excluded. Format 0/372 files; startup self-check exit 0; screenshot harness exit 0 and 261 PNG relative names equal to A02a baseline, strict wide table / compact details layout PASS. Fixture-only, no real game/saves/current app database touched. Stable release HOLD; remote push/CI and owner-PC/real-game acceptance still separate.
