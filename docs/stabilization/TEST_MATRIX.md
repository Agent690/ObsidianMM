# Test matrix

## GitHub front page · 27 December 2026

The documentation check covers relative file links. Separately verify the README gallery and logo, heading links in the contributor and support pages, and the user guide return link. Windows CI for the base revision is recorded in the [handover](HANDOVER.md). No new game qualification is claimed.

## Hosted evidence through A03a · 27 December 2026

See the [merge and CI table](CURRENT_STATUS.md#merged-vnext-changes) for A00, A01, A02a and A03a. The local sections below describe the evidence available at the time of each handoff.

| Job on main `ca4757d` | Hosted result |
|---|---|
| [Windows build and test](https://github.com/Agent690/ObsidianMM/actions/runs/51980139299/job/160714469091) | PASS |
| [Developer tools and documentation links](https://github.com/Agent690/ObsidianMM/actions/runs/51980139299/job/160714469361) | PASS |
| [Release candidate](https://github.com/Agent690/ObsidianMM/actions/runs/51980139299/job/160714469400) | PASS for configured steps. Production signing verification skipped. |

The 2,006 fixture tests and 261 screenshot names belong to the local A03a record. Do not attribute those counts to the hosted jobs or use the jobs as real-game evidence.

## A01 application kernel pilot (2026-12-26)

| Check | Evidence |
|---|---|
| Source | Local tested code `2f4cae8fc0b9f342132253f2ca65b726518d5d60`, base `65e1a646ffd61321d7f447c1f704ce096fb8e889`. |
| Tests-first | Missing application query failed compilation as expected; pure query 19 and architecture 14 passed; baseline archive check characterization 25 passed. |
| Final local regression | 265 Core + 425 Desktop + 1,043 Integration = 1,733 passed; 0 failures/skips in selected suite. Two live NXM registry tests excluded locally. |
| Build/format | SDK 10.0.116 locked restore; Release build 0 warnings/errors; format 0 of 364 files. |
| Fixture runtime | Startup self-check exit 0; 261 PNGs, same filename manifest; professional layout marker PASS. Production code unchanged after harness run. |
| Safety coverage | Known/unknown/null/case-mismatch selection, order, statuses and propagation; no restaging on switch, discard, preview cancellation and no install. Existing full-page unknown-adapter exception outside archive-check is not changed. |
| Review | Codex actual diff review, no blockers; three low test recommendations addressed; final suite rerun. |
| Hosted/real game | Not run for A01; no push, real-game changes, installation or stable release. |


## A00 screenshot harness intended-layout validation (2026-12-26)

| Check | Evidence |
|---|---|
| Code under test | Exact commit `5245cfbee6cb3714ccea66fb58b2ad2bc0b42b77`; red commit `6d923a781879ffdcac9d65609ba2fc6987b23117`; base main `ac752cf0001f4502b7f66c3d1650e79ecdf1d347`. |
| Hosted CI (not rerun) | Run 51787534863: screenshot job failed (259 PNGs, exit -532462766); 1,710 tests and package/developer-tools jobs passed. Actual runner monitor dimensions and hosted exception text were NOT captured. |
| Deterministic LOCAL SIMULATED RED | Simulated clamped 1280 x 672 work area, intended 2048 x 1152: same exit code and exactly 259 images as hosted CI, with precise `InvalidOperationException` (workspace 971, details below list). Strongly supports the same failure site; hosted monitor 1280 x 672 was not directly observed. |
| Restore and build | Locked restore succeeded with SDK 10.0.116 and an isolated offline pinned package feed. Release build 0 warnings, 0 errors. |
| Screenshots | Process exit 0, same 261-file manifest as the unmodified base; wide table with side details and compact details-below marker (`mymods-professional-layout.txt`) PASS. |
| Startup | `--self-check` exit 0. |
| Formatting | `dotnet format --verify-no-changes --no-restore --verbosity diagnostic` exit 0, 0 of 362 files formatted. |
| Tests | `--filter "FullyQualifiedName!~NxmRegistrationTests"`: 265 Core + 419 Desktop + 1,024 Integration = 1,708 passed, 0 failed, 0 not executed. Two live registry tests excluded on the owner PC. |
| Review | Independent exact-diff review: conditional APPROVE FOR OWNER REVIEW, no functional defects; one stale RED comment, now corrected. |
| Not done | No push, hosted CI rerun, app install, game-file change or A01 advance. |

**PASS local; HOLD hosted CI rerun and stable release.**

## My Mods Professional Table Workspace (2026-12-25)

| Check | Evidence |
|---|---|
| Red-first tests | 1 short-library search failure and 3 new layout failures on baseline; all green after implementation. |
| Release regression | 265 Core, 419 Desktop, 1,024 Integration; 1,708 pass, 0 failed. Two NXM live-registry tests excluded from owner-PC execution; CI covers them. |
| Native fixture layouts | 2048 x 1152 wide table with adjacent details; 1280 x 900 compact details below list. Geometry assertions verify visible details, correct column/row and no overlap. |
| BUG-050 and safety | `mymods-integrity-result.txt`, `mymods-plan-cancel-result.txt`, `mymods-constrained-plan-cancel-result.txt` PASS; pending plans continue to hide lifecycle result and primary toolbar, retain Cancel and the exact safety confirmation. |
| Harness and startup | `--self-check` exit 0; `--screenshots` exit 0, 261 PNGs including existing simulated DPI suite and two new workspace screenshots. |
| Performance | 10k search 7.9/40.2 ms; startup 947/901 ms; RAM 208.7/126.4 MiB; theme 0.5/11 ms; idle CPU 3.872% (active input/layout) then 0% (quiet sample). All five targets met on quiet run. |
| Formatting | `dotnet format ObsidianMM.slnx --verify-no-changes --no-restore` exit 0. |
| Scope | Synthetic fixtures only. No owner installation or game writes, no physical display-scale change. Actual owner-installed executable hash unchanged. |

## Current CI reconciliation (2026-12-25)

- BUG-053: PR #206 merged; main CI [51667516008](https://github.com/Agent690/ObsidianMM/actions/runs/51667516008) passed all three jobs.
- BUG-054: PR #207 and #208 merged; main CI [51751877865](https://github.com/Agent690/ObsidianMM/actions/runs/51751877865) passed all three jobs. Physical five-scale sweep plus maximum-scale correction are recorded below.
- BUG-050: PR #209 CI [51757669903](https://github.com/Agent690/ObsidianMM/actions/runs/51757669903) and post-merge main CI [51760301059](https://github.com/Agent690/ObsidianMM/actions/runs/51760301059) passed all three jobs. [Test results](https://github.com/Agent690/ObsidianMM/actions/runs/51760301059/artifacts/17839101434) and [UI captures](https://github.com/Agent690/ObsidianMM/actions/runs/51760301059/artifacts/17838737630) are available while retained.
- Historical local HOLD statements below describe the state at that check; the three linked main CI runs resolve those CI-only holds. Final-candidate owner acceptance, consumer Windows/real-game testing, production signing and independent sign-off remain separate.

## BUG-050 My Mods status line not seen after Check files

- 2026-12-25, installed build `e5ded8d` on the owner PC: Wukong Steam build `21393610`, 5 enabled mods, Check files reported all 863 exact matches; the new result was clipped at the bottom until a second scrollbar movement. Existing verification and game-load confirmations preserved. Independent pre/post SHA256 matched 883 files in the PAK, saves and executable/framework folders. No game launched or mod changed.
- Baseline main `a49bfb2`, fixture-only WPF harness: after the real CheckFiles command from a scrolled viewport, the status rect was `17,571,569,20` in a `612,521` ScrollContentPresenter (expected red). Root cause: the initially collapsed status grows below the viewport; the binding already sets the correct result.
- Local fix: dock the lifecycle summary outside MyModsScroll, bound its height, preserve polite live setting, and collapse it while a pending safety plan is shown. Integrity details remain scrollable. No deployment, command or verification change.
- Green: `--screenshots` exited 0, `mymods-integrity-result.txt` confirms immediate visible result at the 1426 x 893 window and actual constrained WPF 1280 x 672 work area / maximum app size. 259 screenshots written, including `mymods-integrity-result.png`; previous Cancel geometry checks passed. Full Release tests: 265 Core, 420 Desktop, 1021 Integration, 1706 total, 0 failed/skipped. Startup self-check exit 0; format verified 361 files, 0 modifications; Release build 0 warnings/errors. CI pending.

## BUG-054 Maximum UI scale exceeds per-monitor work area

- Owner-PC Dec 25 IST, baseline main c69ca9489524a9efecb4f77ff09e8641e20ba70e, tree d31fbec4362c57b4e63444c2ccf4da6d211dbe2c. Physical 100%, 125%, 150%, 175%, 200% at app Size 115%: ten pages, overlays, keyboard navigation and blocked synthetic-mod Cancel passed. At 200% Windows / 150% app Size, 1280 x 672 DIP visible bounds, shell overflow clipped controls; a scroll click at 1402,717 was outside window. Keyboard Cancel left 0 enabled mods. Windows 100% and default fixture size restored; no real game or save changes.
- Red sizing tests: 3 failures, 2 passes before correction. Corrected native monitor pixel-to-DIP conversion/fallback, bounded min/max and responsive client sizing; 9 focused tests passed. Simulated native WPF 1280 x 672 outer, 1264 x 632 client: ten pages, four overlays and blocked-plan Cancel PASS.
- Exact local Release candidate (temporary fixture instrumentation and SDK override excluded from patch): build 0 warnings/errors; 265 Core + 420 Desktop + 1021 Integration = 1706 passed, zero failures/skips; self-check and screenshot harness exit 0, 258 PNGs; git diff --check passed. S09 HOLD for CI only for this fix.

- Post-fix physical retest Dec 25 13:00 IST: candidate d3c7274, isolated fixture title confirmed actual 200% DPI; Size slider 150% applied. All ten page layouts, navigation focus, Ctrl+K/Escape, game/profile overlays, Task Center Failed tab and close, My Mods scroll and context menu passed at maximized 1280 x 672 visible bounds. Settings Apply/Cancel and status footer visible. Unverified synthetic Cloak Enable blocked; mouse Cancel at (229,556) closed the plan, 1 mod / 0 enabled, no tasks and no deployed Cloak_P.pak. Restored fixture 115%, Windows 100% verified on original and freshly launched fixture; both closed. No real game or save touched. CI remains pending.

## BUG-053 My Mods plan Cancel clipped at short window height

- Owner-PC session 2026-12-25 IST; main baseline 9bd71ad533bc21fec55f2cef05a4a31a6a12b20a. Windows Professional build 26300.10253, display version 26H2; Ryzen 5 5600X, 12 logical processors; monitor 2560 x 1440, work area 2560 x 1392. RAM not independently measured. Local SDK 10.0.405 selected by an isolated global.json override (not part of the patch).
- Baseline measurements from the documented --measure command, synthetic 10,000 mods: first render 1915/916 ms; working set 153.7/129.0 MB; average idle CPU 0.846/0% of machine; slowest theme switch 19.7/11.6 ms; maximum search 24.1/30.9 ms. Both exited 0; all five stated targets met. Input diagnostics recorded Send 1, Background 1, zero layout passes in each sample.
- Physical current-scale walk-through at 100% Windows DPI, app Size 115%, approx. 1266 x 714 visible window pixels: all ten pages accessible (Settings via keyboard navigation), Ctrl+K and Escape, game/profile/Task overlays, My Mods right-click, vertical scrolling. Fixture-only startup used the existing disposable detector, storage and seed helpers; no real game, saves, production settings or credentials touched. Temporary launch instrumentation removed before final build.
- Before: enabling a synthetic disabled mod on an unverified fixture displayed the blocked decision but visually clipped Cancel and its focus. Keyboard Tab then Space closed it without changing the mod. Regression in ShellHarness.MyMods.cs at 1266 x 680 layout failed: "Fixture plan Cancel is clipped in StackPanel: 8,357,90,34." Screenshot command exit -532462766. After: scrollable details and fixed action row; geometry PASS, capture mymods-8-blocked-narrow.png. On actual display, scrolling to the exact plan left Cancel visible and clicking it closed the plan with 0 enabled mods and no tasks running.
- Final local commands after removing launch instrumentation: dotnet restore ObsidianMM.slnx --locked-mode; dotnet build ObsidianMM.slnx -c Release --no-restore -m:2 (0 errors/warnings); dotnet test each of ObsidianMM.Core.Tests, ObsidianMM.Desktop.Tests, ObsidianMM.Integration.Tests -c Release --no-build (265/411/1021 pass, zero failed/skipped); ObsidianMM.exe --self-check (exit 0); ObsidianMM.exe --screenshots with absolute fixture output path (exit 0, 258 indexed captures, Cancel regression PASS); git diff --check passed.
- PASS for local physical 100% case and baseline performance. S09/U13 remains HOLD for physical 125%, 150%, 175%, 200%, including 200% Windows DPI at 150% app Size; current fix not pushed or CI verified. S07 signing and S10/S11 remain open. No release claim.

## BUG-052 Launch revalidation and save status

| Coverage | Project | Result |
|---|---|---|
| New blockers, a running game, an installation change, a missing or replaced executable during backup, and competing app operations | Desktop `DiagnosticsPagesTests` | Cases added with inert temporary files and a fake launcher. Windows run pending. |
| Immediate Mod Doctor progress, discarded results after a game change, and one scan when backup is off | Desktop `DiagnosticsPagesTests` | Cases added. Windows run pending. |
| Updated findings and export after a verified backup, detected-folder wording, and a stale timeline indicator that clears after a fresh snapshot | Desktop `DiagnosticsPagesTests` | Cases added or updated. Windows run pending. |
| Missing snapshots as notes, snapshots older than seven days as warnings, and a snapshot exactly seven days old | Integration `DiagnosticsTests` | Cases added. .NET run pending. |

The Linux checkout has no `dotnet` executable. The Windows fixture run needs an existing Windows environment with the repository SDK.

## BUG-051 Overview squeezed on 1000-1460 wide windows

| Test | Project | Before-run 50474317147 | Before-run 50475897350 | After-run 50476478650 |
|---|---|---|---|---|
| `WidthBelowConverterTests.A_width_is_narrow_only_below_the_threshold` (850, 1039.5) | Desktop | Failed | Passed | Passed |
| `WidthBelowConverterTests` (1040, 1400, not measured) | Desktop | Passed | Passed | Passed |
| `OverviewXamlTests.Below_1040_wide_the_page_is_one_column_with_needs_you_under_the_game` | Integration | Failed | Passed | Passed |
| `OverviewXamlTests.Wide_enough_for_two_columns_needs_you_gets_half_the_page` | Integration | Failed | Passed | Passed |
| `OverviewXamlTests.In_one_column_needs_you_comes_before_the_summary_tiles` | Integration | (not yet written) | Failed | Passed |
| `OverviewXamlTests` (existing) | Integration | Passed | Passed | Passed |

Run 50475063932 (first fix) passed, but its screenshots put Needs you under the tiles, below the fold at 1000x700; the third test was written for that. Screenshots were rebuilt from the base64 lines in the CI log and checked by eye: `overview-1-game.png`, `cyan-overview-1000x700-narrow.png`, `overview-no-game.png`.

## BUG-049 Undo uninstall loses load-order position and the "works" mark

| Test | Project | Before-run 50470148384 | After-run 50471616020 |
|---|---|---|---|
| `LifecycleTests.Undo_uninstall_puts_the_mod_back_in_its_place_in_the_load_order` | Integration | Failed | Passed |
| `LifecycleTests.Undo_uninstall_keeps_the_owners_works_in_game_record` | Integration | Failed | Passed |
| `LifecycleTests.Undo_uninstall_from_an_older_build_without_these_details_still_puts_the_mod_back` (guard) | Integration | Passed | Passed |
| `LifecycleTests` (existing, including `Undo_uninstall_registers_and_deploys_the_mod_again_from_the_library`) | Integration | Passed | Passed |

Run 50470826078 (the fix before formatting) stopped at `dotnet format` (`SqliteModRepository.cs:286`); the tests did not run there.

## BUG-048 Undo uninstall summary said no game files change

| Test | Project | Before-run 50466185775 | After-run 50466904946 |
|---|---|---|---|
| `SafetyConfirmationTests.Undoing_the_uninstall_of_an_enabled_mod_counts_the_files_it_puts_back` | Desktop | Failed | Passed |
| `SafetyConfirmationTests.Undoing_the_uninstall_of_a_disabled_mod_changes_no_game_files` (guard) | Desktop | Passed | Passed |
| `SafetyConfirmationTests` (existing) | Desktop | Passed | Passed |

## Glass notice panel

| Test | Project | Before-run 50033793473 | After-run 50035195967 |
|---|---|---|---|
| `NoticeXamlTests.A_notice_has_an_icon_polite_wrapping_text_and_hides_when_empty` | Integration | Failed | Passed |
| `NoticeXamlTests.Action_results_use_the_notice` (Profiles, Nexus, Downloads, Backups, Games, Settings) | Integration | Failed (6) | Passed |
| `SearchFieldXamlTests.Every_static_resource_in_the_control_library_is_defined_above_its_use` | Integration | Passed | Passed |

## Glass search field

| Test | Project | Before-run | After-run 50030558394 |
|---|---|---|---|
| `SearchBoxTests.Clear_empties_the_search` | Desktop | Failed (50026203186) | Passed |
| `SearchBoxTests.Escape_clears_a_search_but_leaves_an_empty_box_alone` | Desktop | Failed (50026203186) | Passed |
| `SearchBoxTests.The_shortcut_text_becomes_a_key_gesture` | Desktop | Failed (50026203186) | Passed |
| `SearchFieldXamlTests.The_search_box_shows_an_icon_a_placeholder_a_clear_button_and_its_shortcut` | Integration | Failed (50026203186) | Passed |
| `SearchFieldXamlTests.My_mods_uses_the_search_box_with_ctrl_f` | Integration | Failed (50026203186) | Passed |
| `SearchFieldXamlTests.Every_static_resource_in_the_control_library_is_defined_above_its_use` | Integration | Failed (50029216983: "line 452: IconButton is defined below its use") | Passed |
| Release candidate: zip clean install and `--measure` | CI | Failed (50027678128: "Measurement run 1 failed") | Passed |

## Glass tooltips and sliders

| Test | Project | Before-run 50017938555 | After-run 50020861798 |
|---|---|---|---|
| `GlassComponentsXamlTests.Tooltips_follow_the_theme` | Integration | Failed | Passed |
| `GlassComponentsXamlTests.Sliders_follow_the_theme_and_show_their_states` | Integration | Failed | Passed |
| `ReadabilityTests.Faded_content_stays_readable` (Controls.xaml) | Integration | Passed | Passed (failed once at 0.5 in run 50019539411; disabled slider now 0.6) |

## BUG-047 Watched-folder archives dated in the future

| Test | Project | Before-run 49285989937 | After-run 49287252463 |
|---|---|---|---|
| `DownloadFolderWatcherTests.An_archive_dated_in_the_future_is_taken_once_it_has_stayed_unchanged` | Integration | Failed | Passed |
| `DownloadFolderWatcherTests.A_new_archive_still_waits_the_minimum_age_from_when_it_was_first_seen` (guard) | Integration | Passed | Passed |
| `DownloadFolderWatcherTests` (existing, including `Too_new_files_wait_for_the_minimum_age`) | Integration | Passed | Passed |

## BUG-046 Nexus download names that open Windows devices

| Test | Project | Before-run 49280950478 | After-run 49282376478 |
|---|---|---|---|
| `NexusTests.Download_file_names_are_made_safe` (`CON.tar.gz`, `nul.mod.zip`, `CONIN$.zip`, `conout$.7z`, `COM0.zip`, `LPT¹.zip`, `NUL .zip`) | Integration | Failed (7) | Passed |
| `NexusTests.Download_file_names_are_made_safe` (`mod.zip .`, `mod.zip. ?`: no trailing dot or space) | Integration | Failed (2) | Passed |
| `NexusTests.Download_file_names_are_made_safe` (6 existing cases) | Integration | Passed | Passed |

## My Mods: Original Glass layout

| Test | Project | Before-run 49245526228 | After-run 49246811031 |
|---|---|---|---|
| `MyModsGlassXamlTests.Section_headings_have_an_icon_and_heading_level` (3 sections) | Integration | Failed (3) | Passed |
| `MyModsGlassXamlTests.Every_button_keeps_its_style` (26 buttons, no style triggers) | Integration | Passed (guard: pins today's styles) | Passed |

## Profiles: Original Glass layout

| Test | Project | Before-run 49237336660 | After-run 49238629584 |
|---|---|---|---|
| `ProfilesViewModelTests.The_profiles_heading_counts_the_profiles` | Desktop | Failed | Passed |
| `ProfilesGlassXamlTests.Section_headings_have_an_icon_and_heading_level` (4 sections) | Integration | Failed (4) | Passed |
| `ProfilesGlassXamlTests.Each_profile_has_an_icon_tile` | Integration | Failed | Passed |
| `ProfilesGlassXamlTests.Every_button_keeps_its_style` (buttons and the test-profile trigger) | Integration | Passed (guard: pins today's styles) | Passed |

## Nexus: Original Glass layout

| Test | Project | Before-run 49233637787 | After-run 49234820272 |
|---|---|---|---|
| `NexusGlassXamlTests.Section_headings_have_an_icon_and_heading_level` (Account, Download) | Integration | Failed (2) | Passed |
| `NexusGlassXamlTests.Every_button_keeps_its_style` (buttons and the two trigger switches) | Integration | Passed (guard: pins today's styles) | Passed |

## Frameworks: Original Glass layout

| Test | Project | Before-run 49211478971 | After-run 49212484483 |
|---|---|---|---|
| `FrameworksGlassXamlTests.The_compatibility_heading_has_an_icon_and_heading_level` | Integration | Failed | Passed |
| `FrameworksGlassXamlTests.Each_framework_card_has_an_icon_tile` | Integration | Failed | Passed |
| `FrameworksGlassXamlTests.The_file_layout_is_shown_in_monospace` | Integration | Failed | Passed |
| `FrameworksGlassXamlTests.Every_button_keeps_its_style` | Integration | Passed (guard: pins today's styles) | Passed |

## Settings: Original Glass layout

| Test | Project | Before-run 49153890031 | After-run 49154706583 |
|---|---|---|---|
| `SettingsGlassXamlTests.Group_headings_have_an_icon_and_heading_level` (5 groups) | Integration | Failed (5) | Passed |
| `SettingsGlassXamlTests.The_theme_list_sits_in_its_own_panel` | Integration | Failed | Passed |
| `SettingsGlassXamlTests.Each_required_protection_has_an_icon` | Integration | Failed | Passed |
| `SettingsGlassXamlTests.Every_button_keeps_its_style` | Integration | Passed (guard: pins today's styles) | Passed |
| `SettingsSectionsXamlTests`, `PerGameThemeXamlTests`, `DensityXamlTests` (existing) | Integration | Passed | Passed |
## Diagnostics: Original Glass layout

| Test | Project | Before-run 49131302904 | After-run 49132139366 |
|---|---|---|---|
| `DiagnosticsPagesTests.The_mod_doctor_heading_counts_the_findings` | Desktop | Failed | Passed |
| `DiagnosticsGlassXamlTests.Section_headings_have_an_icon_and_heading_level` (5 sections) | Integration | Failed (5) | Passed |
| `DiagnosticsGlassXamlTests.Storage_is_a_table_with_a_header_row` | Integration | Failed | Passed |
| `DiagnosticsGlassXamlTests.Every_button_keeps_its_style` | Integration | Passed (guard: pins today's styles) | Passed |

## Backups: Original Glass layout

| Test | Project | Before-run 49113301531 | After-run 49114200374 |
|---|---|---|---|
| `DiagnosticsPagesTests.The_snapshot_timeline_heading_counts_the_snapshots` | Desktop | Failed | Passed |
| `BackupsGlassXamlTests.Section_headings_have_an_icon_and_heading_level` (2 sections) | Integration | Failed (2) | Passed |
| `BackupsGlassXamlTests.Snapshots_are_a_table_with_a_header_row` | Integration | Failed | Passed |
| `BackupsGlassXamlTests.Every_button_keeps_its_style` | Integration | Passed (guard: pins today's styles) | Passed |

## Downloads: Original Glass layout

| Test | Project | Before-run 49110332603 | After-run 49111106090 |
|---|---|---|---|
| `DownloadsViewModelTests.Section_headings_count_their_items` | Desktop | Failed | Passed |
| `DownloadsGlassXamlTests.Section_headings_have_an_icon_and_heading_level` (3 sections) | Integration | Failed (3) | Passed |
| `DownloadsGlassXamlTests.Found_archives_are_a_table_with_a_header_row` | Integration | Failed | Passed |
| `DownloadsGlassXamlTests.Watched_folder_paths_use_the_monospace_style` | Integration | Failed | Passed |
| `DownloadsGlassXamlTests.Every_button_keeps_its_style` | Integration | Passed (guard: pins today's styles) | Passed |

## BUG-032 version-switch rollback

| Interruption in the rollback | Expected after startup recovery |
|---|---|
| Before the deployment database commit | Restored files are undone and the previous version remains disabled. |
| After the deployment database commit | Restored files are retained and the previous version is enabled. |

Both cases use a cancelled version switch and temporary filesystem fixtures in `UpdateTests.Interrupted_switch_rollback_keeps_restored_files_and_enabled_state_in_sync`. The update stays disabled in both cases. [Test-only baseline](https://github.com/Agent690/ObsidianMM/actions/runs/48769998964) · [Windows fix CI](https://github.com/Agent690/ObsidianMM/actions/workflows/ci.yml?query=branch%3Afix%2Fatomic-version-switch-rollback)

## Frameworks primary action and page alignment

| Test | Project | Before-run 48581505444 | After-run 48583285129 |
|---|---|---|---|
| `PageAlignmentXamlTests.Width_capped_page_content_stays_under_the_page_title` (every `*View.xaml`) | Integration | Failed 9 pages (Backups, Diagnostics, Downloads, Frameworks, Games, Nexus, Overview, Profiles, Settings) | Passed |
| `FrameworkDownloadXamlTests.Check_a_framework_archive_is_the_one_primary_action` | Integration | Failed | Passed |
| `FrameworkDownloadXamlTests.Download_hides_once_the_release_list_is_showing` | Integration | Failed | Passed |
| `FrameworkDownloadXamlTests.Each_framework_card_has_its_download_buttons`, `FrameworkDownloadTests` (existing) | Integration, Desktop | Passed | Passed |

## Nexus Mods primary action

| Account and link state | Expected primary action |
|---|---|
| Disconnected, with or without an external link | Check and save key |
| Connected, with no pending external link | Add to queue |
| Connected, with a pending external link | Confirm external download |

The XAML regression cases verify both download actions select the primary style only in their connected state. [Windows CI](https://github.com/Agent690/ObsidianMM/actions/workflows/ci.yml?query=branch%3Aui%2Fnexus-primary-action).

## BUG-045 Mod names from Nexus file names

| Test | Project | Before-run 48548317665 | After-run 48549924860 |
|---|---|---|---|
| `ModNamesTests.Names_from_archives_drop_nexus_ids_timestamps_and_suffixes` (11 cases) | Core | Failed 5 Nexus cases, guards passed 6 | Passed |
| `ModNamesTests.Stored_names_are_tidied_the_same_way` (3 cases) | Core | Failed 2, guard passed 1 | Passed |
| `ModNamesTests.Very_long_names_are_cut_to_120_characters` | Core | Passed (guard) | Passed |
| `LifecycleTests.A_nexus_download_installs_under_a_tidy_name` | Integration | Failed | Passed |
| `LifecycleTests.A_name_stored_by_an_earlier_build_is_shown_tidy_and_left_unchanged_in_storage` | Integration | Failed | Passed |
## Glass design reference screenshots

| Check | Expected evidence |
|---|---|
| App pages at the reference viewport | The Windows screenshot harness renders a 2048 × 1152 PNG for each page using Violet Unified and the fixture game. |
| My Mods details | `glass-reference/mymods-details-2048x1152.png` shows the details panel open on a fixture mod. The harness verifies the details header is visible after opening it. |
| Previous screenshot coverage | The same CI run continues to render the theme gallery, page baselines, and small-window DPI captures. |


## S10 Wukong gameplay and consumer Windows

| Check | Evidence | Status |
|---|---|---|
| Wukong mod gameplay on Steam build `21393610` | On 2026-12-10 the owner reported installing mods and observing a working mod in game. The four diagnostics exports record staged additions, verified six-file save backups, and game process detection. The 03:14 export and screenshot show five enabled mods with per-mod confirmation still unrecorded. The owner did not specify the observed mod by name. On 2026-12-19 the owner confirmed in chat that all five enabled mods in the 03:14 export worked in game (B1CSharpLoader 1.2.0, BNW No-Intro Fix 0.1, WukongUE4SS 1.3, Hindi Audio 1.0, Wukong Gun Mod 0.11.1), and that the Gun Mod recommends a newer UE4SS. Later on 2026-12-19, with the owner's approval ("You do them on my PC"), Claude recorded "It works in game" for all five mods in the installed build 19; each row now shows "OK". | Owner-reported gameplay pass (all five mods, 2026-12-19) |
| Wukong mod lifecycle on the owner's PC (build 19, game closed) | Run by Claude on 2026-12-19 with the owner's approval, on BNW No-Intro Fix 0.1 (one file, `b1\Content\Paks\~mods\No-Intro_P.pak`). Each plan was read before Apply. Check files: "Checked 862 file(s): all are exactly as installed" (the four other mods, while No-Intro was disabled). Disable: plan "0 added, 1 removed", backs up 1 file; done, counts 4 on, 1 off. Enable: plan "1 added", nothing overwritten, compatibility passed; done. Uninstall: plan removes the file and the registration, backs up 1 file, keeps the archive in the library; done, 4 mods. Undo uninstall: done, "Installed again from the library copy", 5 mods. Final Check files: "Checked 863 file(s): all are exactly as installed". Seen but not yet fixed: (1) the Undo uninstall plan's summary says "No game files change" while its detail adds the file; (2) after Undo the mod is last in load order and its "works" confirmation is gone (re-recorded by hand); (3) on My Mods the page sometimes stops scrolling short of the status line after the list changes, so a second scroll is needed; the first Check files message was not seen for this reason (cause not verified). | Owner-PC lifecycle pass (2026-12-19); three UI findings open |
| Full Wukong smoke checklist | [Owner smoke test](../guides/SMOKE_TEST_WUKONG.md) includes additional lifecycle checks. | Pending |
| Automated installer coverage | [Windows CI for `ea1e147`](https://github.com/Agent690/ObsidianMM/actions/runs/48539100572) passed ZIP clean-install, EXE setup lifecycle, and MSI lifecycle checks. The [ObsidianMM artifact](https://github.com/Agent690/ObsidianMM/actions/runs/48539100572/artifacts/16404493237) contains the unsigned test packages and checksums. | Pass in CI |
| Consumer Windows clean install and upgrade | Use a clean Windows 10 or 11 test VM or a spare account with a disposable ObsidianMM profile. For the upgrade, install the prior build using the same package type first, create a disposable library entry and setting, and verify both after upgrading. Record Windows edition/build, both app versions, package type, and result. | Pending |

## My Mods: Original Glass cover tile in the details header

| Test | Project | Before-run 48536324553 | After-run 48537577569 |
|---|---|---|---|
| `InstalledModRowActionTests.The_details_cover_tile_shows_the_mods_initials` | Desktop | Failed | Passed |
| `MyModsRowXamlTests.The_details_header_has_a_cover_tile_with_the_initials` | Integration | Failed | Passed |
| `MyModsRowXamlTests`, `MyModsListXamlTests`, `CompatibilityViewTests` (existing rows, strip, details) | Desktop, Integration | Passed | Passed |

## BUG-044 Stale Mod Doctor save-backup finding

| Test | Project | Evidence |
|---|---|---|
| `A_verified_launch_backup_clears_only_the_save_finding` (missing and old backup) | Desktop | A fresh backup removes the stale note from the findings, count, and exported findings while retaining an unrelated warning. [Test-only baseline](https://github.com/Agent690/ObsidianMM/actions/runs/48533999371) · [Fix CI](https://github.com/Agent690/ObsidianMM/actions/workflows/ci.yml?query=branch%3Afix%2Fdiagnostics-after-save-backup) |
| `If_saves_cannot_be_backed_up_first_the_game_is_not_launched` | Desktop | A backup failure keeps the existing note and refuses launch. [Fix CI](https://github.com/Agent690/ObsidianMM/actions/workflows/ci.yml?query=branch%3Afix%2Fdiagnostics-after-save-backup) |


## BUG-043 download queue fixture cleanup

| Integration test | Expected result | Evidence |
|---|---|---|
| `Cancelling_a_queued_download_removes_it_from_the_queue` | The first job finishes, the queued job remains cancelled and the provider receives one request. Teardown waits for the work to finish. | [Previous cleanup failure](https://github.com/Agent690/ObsidianMM/actions/runs/48510081765/attempts/1) · [Fix-branch Windows runs](https://github.com/Agent690/ObsidianMM/actions/workflows/ci.yml?query=branch%3Afix%2Fdownload-queue-test-cleanup) |
| `Queue_is_bounded` | The queue refuses overflow and drains accepted fixture jobs before teardown. | [Fix-branch Windows runs](https://github.com/Agent690/ObsidianMM/actions/workflows/ci.yml?query=branch%3Afix%2Fdownload-queue-test-cleanup) |


## Games: Original Glass cover tiles

| Test | Project | Before-run 48508801952 | After-run 48510081765 |
|---|---|---|---|
| `GameInitialsTests.Initials_are_the_first_letters_of_the_first_and_last_words` (5 cases) | Desktop | Failed 3, guards passed 2 | Passed |
| `GamesViewModelTests.Game_cards_show_the_games_initials_on_their_cover_tile` | Desktop | Failed | Passed |
| `GamesViewXamlTests.Every_game_card_has_a_cover_tile_with_the_initials` (3 lists) | Integration | Failed (3) | Passed |
| `OverviewViewModelTests.The_cover_tile_shows_the_games_initials_instead_of_licensed_art` (existing, now uses the shared helper) | Desktop | Passed | Passed |
| `DownloadQueueTests.Cancelling_a_queued_download_removes_it_from_the_queue` (unrelated) | Integration | Passed | Failed in attempt 1 (BUG-043, cleanup race), Passed in attempt 2 |

## Overview: Original Glass header and tile icons

| Test | Project | Before-run 48495607001 | After-run 48496778235 |
|---|---|---|---|
| `OverviewViewModelTests.The_cover_tile_shows_the_games_initials_instead_of_licensed_art` | Desktop | Failed | Passed |
| `OverviewViewModelTests.Every_summary_tile_has_an_icon` | Desktop | Failed | Passed |
| `OverviewXamlTests.The_game_header_has_a_cover_tile_with_the_initials` | Integration | Failed | Passed |
| `OverviewXamlTests.The_game_header_shows_the_status_in_a_strip_and_has_one_primary_button` | Integration | Failed | Passed |
| `OverviewXamlTests.Summary_tiles_show_their_icon` | Integration | Failed | Passed |
## Design V2 Games

| Test | Project | Before-run 48488325752 | After-run 48489502811 |
|---|---|---|---|
| `GamesViewModelTests.Section_headings_count_their_games` | Desktop | Failed | Passed |
| `GamesViewXamlTests.Scan_for_games_is_the_one_primary_button` | Integration | Failed | Passed |
| `GamesViewXamlTests.The_last_scan_sits_in_a_status_strip` | Integration | Failed | Passed |
| `GamesViewXamlTests.Section_headings_show_their_counts` (3 sections) | Integration | Failed (3) | Passed |
| `GamesViewXamlTests.Folder_paths_use_the_monospace_style` | Integration | Failed | Passed |
| `GamesViewXamlTests.Game_cards_truncate_paths_and_keep_the_full_path_available` (existing: Copy path and Open folder stay visible) | Integration | Passed | Passed |

## Design V2 Overview

| Test | Project | Before-run 48483724833 | After-run 48484935317 |
|---|---|---|---|
| `OverviewViewModelTests.Needs_you_counts_what_is_waiting`, `Without_a_game_needs_you_counts_the_one_step` | Desktop | Failed (2) | Passed |
| `OverviewStepTests.A_step_button_names_its_action_and_the_item_for_screen_readers` | Desktop | Failed | Passed |
| `OverviewXamlTests` (heading with count, table of item/why/action, stat tiles; 3 tests) | Integration | Failed (3) | Passed |
| `OverviewViewModelTests` (existing steps, verification, game change) | Desktop | Passed | Passed |

## Design V2 My Mods, part 3: details panel

| Test | Project | Before-run 48412844627 | After-run 48416107645 |
|---|---|---|---|
| `MyModsRowXamlTests.The_details_panel_is_in_sections_in_the_kits_order` | Integration | Failed | Passed |
| `MyModsRowXamlTests.Checks_say_plainly_when_the_mod_has_not_been_checked` | Integration | Failed | Passed |
| `MyModsRowXamlTests.Hashes_and_file_paths_use_the_monospace_style` | Integration | Failed | Passed |
| `MyModsRowXamlTests.In_game_explains_what_to_do_before_the_two_answers` | Integration | Failed | Passed |
| `MyModsRowXamlTests.Uninstall_sits_in_an_action_bar_at_the_bottom_of_the_details` | Integration | Failed | Failed in 48414441547 (test compared two parses; fixed), Passed |
| `UiAuditXamlTests.The_mod_details_card_holds_its_file_list`, `CompatibilityXamlTests` (existing) | Integration | Passed | Passed |

## Design V2 My Mods, part 2: needs-review chip and status strip

| Test | Project | Before-run 48406234224 | After-run 48408004333 |
|---|---|---|---|
| `CompatibilityViewTests.Mods_with_a_warning_or_block_get_a_needs_review_chip` | Desktop | Failed | Passed |
| `CompatibilityViewTests.Without_problems_there_is_no_needs_review_chip` | Desktop | Passed (guard) | Passed |
| `CompatibilityViewTests.The_status_strip_says_where_things_stand`, `…counts_problems_in_plain_words`, `One_mod_and_nothing_to_review_reads_simply` | Desktop | Failed (3) | Passed |
| `CompatibilityViewTests.A_game_without_mods_has_no_status_strip` | Desktop | Passed (guard) | Passed |
| `MyModsRowXamlTests.The_status_strip_sits_above_the_list_and_is_read_out_when_it_changes` | Integration | Failed | Passed |
| `MyModsFilterTests` (existing chip order and counts) | Desktop | Passed | Passed |

## Design V2 My Mods, part 1: rows

| Test | Project | Before-run 48399101558 | After-run 48402231153 |
|---|---|---|---|
| `InstalledModRowActionTests` (switch name, row action priority, ⋯ name; 10 cases) | Desktop | Failed 7, guards passed 3 | Passed |
| `MyModsRowXamlTests` (one switch, at most one action button, ⋯ opens the row menu, Uninstall in details, control styles; 6 cases) | Integration | Failed | Passed |
| `CompatibilityXamlTests.Doesnt_work_in_game_is_offered_next_to_it_works(Button)` (existing) | Integration | Passed | Failed in 48400509397 (buttons left the row), Passed after they moved to the details panel |
| `MyModsListXamlTests`, `MyModsViewTests` (keys, right-click menu, details pane; existing) | Integration | Passed | Passed |

## Design V2 step 3: shared page patterns

| Test | Project | Before-run 48392911467 | After-run 48394700941 |
|---|---|---|---|
| `ControlLibraryXamlTests.Each_named_control_exists` (14 new styles) | Integration | Failed (14) | Passed |
| `ControlLibraryXamlTests.The_screenshot_gallery_shows_every_control` (6 new) | Integration | Failed (6) | Passed |
| `ControlLibraryXamlTests.The_action_bar_and_current_step_use_the_forward_action_colours` | Integration | Failed | Passed |
| `ControlLibraryXamlTests.Every_brush_the_control_library_uses_exists_in_every_theme` | Integration | Passed (guard: no misspelt brushes today) | Passed |
| `ReadabilityTests` (text at least 14) | Integration | Passed | Passed |

## BUG-042 Field outlines

| Test | Project | Before-run 48387495148 | After-run 48389009264 |
|---|---|---|---|
| `ThemeCatalogTests.Every_theme_outlines_input_fields_with_ui_contrast_on_every_surface` (9 themes) | Core | Failed (9) | Passed, 3.01:1 (neon) to 3.18:1 (phantom) |
| `PrimaryActionBrushTests.Every_theme_dictionary_has_the_field_outline_brush` (9 themes) | Desktop | Failed (9) | Passed |
| `ControlLibraryXamlTests.Input_fields_are_outlined_with_the_control_border` (text box, password box) | Integration | Failed (2) | Passed |
| `ControlLibraryXamlTests.Combo_boxes_are_outlined_with_the_control_border` | Integration | Failed | Passed |

## Design V2 step 1: Violet Unified theme

| Test | Project | Before-run 48377756610 | After-run 48379546374 |
|---|---|---|---|
| `ThemeCatalogTests.Contains_nine_themes_with_cyan_as_default` | Core | Failed | Passed |
| `ThemeCatalogTests.Violet_Unified_uses_the_design_kit_colours_with_a_readable_primary_action` | Core | Failed | Passed (5.42:1, hover 7.23:1) |
| `PrimaryActionBrushTests.Violet_Unified_uses_a_solid_violet_primary_button_with_dark_text_and_a_lighter_focus` | Desktop | Failed | Passed |
| `ThemeCatalogTests.Every_theme_meets_wcag_aa_on_every_surface(violet)`, `Enabled_primary_button_text_meets_aa_on_normal_and_hover_fills(violet)` | Core | Not run (no theme) | Passed (lowest text 5.76:1) |

## BUG-032 follow-up: Uninstall, Reinstall and undo uninstall

| Test | Project | Before-run 48359855954 | After-run 48362885749 |
|---|---|---|---|
| `LifecycleTests.A_crash_right_after_uninstalling_never_leaves_the_mod_on_with_its_files_gone` | Integration | Failed | Passed |
| `LifecycleTests.A_crash_while_reinstalling_after_the_removal_leaves_the_mod_off` | Integration | Failed | Passed |
| `LifecycleTests.A_crash_right_after_reinstalling_leaves_the_mod_on_with_its_files_in_place` | Integration | Failed | Passed |
| `LifecycleTests.A_crash_right_after_undoing_an_uninstall_leaves_the_mod_on_with_its_files_in_place` | Integration | Failed | Passed |
| `WukongWorkflowTests`, `StellarBladeTests` full workflows; `FrameworkTests.Uninstalling_a_framework_removes_only_its_own_files_and_undo_puts_it_back` (existing) | Integration | Passed | Failed in 48361338333 (regression, fixed), Passed |

## Undo uninstall preview (follow-up to BUG-039)

| Test | Project | Before-run 48352540362 | After-run 48354960643 |
|---|---|---|---|
| `LifecycleFlowTests.Undo_uninstall_preview_lists_the_files_it_will_put_back` | Desktop | Failed | Passed |
| `LifecycleTests.Undo_uninstall_registers_and_deploys_the_mod_again_from_the_library` (existing) | Integration | Passed | Passed |

## BUG-041 Pipe held open by a stalled sender

| Test | Project | Before-run 48346162826 | After-run 48347781456 |
|---|---|---|---|
| `SingleInstanceTests.A_sender_that_never_finishes_does_not_block_the_next_one` | Desktop | Failed | Passed |
| `SingleInstanceTests.Part_of_a_message_from_a_stalled_sender_is_not_delivered` | Desktop | Failed | Passed |
| `SingleInstanceTests.A_message_is_delivered` | Desktop | Passed (guard) | Passed |

## BUG-040 One game folder added twice

| Test | Project | Before-run 48337603945 | After-run 48341379597 |
|---|---|---|---|
| `FolderIdentityTests.A_junction_on_the_way_names_the_same_folder` | Integration | Failed | Passed |
| `FolderIdentityTests.A_short_8dot3_name_names_the_same_folder` | Integration | Passed (short names off on the CI volume; **not verified**) | Passed (same) |
| `FolderIdentityTests.Same_spelling_and_letter_case_are_the_same_folder` | Integration | Passed (guard) | Passed |
| `FolderIdentityTests.Different_folders_are_not_the_same` | Integration | Passed (guard) | Passed |
| `FolderIdentityTests.Missing_folders_fall_back_to_comparing_paths` | Integration | Passed (guard) | Passed |
| `GamesViewModelTests.Same_folder_through_a_junction_is_not_added_twice` | Desktop | Failed | Passed |
| `GamesViewModelTests.A_move_onto_a_folder_another_installation_uses_is_refused` | Desktop | Failed | Passed |

## BUG-039 Reinstall preview

| Test | Project | Before-run 48323637197 | After-run 48326738931 |
|---|---|---|---|
| `LifecycleTests.The_reinstall_preview_lists_the_files_it_will_put_back` | Integration | Failed | Passed |
| `LifecycleTests.Reinstall_puts_back_only_what_the_preview_showed` | Integration | Failed | Passed |
| `LifecycleTests.Reinstall_still_works_when_nothing_changed_since_the_preview` | Integration | Passed (guard) | Passed |

## BUG-033 Reused transaction numbers

| Test | Project | Before-run 48317764661 | After-run 48319431070 |
|---|---|---|---|
| `ReusedTransactionNumberTests.An_old_backup_folder_with_the_same_number_does_not_break_an_uninstall` | Integration | Failed (backup file existed) | Passed |
| `ReusedTransactionNumberTests.A_finished_journal_never_replaces_an_earlier_one_with_the_same_number` | Integration | Failed (overwritten) | Passed |
| `ReusedTransactionNumberTests.Recovery_does_not_take_the_database_word_for_a_different_change_with_the_same_number` | Integration | Failed (rolled forward) | Passed |

## BUG-032 On/off state saved with the files

| Test | Project | Before-run 48312217712 | After-run 48313871012 |
|---|---|---|---|
| `LifecycleTests.A_crash_right_after_disabling_leaves_the_mod_off_with_its_files_gone` | Integration | Failed | Passed |
| `LifecycleTests.A_crash_right_after_enabling_leaves_the_mod_on_with_its_files_in_place` | Integration | Failed | Passed |
| `LifecycleTests.After_a_crash_while_disabling_a_repair_never_puts_the_mod_back` | Integration | Passed (did not reproduce) | Passed |

## BUG-038 LICENSE and similar files

| Test | Project | Before-run 48307172884 | After-run 48308652474 |
|---|---|---|---|
| `ClassifierTests.CSharpLoader_release_with_a_LICENSE_file_is_a_framework` | Integration | Failed | Passed |
| `ClassifierTests.Common_documentation_files_without_an_extension_do_not_stop_a_pak_mod` (LICENSE, LICENCE, COPYING, NOTICE, README) | Integration | Failed (5 cases) | Passed |
| `ClassifierTests.Other_files_without_an_extension_still_stop_the_install` | Integration | Passed (guard) | Passed |

## BUG-037 Archive worker report checked against disk

| Test | Project | Before-run 48299760279 | After-run 48301319646 |
|---|---|---|---|
| `StagedFolderVerificationTests.A_dll_the_worker_labels_as_data_is_still_treated_as_game_loaded_code` | Integration | Failed | Passed |
| `StagedFolderVerificationTests.A_file_the_worker_reports_that_is_not_on_disk_refuses_the_archive` | Integration | Failed | Passed |
| `StagedFolderVerificationTests.A_file_on_disk_the_worker_did_not_report_refuses_the_archive` | Integration | Failed | Passed |
| `StagedFolderVerificationTests.A_wrong_hash_from_the_worker_is_replaced_with_the_hash_of_the_file_on_disk` | Integration | Failed | Passed |
| `StagedFolderVerificationTests.An_installer_the_worker_reports_as_data_refuses_the_archive` | Integration | Failed | Passed |

## BUG-031 Maximum security after install

| Test | Project | Before-run 47505406775 | After-run 47506039207 |
|---|---|---|---|
| `MaximumSecurityLifecycleTests.Enabling_a_code_mod_under_Maximum_is_refused_and_deploys_nothing` | Integration | Failed | Passed |
| `MaximumSecurityLifecycleTests.Reinstalling_or_repairing_a_code_mod_under_Maximum_is_refused` | Integration | Failed | Passed |
| `MaximumSecurityLifecycleTests.Turning_Vanilla_Mode_off_under_Maximum_leaves_code_mods_off_and_puts_other_mods_back` | Integration | Failed | Passed |
| `MaximumSecurityLifecycleTests.Undoing_an_uninstall_under_Maximum_does_not_put_code_back` | Integration | Failed | Passed |
| `MaximumSecurityLifecycleTests.Disabling_and_uninstalling_code_still_work_under_Maximum` | Integration | Passed (guard) | Passed |
| `MaximumSecurityLifecycleTests.Mods_without_code_are_not_affected_by_Maximum` | Integration | Passed (guard) | Passed |
| `LifecycleFlowTests.My_Mods_passes_the_security_setting_to_every_mod_change` | Desktop | Failed | Passed |

## BUG-030 Network time-outs

| Test | Project | Before-run 47430356900 | After-run 47431476635 |
|---|---|---|---|
| `NetworkTimeoutTests.A_Nexus_api_time_out_becomes_a_Nexus_error` | Integration | Failed | Passed |
| `NetworkTimeoutTests.A_Nexus_api_call_the_caller_cancels_stays_a_cancellation` | Integration | Passed (guard) | Passed |
| `NetworkTimeoutTests.A_download_whose_server_never_answers_becomes_a_download_error` | Integration | Failed | Passed |
| `NetworkTimeoutTests.A_release_list_time_out_becomes_a_release_error` | Integration | Failed | Passed |
| `NetworkTimeoutTests.A_release_list_over_the_limit_is_refused_even_without_a_length_header` | Integration | Failed | Passed |
| `DownloadQueueTests.A_time_out_is_retried_not_shown_as_cancelled` | Integration | Failed | Passed |
| `DownloadQueueTests.The_queue_keeps_working_after_an_unexpected_error` | Integration | Failed | Passed |
| `FrameworkDownloadTests.A_release_list_that_times_out_says_so_instead_of_closing_the_app`, `A_download_that_times_out_says_so_and_nothing_is_checked` | Desktop | Failed | Passed |
| `LifecycleFlowTests.An_update_check_that_times_out_says_so_instead_of_closing_the_app` | Desktop | Failed | Passed |

## BUG-029 Single instance

| Test | Project | Before-run 47429969663 | After-run 47431119013 |
|---|---|---|---|
| `InstanceLockTests.Second_lock_on_the_same_data_folder_is_refused` | Integration | Failed | Passed |
| `InstanceLockTests.Lock_is_free_again_once_the_owner_releases_it`, `Different_data_folders_do_not_block_each_other` | Integration | Passed (placeholder) | Passed |
| `ConcurrentRecoveryTests.Recovery_skips_a_game_another_window_is_changing_and_says_so` | Integration | Failed | Passed |
| `ConcurrentRecoveryTests.Orphan_sweep_leaves_a_live_change_of_another_window_running` | Integration | Failed | Passed |
| `StartupGateTests` (4 hand-over cases) | Desktop | Failed | Passed |
| `StartupGateTests.The_first_copy_owns_the_data_folder_and_sends_nothing` | Desktop | Passed (placeholder) | Passed |
| `PendingLinksTests` (3 cases) | Desktop | Failed | Passed |

Not covered by an automated test: the `App.xaml.cs` wiring with two real processes (not verified).

## BUG-034 Confirm profile deletion

- Before: [Windows run 47417142216](https://github.com/Agent690/ObsidianMM/actions/runs/47417142216) failed in `Delete_requires_confirmation_and_keeps_profile_on_cancel` and all three `Row_buttons_have_an_explicit_automation_name` cases for the expected reasons.
- Local XML inspection confirmed 13 named row actions across the three views. The Windows command is `dotnet test ObsidianMM.slnx --configuration Release --no-build --logger "trx" --logger "console;verbosity=detailed" --results-directory TestResults`. The first fix run [47418200205](https://github.com/Agent690/ObsidianMM/actions/runs/47418200205) found an existing test that still required the snapshot confirmation button to be declared inline. The assertion now checks the button rendered by the shared template and its danger style. The [corrected Windows run 47419573429](https://github.com/Agent690/ObsidianMM/actions/runs/47419573429) passed 1,390 tests (238 Core, 326 Desktop, 826 Integration), startup self-check, screenshot rendering, and packaging checks. Tests use fixtures. Interactive confirmation on an owner PC was not verified.

## Security council follow-up: MSIX bundles

- Regression case adds the inert path `Mod\package.MSIXBUNDLE` to `FileTypePolicyTests.Installers_and_scripts_are_blocked`.
- Source inspection confirms the original policy fell through to data. The Windows PR run verifies the regression case using `dotnet test ObsidianMM.slnx --configuration Release --no-build --logger "trx" --logger "console;verbosity=detailed" --results-directory TestResults`.

## Security council fixes

- Regression coverage includes the layout provenance label, import without shared-rule writes, external link confirmation and dismissal, exact download hosts, archive short-name patterns, reserved names and shell- or disk-launching extensions.
- Local Core command: `dotnet test tests/ObsidianMM.Core.Tests/ObsidianMM.Core.Tests.csproj -c Release -p:RestoreLockedMode=true`. All 237 passed.
- Local WPF cross-build: `dotnet build tests/ObsidianMM.Desktop.Tests/ObsidianMM.Desktop.Tests.csproj -c Release -p:EnableWindowsTargeting=true -p:RestoreLockedMode=true`. The application and Desktop tests built with no warnings or errors.
- Local integration command: `dotnet test tests/ObsidianMM.Integration.Tests/ObsidianMM.Integration.Tests.csproj -c Release -p:RestoreLockedMode=true --filter 'FullyQualifiedName~Classification.ClassifierTests|FullyQualifiedName~Only_https_nexus_hosts|FullyQualifiedName~FrameworkReleasesTests|FullyQualifiedName~ResourceKeyTests'`. All 53 passed after preserving the older-layout refusal wording required by the existing test.
- Windows CI commands included `dotnet build ObsidianMM.slnx --configuration Release --no-restore` and `dotnet test ObsidianMM.slnx --configuration Release --no-build --logger "trx" --logger "console;verbosity=detailed" --results-directory TestResults`.
- [PR CI at `135a9a0`](https://github.com/Agent690/ObsidianMM/actions/runs/47390876900) and [main CI at `c9b922b`](https://github.com/Agent690/ObsidianMM/actions/runs/47392536418) passed 237 Core, 325 Desktop and 822 Integration tests. Startup self-check exited 0. Both runs also passed formatting, screenshot rendering, developer tooling, secret and dependency scans, and ZIP, Setup and MSI lifecycle checks.
- CI uses synthetic fixtures and mocked provider requests. Production signing and S10 verification on a consumer Windows PC and in game remain pending.

## BUG-023 Check and launch spacing (PR #122)

Branch `fix/bug-023-diagnostics-spacing` from `main` at 97fbda5. Evidence: [tdd/bug-023.tdd.md](tdd/bug-023.tdd.md).

| Test | Before (run 47367925569) | After (run 47369055814) |
|---|---|---|
| `DiagnosticsPagesTests.The_launch_status_line_is_shown_only_once_there_is_something_to_say` | **FAIL** | PASS |
| `BackupsDiagnosticsXamlTests.The_launch_status_line_takes_no_space_until_it_has_text` | **FAIL** | PASS |

Totals after: Core 222, Desktop 323, Integration 819, all three jobs green, startup self-check exit code 0.

## Archive worker sandbox (PR #116)

Branch `feature/archive-worker-sandbox` from `main` at 9288292.

| Test | Before (run 47343865105) | After (run 47345184006) |
|---|---|---|
| `WorkerSandboxTests.A_low_integrity_token_writes_only_where_low_writes_are_allowed_and_can_still_read` | **FAIL** | PASS |
| `WorkerSandboxTests.ObsidianMM_itself_is_not_low_integrity` | **FAIL** | PASS |
| `WorkerSandboxTests.The_worker_job_has_its_limits` | **FAIL** | PASS |
| `WorkerSandboxTests.Closing_the_job_ends_the_worker` | **FAIL** | PASS |
| `WorkerSandboxTests.A_worker_in_the_job_cannot_start_another_program` (control outside the job passes in both) | **FAIL** | PASS |
| `ArchiveStagerSandboxHookTests.The_hook_runs_after_the_staging_lease_and_before_anything_is_unpacked` | **FAIL** | PASS |
| `ArchiveStagerSandboxHookTests.A_hook_that_refuses_stops_the_check_and_leaves_nothing` | **FAIL** | PASS |
| Harness: the UE4SS fixture is checked and installed through the sandboxed worker (`frameworks-3-ue4ss-installed.png`) | n/a | PASS |

Totals after: Core 222, Desktop 322, Integration 818, all three jobs green, startup self-check exit code 0.

## Framework download (PR #114)

Branch `feature/framework-download` from `main` at 919ba2a.

| Test | Before (run 47335246487) | After (run 47336418389) |
|---|---|---|
| `FrameworkReleasesTests.The_wukong_profile_names_each_frameworks_official_repository_and_asset` | **FAIL** | PASS |
| `FrameworkReleasesTests.Only_stable_releases_with_the_frameworks_own_asset_are_listed` | **FAIL** | PASS |
| `FrameworkReleasesTests.An_asset_served_from_anywhere_but_the_repositorys_release_address_is_not_offered` (guard) | PASS | PASS |
| `FrameworkReleasesTests.A_framework_without_an_official_repository_offers_no_downloads` (guard) | PASS | PASS |
| `FrameworkReleasesTests.Github_refusing_the_request_is_explained` | **FAIL** | PASS |
| `FrameworkReleasesTests.A_download_that_matches_githubs_checksum_is_kept_and_returned` | **FAIL** | PASS |
| `FrameworkReleasesTests.A_download_that_does_not_match_githubs_checksum_is_deleted_and_refused` | **FAIL** | PASS |
| `FrameworkReleasesTests.A_release_without_a_published_checksum_is_never_downloaded` | **FAIL** | PASS |
| `FrameworkReleasesTests.A_file_larger_than_the_limit_is_refused` | **FAIL** | PASS |
| `FrameworkDownloadTests` (Desktop, 7; 2 guards pass before) | **FAIL** ×5 | PASS |
| `FrameworkDownloadXamlTests` (3 cases) | **FAIL** ×3 | PASS |

Totals after: Core 222, Desktop 317, Integration 816, all three jobs green, startup self-check exit code 0. Not verified:
the real GitHub API, its asset names and digests (no API access from this session; no network in the harness).

## U03 Overview

Validate the existing active game, profile, verification status, launch and backup settings, summary and next-step commands against synthetic fixtures. The Quick actions card spans the page before adding the first game.

- `git diff --check` and XAML parsing with binding and resource checks passed locally.
- Windows CI runs locked restore, Release build, format verification and the test suite. The existing screenshot harness (`--screenshots`) records `overview-no-game.png`, `overview-1-game.png`, `cyan-overview-1000x700-narrow.png` and `overview-1280x900-large-interface.png`.
- [Windows CI on `f95dea7`](https://github.com/Agent690/ObsidianMM/actions/runs/47186754477) passed 1,217 tests (Core 209, Desktop 261, Integration 747), startup self-check, documentation and packaging.
- Compared the standard, narrow, largest interface size and no-game [Windows screenshots](https://github.com/Agent690/ObsidianMM/actions/runs/47186754477/artifacts/15766497232). Quick actions, game details and launch controls fit horizontally. Summary tiles scroll vertically when needed. The shared top-bar verification chip is still clipped in the narrow layout, as in the baseline. No real games or saves were used.

## S08 branding and Obsidian Pro

Branch `stabilization/s08-obsidian-pro` from `4fa9e62`.

- Before implementation, `dotnet test tests/ObsidianMM.Core.Tests -p:NuGetAudit=false --filter FullyQualifiedName~Contains_eight_themes_with_cyan_as_default` failed because the catalog listed seven themes.
- The catalog contrast suite covers all eight themes. New tests check Obsidian Pro's primary action and hover contrast, retained cyan focus, and the original themes' primary button colours.
- The shared ICO contains 16, 20, 24, 32, 40, 48, 64, 128 and 256 px frames. Both installer formats use that asset through the release scripts.
- Linux commands: `dotnet restore ObsidianMM.slnx --locked-mode -p:EnableWindowsTargeting=true -p:NuGetAudit=false`, `dotnet build ObsidianMM.slnx -c Release --no-restore -p:EnableWindowsTargeting=true`, `dotnet test tests/ObsidianMM.Core.Tests -c Release --no-build`, `dotnet test tests/ObsidianMM.Integration.Tests -c Release --no-build` and `dotnet format ObsidianMM.slnx --verify-no-changes --no-restore`. The cross-build had zero warnings or errors. Core 209 and Integration 747 passed, and formatting passed.
- [Windows CI](https://github.com/Agent690/ObsidianMM/actions/runs/47140244795) for implementation `d0a854d` passed Core 209, Desktop 261, Integration 747, startup self-check, scans and EXE/MSI installer checks. Four package/SBOM checksums matched. All nine source icon frames were found byte-for-byte in the app EXE, setup EXE and MSI.
- [Windows screenshot artifact](https://github.com/Agent690/ObsidianMM/actions/runs/47140244795/artifacts/15745217021): checked the Obsidian Pro Overview and control gallery for the cyan focus, gold primary button with dark text and new sidebar icon. The screenshots use fixture data.

## S10 partial Wukong smoke-test evidence

- Owner diagnostics dated 2026-12-04 record Windows x64 build `26300` and Steam Wukong build `21393610`. The report records per-PC game verification, mod installs, profile switches, undo, verified save snapshots and refused mod changes while the game was running.
- The exact ObsidianMM commit and an in-game mod load are unconfirmed. S10 remains on HOLD for those results and for clean installer and upgrade checks on supported consumer Windows configurations. U13 requires separate display-scaling notes and two `--measure` JSON reports.

## S09 reference-PC measurement

[Post-merge Windows CI](https://github.com/Agent690/ObsidianMM/actions/runs/47148076772) on `8ae79c3` passed 1,217 tests, startup self-check and packaging checks. The two CI measurements recorded search maxima of 68.3 and 71.5 ms for 10,000 records, first render in 1,053–1,082 ms, a 119.4–119.8 MB working set, and theme switch maxima of 19.2–20.7 ms. Idle CPU was reported as 0% in both runs.

The [Windows x64 CI artifact](https://github.com/Agent690/ObsidianMM/actions/runs/47148076772/artifacts/15748142310) contains `ObsidianMM-x64.zip` from that commit. This build is unsigned. In the extracted application folder on the reference Windows PC, run this from PowerShell once a build is cleared for use on that PC:

```powershell
$report = Join-Path $env:TEMP ("ObsidianMM-measure-{0}.json" -f (Get-Date -Format 'yyyyMMdd-HHmmss-fff'))
$arguments = '--measure "{0}"' -f $report
$process = Start-Process -FilePath (Join-Path $PWD.Path 'ObsidianMM.exe') -ArgumentList $arguments -Wait -PassThru
if ($process.ExitCode -ne 0 -or -not (Test-Path -LiteralPath $report)) {
    throw "ObsidianMM measurement failed (exit $($process.ExitCode))."
}
Get-Content -LiteralPath $report
```

The probe uses a separate temporary profile and 10,000 synthetic mod records. Record the build commit, Windows edition and build, CPU, RAM, and the JSON results in this matrix. Check `search.searchMaxMs` against the 200 ms target and record first render, memory, idle CPU and theme switch timings. CI measurements are recorded separately from the reference-PC result.


### Owner's reference PC, build 19 (2026-12-19)

Run by Claude on the owner's PC with the owner's approval ("Safe run only", 2026-12-19): a script in Downloads started the installed app twice with `--measure`, which uses its own temporary profile and 10,000 synthetic records. No game, mod or save was touched.

- **Build:** installed `ObsidianMM.exe`, product version `0.1.0-prealpha+38fe55d0f7bf` (build 19, main at `38fe55d`), per-user install under `%LOCALAPPDATA%\Programs\ObsidianMM`.
- **PC:** Windows NT 10.0.26300.0, 12 logical processors, primary display 2560 × 1440. CPU model, RAM and display scaling: not recorded by the probe.

| Measure | Target | Run 1 | Run 2 |
|---|---|---|---|
| First render (ms) | < 3,000 | 2,166 | 1,060 |
| Working set (MB) | < 300 | 147.2 | 128.3 |
| Average idle CPU, % of one core / of machine | < 1% of machine | 0 / 0 | 0 / 0 |
| Slowest theme switch (ms) | < 500 | 16.1 | 12.0 |
| Search maximum, 10,000 records (ms) | < 200 | 41.7 | 37.9 |
| Open My Mods with 10,000 records (ms) | — | 2,363.5 | 1,977.1 |

All five targets met in both runs.

- **Idle diagnostics (BUG-028):** run 2 is a clean idle reading: 0.16% of one core while shown, 0% minimised, 15.6 ms on the UI thread, no layout passes. Run 1 is not clean: it logged 177 input operations and 2,466 send operations, and a "Choose the game's install folder" dialog was open over the window during the run. That dialog is only opened by the Games page's add-folder command (`GamesViewModel.cs:392`), not by the probe, so it was probably a click landing on the window; not verified. Run 1's diagnostic figures (17.55% shown, 8.29% minimised) reflect that activity. The owner's earlier report of 23–46% of a core at idle did not reproduce in either run's average.
- **Not covered:** the reference-PC display-scale walk-through in U13 (ten pages at 100–200% scaling) is separate and still pending.

## U06 Games

- Before the change the four cases in `GamesViewXamlTests` failed locally at `0425068`. The test-only commit is also in [Windows CI](https://github.com/Agent690/ObsidianMM/actions/runs/47188654478).
- `dotnet build tests/ObsidianMM.Desktop.Tests/ObsidianMM.Desktop.Tests.csproj -c Release -p:EnableWindowsTargeting=true -p:RestoreLockedMode=true` cross-built the WPF app and desktop tests on Linux with zero warnings and errors.
- `dotnet test tests/ObsidianMM.Integration.Tests/ObsidianMM.Integration.Tests.csproj -c Release -p:RestoreLockedMode=true --filter 'FullyQualifiedName~XamlTests|FullyQualifiedName~ResourceKeyTests'` passed 96 tests locally.
- [Windows CI on `fee0870`](https://github.com/Agent690/ObsidianMM/actions/runs/47189107027) passed all 1,223 tests (Core 209, Desktop 263, Integration 751), startup self-check and packaging. Path-action tests use fixture folders and an Explorer and clipboard test double. Manual clipboard and Explorer interaction was not tested.
- Reviewed the [four Games screenshots](https://github.com/Agent690/ObsidianMM/actions/runs/47189107027/artifacts/15768750333). Long fixture paths truncate, and card actions remain visible at the 1000-pixel width. The shared top-bar verification label still clips at that width, matching the prior UI baseline.

## Save recovery lifecycle

Branch `fix/save-recovery-lifecycle` from `f1991f6`.

- Linux SDK: `dotnet restore ObsidianMM.slnx --locked-mode -p:EnableWindowsTargeting=true -p:NuGetAudit=false`, `dotnet build ObsidianMM.slnx -c Release --no-restore -p:EnableWindowsTargeting=true`, `dotnet test tests/ObsidianMM.Core.Tests -c Release --no-build`, `dotnet test tests/ObsidianMM.Integration.Tests -c Release --no-build` and `dotnet format ObsidianMM.slnx --verify-no-changes --no-restore`. The cross-build passed with zero warnings or errors. Core 207 and Integration 736 passed. A separate Linux process was refused while the file lease was held, then acquired the same lock after the holder exited.

- Before the fix, both fixtures failed when run with `dotnet test tests/ObsidianMM.Integration.Tests -p:NuGetAudit=false --filter 'FullyQualifiedName~An_unfinished_restore_preserves_its_record_and_snapshots|FullyQualifiedName~A_second_service_cannot_delete_a_snapshot_during_restore'`.
- `SaveBackupTests` exercises protected snapshots, lock contention between independent service instances, invalid recovery records, returning to the pre-restore snapshot, and refusal when it lacks an affected save location. `DiagnosticsPagesTests` covers explicit snapshot deletion confirmation.
- [Windows CI 47119529265](https://github.com/Agent690/ObsidianMM/actions/runs/47119529265) passed on implementation commit `08043fa`: Core 207, Desktop 250, Integration 736, startup self-check exit 0, UI screenshots, scans and installer checks.

**Baseline:** run **46617634522** on `main` at 521b14e, Windows (GitHub `windows-latest`, build 26100):

| Check | Result |
|---|---|
| Build | 0 warnings / 0 errors (`TreatWarningsAsErrors`); `dotnet format --verify-no-changes` passes |
| Tests | **868 passed / 0 failed / 0 skipped**: Integration 529, Core 188, Desktop 151 |
| `--self-check` | Exit code 0 |
| Release candidate | gitleaks reports no leaks; no vulnerable packages; 12 licensed components; zip and clean-install test all PASS |
| Installer | Install, files, shortcuts, Apps entry, self-check, real start, upgrade and uninstall all PASS |
| `--measure` | Startup 737–741 ms, working set 111.5 MB (CI runner, not reference hardware) |

## Compatibility check (PR #113)

Branch `feature/compatibility-check` from `main` at 919ba2a.

| Test | Before (run 47328783047) | After (run 47331740213) |
|---|---|---|
| `CompatibilityModelTests` (Core, 5) | **FAIL** ×5 | PASS |
| `CompatibilityCheckerTests.A_mod_confirmed_on_this_build_is_ok_and_one_never_checked_is_not_confirmed` | **FAIL** | PASS |
| `CompatibilityCheckerTests.A_game_update_turns_a_confirmation_into_a_warning` | **FAIL** | PASS |
| `CompatibilityCheckerTests.A_mod_marked_as_not_working_is_a_warning_and_a_doctor_finding` | **FAIL** | PASS |
| `CompatibilityCheckerTests.Without_a_verified_build_the_build_is_not_known` | **FAIL** | PASS |
| `CompatibilityCheckerTests.A_framework_mod_shows_its_framework_and_is_blocked_without_it` | **FAIL** | PASS |
| `CompatibilityCheckerTests.A_declared_requirement_that_is_not_installed_blocks_the_mod` | **FAIL** | PASS |
| `CompatibilityCheckerTests.A_plain_mod_needs_nothing` | **FAIL** | PASS |
| `CompatibilityCheckerTests.Files_are_checked_only_when_asked_and_missing_ones_block_the_mod` | **FAIL** | PASS |
| `CompatibilityCheckerTests.Framework_versions_confirmed_on_this_build_are_known_good` | **FAIL** | PASS |
| `CompatibilityCheckerTests.An_archive_about_to_be_installed_is_compared_with_the_confirmed_framework_versions` | **FAIL** | PASS |
| `CompatibilityCheckerTests.The_store_names_versions_confirmed_on_a_build_and_uninstall_removes_their_notes` | **FAIL** | PASS |
| `CompatibilityCheckerTests.This_pc_is_checked_for_windows_the_verification_check_and_free_space` | **FAIL** | PASS |
| `CompatibilityCheckerTests.Problems_with_this_pc_are_reported_with_what_to_do` | **FAIL** | PASS |
| `CompatibilityCheckerTests.A_framework_version_that_is_not_the_confirmed_one_is_a_doctor_finding` | **FAIL** | PASS |
| `CompatibilityCheckerTests.The_check_changes_nothing` (guard) | PASS | PASS |
| `CompatibilityViewTests` (Desktop, 9) | **FAIL** ×9 | PASS |
| `CompatibilityXamlTests` (Integration, 6) | **FAIL** ×6 | PASS |
| Harness: Check compatibility shows a summary, this PC and a level on each row (`mymods-18-compatibility.png`) | n/a (new) | PASS |
| Harness: the details pane lists the mod's checks (`mymods-19-compatibility-details.png`) | n/a (new) | PASS |

After the before-run, four integration tests kept the confirmed framework version disabled instead of uninstalling it:
uninstall deletes a registration's compatibility notes by design (`SqliteModRepository.RemoveInstalled`). The
store test was renamed and now also asserts that. No assertion was weakened. Totals after: Core 222, Desktop 310,
Integration 804, all three jobs green, startup self-check exit code 0.

## Obsidian Glass V2: U05 Safety UX (PR #107)

Branch `ui/u05-safety` from `main` after #101 and #105.

| Test | Before (run 47197924199) | After (run 47200447095) |
|---|---|---|
| `SafetyConfirmationTests.An_uninstall_says_what_is_removed_and_backed_up_first` | **FAIL** | PASS |
| `SafetyConfirmationTests.An_install_that_overwrites_nothing_has_nothing_to_back_up` | **FAIL** | PASS |
| `SafetyConfirmationTests.An_update_only_registers_the_new_version` | **FAIL** | PASS |
| `SafetyConfirmationTests.A_profile_switch_names_the_profile_that_becomes_active` | **FAIL** | PASS |
| `SafetyConfirmationTests.A_blocked_change_says_what_happened_what_it_means_and_what_to_do` | **FAIL** | PASS |
| `SafetyConfirmationTests.A_change_where_every_mod_is_left_alone_is_refused_with_its_reason` | **FAIL** | PASS |
| `SafetyConfirmationTests.A_dry_run_install_is_refused_and_says_nothing_was_installed` | **FAIL** | PASS |
| `SafetyConfirmationTests.A_restore_says_which_saves_change_and_that_the_current_saves_are_kept_first` | **FAIL** | PASS |
| `SafetyConfirmationTests.A_restore_with_problems_is_refused_and_leaves_the_saves_alone` | **FAIL** | PASS |
| `SafetyConfirmationTests.My_mods_shows_the_confirmation_for_its_pending_plan_and_clears_it_on_cancel` | **FAIL** | PASS |
| `SafetyConfirmationXamlTests.Each_flow_shows_the_safety_confirmation` (3) | **FAIL** ×3 | PASS |
| `SafetyConfirmationXamlTests.The_confirmation_template_shows_changes_checks_backup_and_a_refusal_banner` | **FAIL** | PASS |
| Harness: the uninstall plan shows a ready confirmation with its backup (`mymods-17-plan-bar.png`) | n/a (new) | PASS |

One test changed after the before-run: the install section's DataContext is already `Install`, so the expected binding
is `{Binding Confirmation}`, not `{Binding Install.Confirmation}` (which could never bind). Run 47199078249 failed
`ControlLibraryXamlTests.Each_control_has_a_default_theme_style(ctl:Banner)` because of my change; fixed, not weakened.
Totals after: Core 209, Desktop 283, Integration 778, all three jobs green, startup self-check exit code 0.

## U08 Frameworks and Profiles

- Reviewed U05 at merge `a45bd22`. The confirmation template describes existing plans. The install and lifecycle commands still enforce the preview, code consent and rechecks. [U05 head CI](https://github.com/Agent690/ObsidianMM/actions/runs/47201730445) passed.
- Both new XAML checks failed locally on the baseline `a0d4a22`. Local command: `dotnet test tests/ObsidianMM.Integration.Tests/ObsidianMM.Integration.Tests.csproj -c Release -p:RestoreLockedMode=true --filter 'FullyQualifiedName~XamlTests|FullyQualifiedName~ResourceKeyTests'`.
- Windows CI exercises the code-consent guard and verifies that the active profile only changes after the fixture plan is applied. Browser tests check the built-in URL allowlist without opening external sites.
- The screenshot harness covers framework consent with Install disabled, the installed framework, and profile preview and narrow layouts. It uses synthetic game fixtures.

### Profiles primary action

| State | Expected primary action |
|---|---|
| Normal profile | New profile |
| Test profile | Preview return |

The XAML regression covers both modes and the row-level switch style. The Windows harness captures both states and checks that returning from a test profile still opens the plan. [Windows verification](https://github.com/Agent690/ObsidianMM/actions/workflows/ci.yml?query=branch%3Aui%2Fprofiles-primary-action)


## U09 Backups and Diagnostics

- Both U09 XAML tests failed locally before implementation at `5c0a724`. [Baseline Windows CI](https://github.com/Agent690/ObsidianMM/actions/runs/47298695360) was superseded by the implementation push.
- Local build command: `dotnet build tests/ObsidianMM.Desktop.Tests/ObsidianMM.Desktop.Tests.csproj -c Release -p:EnableWindowsTargeting=true -p:RestoreLockedMode=true`.
- Local test command: `dotnet test tests/ObsidianMM.Integration.Tests/ObsidianMM.Integration.Tests.csproj -c Release -p:RestoreLockedMode=true --filter 'FullyQualifiedName~XamlTests|FullyQualifiedName~ResourceKeyTests|FullyQualifiedName~SaveBackupTests'`.
- Windows fixtures check narrow restore action visibility and a Mod Doctor blocker on a changed temporary fixture mod file. Tests check the grouped order, existing actions and distinct recovery wording.
- The local cross-build passed with zero warnings and errors, and all 151 focused integration checks passed.
- [Windows CI on `f2c59df`](https://github.com/Agent690/ObsidianMM/actions/runs/47299402580) passed 1,283 tests (Core 209, Desktop 292, Integration 782), startup self-check, documentation and packaging.
- Reviewed the [Windows screenshots](https://github.com/Agent690/ObsidianMM/actions/runs/47299402580/artifacts/15824202742). Restore and Cancel remain visible at 1,000 × 700 while the details scroll. The diagnostic fixture shows the blocker, evidence and next action above notes. The shared top-bar status still clips at narrow widths. No live games or saves were used.

## U12 Theme consistency

- On the local baseline at `ab980cf`, the new primary hover test failed on Crimson Shadow at 3.81:1, with the other seven themes passing.
- Local command: `dotnet test tests/ObsidianMM.Core.Tests/ObsidianMM.Core.Tests.csproj -c Release -p:RestoreLockedMode=true --filter FullyQualifiedName~ThemeCatalogTests`. All 24 passed, and a subsequent run of the full Core suite passed all 217 tests. The Crimson Shadow button measured 4.97:1 normally and 7.05:1 on hover.
- The local desktop cross-build passed with zero warnings and errors, and all 124 focused integration checks passed. Across the palettes, the lowest measured accent text contrast was 4.65:1 and the lowest focus contrast was 3.18:1.
- Windows tests measure the actual WPF brush colors on Canvas, Secondary, Panel, Elevated and Glass in both effects modes. The test covers enabled semantic text at 4.5:1, focus at 3:1, and the normal and hover primary fills. Global WCAG conformance and disabled state contrast are outside this check.
- The first Windows run passed 1,299 of 1,300 tests. Its only failure expected Crimson Shadow to keep the old light hover fill. The existing exact-color assertion now expects the darker fill for Crimson and retains its original expectations for the other themes. [Windows test results](https://github.com/Agent690/ObsidianMM/actions/runs/47302563544/artifacts/15824574114).
- [Windows CI on `ceaf14e`](https://github.com/Agent690/ObsidianMM/actions/runs/47303761314) passed all 1,300 tests (Core 217, Desktop 300, Integration 783), startup self-check, developer tools and release-candidate packaging. All eight WPF contrast cases and seven original-theme hover assertions passed.
- Compared the [merged U09 screenshots](https://github.com/Agent690/ObsidianMM/actions/runs/47301744664/artifacts/15824373725) with the [U12 screenshots](https://github.com/Agent690/ObsidianMM/actions/runs/47303761314/artifacts/15824943056). Compared pixels across nine gallery images and 90 page captures, and visually inspected all eight 100% galleries and sampled Crimson Shadow and Phantom Blood pages. Only Crimson Shadow and Phantom Blood changed in the gallery. The page captures had identical names and dimensions. Fixture paths and timestamps also differ between runs.
- Captures show static states. Hover and focus contrast were checked by automated tests.

## U13 DPI and performance

- Baseline `31ec12c`. The screenshot-only commit `fb6095b` reproduced the clipped header and switchers in the extended DPI fixture. The old header width assertion did not detect the overlap. [Before screenshots](https://github.com/Agent690/ObsidianMM/actions/runs/47308004298/artifacts/15828401857).
- Before the shell change, the two [main-branch CI performance samples](https://github.com/Agent690/ObsidianMM/actions/runs/47306958493/job/144952321202) measured 878–936 ms first render, 120.0–120.5 MB working set, 0% reported idle CPU, 15.1–15.4 ms maximum theme switch and 35.9–42.4 ms maximum search on 10,000 synthetic records.
- Linux locked Release cross-build of the WPF project: `dotnet build src/ObsidianMM.Desktop/ObsidianMM.Desktop.csproj -c Release -p:EnableWindowsTargeting=true -p:RestoreLockedMode=true`. The build passed with zero warnings or errors. All 124 focused checks passed using `dotnet test tests/ObsidianMM.Integration.Tests/ObsidianMM.Integration.Tests.csproj -c Release -p:RestoreLockedMode=true --filter 'FullyQualifiedName~XamlTests|FullyQualifiedName~ResourceKeyTests'`.
- The Windows CI screenshot harness (`ObsidianMM.exe --screenshots <absolute-folder>`) exercises ten fixture pages at 1280 × 720 client pixels and 100%, 125%, 150%, 175% and 200% simulated display scaling. It also captures 200% display scaling with maximum app Size (150%), four overlays at that combination, and Overview at 1920 × 1080 and 2560 × 1440. The script lays out at physical pixels divided by the simulated DPI scale and then rasterizes at that DPI. It checks shell actions, status, page host and visible overlay bounds. The DPI matrix also checks at least 32 DIPs of usable page-body height.
- [Windows CI on `fa20823`](https://github.com/Agent690/ObsidianMM/actions/runs/47310655932) passed 1,301 tests (Core 217, Desktop 301, Integration 783), startup self-check, developer tools, and release-candidate packaging. The Desktop total includes a test of the compact header threshold after applying app Size.
- Compared filenames and dimensions for all 66 before and after DPI captures. Reviewed all ten pages and four overlays at 200% display scaling with 150% app Size, and Overview at the other scales and larger client sizes. The game/profile, verification status, search and Tasks controls fit, and the page viewport stays visible. At the tightest setting, the page body and switcher lists still require vertical scrolling. [After screenshots](https://github.com/Agent690/ObsidianMM/actions/runs/47310655932/artifacts/15829875464).
- Two patched `--measure` runs recorded first render in 843–844 ms, 117.3–117.5 MB working set, 0% reported idle CPU, 14.1 ms maximum theme switch and 49.6–51.8 ms maximum search on 10,000 synthetic records. [Windows runner measurements](https://github.com/Agent690/ObsidianMM/actions/runs/47310655932/job/144964913141).
- **Reference Windows PC, pending.** Record Windows edition and build, CPU and RAM, monitor resolution and work area, window client size, display scaling, app Size and the tested commit. At Windows display scales of 100%, 125%, 150%, 175% and 200%, check the ten pages and tab through the game/profile selectors, search, Tasks and status at the available work area. Include 1280 × 720 when available and a 200% display test with 150% app Size. Check that narrow content scrolls, focus stays visible, Ctrl+K opens the palette, Esc closes overlays and a fixture-backed safety plan keeps its decision and Cancel reachable.
- Run the [S09 measurement command](#s09-reference-pc-measurement) twice from the current approved Windows build. Record first render (<3 s warm), working set (<300 MB), average idle CPU (<1% of the machine), slowest theme switch (<500 ms), and 10,000-record search maximum (<200 ms). CI timing and synthetic DPI captures supplement the owner’s physical display and hardware evidence.

## Obsidian Glass V2: U04 My Mods list (PR #101)

Branch `ui/u04-mymods` from `main` at 8ae79c3.

| Test | Before (run 47149589523) | After (run 47154389689) |
|---|---|---|
| `MyModsListTests.Selecting_rows_counts_them_for_the_bulk_bar_and_clear_unselects_them` | **FAIL** | PASS |
| `MyModsListTests.Select_all_selects_only_the_rows_shown` | **FAIL** | PASS |
| `MyModsListTests.Enter_opens_details_and_space_selects_the_focused_row` | **FAIL** | PASS |
| `MyModsListTests.Delete_prepares_the_uninstall_plan_and_removes_nothing` | **FAIL** | PASS |
| `MyModsListTests.Keyboard_commands_need_a_row` | **FAIL** | PASS |
| `MyModsListXamlTests.The_list_is_a_virtualized_list_box_with_a_focused_row` (5) | **FAIL** ×5 | PASS |
| `MyModsListXamlTests.Keys_act_on_the_focused_row` (3) | **FAIL** ×3 | PASS |
| `MyModsListXamlTests.The_headers_and_the_bulk_bar_are_above_the_list` (4) | **FAIL** ×4 | PASS |
| `MyModsListXamlTests.The_bulk_bar_shows_only_while_mods_are_selected` | **FAIL** | PASS |
| `MyModsListXamlTests.Uninstall_in_the_right_click_menu_is_the_danger_item` | **FAIL** | PASS |
| `MyModsListXamlTests.The_plan_bar_is_pinned_at_the_bottom_outside_the_scrolling_page` | **FAIL** | PASS |
| Harness: Delete on a row prepares its uninstall plan (`mymods-17-plan-bar.png`) | n/a (new) | PASS |

Totals after: Core 209, Desktop 266, Integration 762, all three jobs green, startup self-check exit code 0.
Screenshots `mymods-16-selection.png` and `mymods-17-plan-bar.png` read.

## Obsidian Glass V2: U11 Task Center (PR #98)

Branch `ui/u11-task-center`, built on `ui/u02-shell` (#97, merged as f1991f6); main merged in.

| Test | Before | After (run 47116874258) |
|---|---|---|
| `TaskCenterTests.Downloads_are_grouped_into_active_queued_completed_and_failed` | **FAIL** (run 47113149516) | PASS |
| `TaskCenterTests.Choosing_a_tab_shows_its_tasks_with_their_state_and_reason` | **FAIL** (47113149516) | PASS |
| `TaskCenterTests.Cancel_and_retry_go_to_the_download_queue_and_only_where_they_apply` | **FAIL** (47113149516) | PASS |
| `TaskCenterTests.A_change_being_applied_on_my_mods_is_an_active_task_while_it_runs` | **FAIL** (47113149516) | PASS |
| `TaskCenterTests.Each_tab_says_when_it_is_empty` | **FAIL** (47113149516) | PASS |
| `TaskCenterTests.The_drawer_is_closed_until_opened_and_the_tasks_button_shows_the_running_count` | **FAIL** (47113149516) | PASS |
| `TaskCenterTests.Without_running_tasks_the_button_just_says_tasks` | **FAIL** (47113149516) | PASS |
| `TaskCenterXamlTests.The_task_center_is_in_the_window` (10 cases) | **FAIL** ×10 (47113149516) | PASS |
| `TaskCenterXamlTests.The_task_center_offers_no_pause_because_the_queue_has_none` | PASS (already true) | PASS |
| Harness `CheckTopBarFits` (every 1280-wide screenshot at the default size) | **FAIL**: screenshot step exits 0xE0434352 (run 47115878974) | PASS |

Totals after: Core 207, Desktop 256, Integration 741, all three jobs green, startup self-check exit code 0.
Screenshot `task-center.png` read before and after the top-bar fix.

## U07 Nexus and Downloads

- Both `NexusDownloadsXamlTests` checks failed locally on the test-only commit `4de048e`. [Baseline Windows CI](https://github.com/Agent690/ObsidianMM/actions/runs/47191612859) was superseded by the implementation push.
- `dotnet test tests/ObsidianMM.Integration.Tests/ObsidianMM.Integration.Tests.csproj -c Release -p:RestoreLockedMode=true --filter 'FullyQualifiedName~XamlTests|FullyQualifiedName~ResourceKeyTests|FullyQualifiedName~DownloadQueueTests'` passed 109 tests locally.
- `dotnet build tests/ObsidianMM.Desktop.Tests/ObsidianMM.Desktop.Tests.csproj -c Release -p:EnableWindowsTargeting=true -p:RestoreLockedMode=true` cross-built successfully on Linux.
- Desktop tests use mocked Nexus and browser services. The screenshot harness uses a simulated running download and expired link. It does not start a download or contact Nexus Mods.
- [Final Windows CI on `77488a6`](https://github.com/Agent690/ObsidianMM/actions/runs/47193703508) passed 1,229 tests (Core 209, Desktop 267, Integration 753), startup self-check and packaging. [Final screenshots](https://github.com/Agent690/ObsidianMM/actions/runs/47193703508/artifacts/15769671171) show the browser fallback, 25% progress, and an expired row with no inactive actions. At narrow widths the existing shared top-bar verification chip still clips.

## Obsidian Glass V2: U02 shell frame (PR #97)

Branch `ui/u02-shell`, built on `ui/u01-controls` (#96).

| Test | Before (run 47107343995) | After (run 47108640492) |
|---|---|---|
| `ShellFrameTests.The_sidebar_collapses_to_icons_below_1100_units_of_room` | **FAIL** | PASS |
| `ShellFrameTests.Without_a_game_the_status_bar_says_so_and_invents_nothing` | **FAIL** | PASS |
| `ShellFrameTests.The_status_bar_counts_installed_mods_and_shows_the_profile` | **FAIL** | PASS |
| `ShellFrameTests.The_status_bar_says_when_a_change_is_being_applied` | **FAIL** | PASS |
| `ShellFrameTests.The_profile_drop_down_switches_through_the_preview_on_my_mods` | **FAIL** | PASS |
| `ShellFrameTests.The_profile_drop_down_points_to_the_profiles_page_when_there_is_nothing_to_switch_to` | **FAIL** | PASS |
| `ShellFrameTests.Opening_one_drop_down_closes_the_other` | **FAIL** | PASS |
| `ShellFrameXamlTests.The_shell_frame_is_in_the_window` (17 cases) | **FAIL** ×17 | PASS |
| `ShellFrameXamlTests.Collapsed_sidebar_items_keep_their_name_as_a_tooltip` | **FAIL** | PASS |

The first run of the tests-first commit (47106203911) did not compile (a missing `using` in the new test file); the fix
of that line alone gave 47107343995. Totals after: Core 207, Desktop 249, Integration 730, all three jobs green, startup
self-check exit code 0. Screenshots `overview-1-game.png`, `cyan-overview-1000x700-narrow.png` and
`shell-profile-switcher.png` read.

## Obsidian Glass V2: U00 + U01 (PR #96)

Branch `ui/u01-controls` from `main` at ef3af83.

| Test | Before | After (run 47104342610) |
|---|---|---|
| `ControlLibraryXamlTests.Each_named_control_exists` (6) | **FAIL** ×6 (run 47100585531) | PASS |
| `ControlLibraryXamlTests.Each_control_has_a_default_theme_style` (5) | **FAIL** ×5 (47100585531) | PASS |
| `ControlLibraryXamlTests.Buttons_show_hover_pressed_focus_and_disabled` (4) | **FAIL** ×3; SubtleButton already PASS | PASS |
| `ControlLibraryXamlTests.Check_boxes_show_checked_indeterminate_hover_focus_and_disabled` | **FAIL** (47100585531) | PASS |
| `ControlLibraryXamlTests.Segments_show_selected_hover_and_focus` | **FAIL** (47100585531) | PASS |
| `ControlLibraryXamlTests.Text_inputs_show_hover_focus_disabled_and_error` | **FAIL** (47100585531) | PASS |
| `ControlLibraryXamlTests.Danger_is_red_and_primary_uses_the_primary_action_colour` | **FAIL** (47100585531) | PASS |
| `ControlLibraryXamlTests.The_required_badge_always_says_required_and_cannot_be_switched_off` | **FAIL** (47100585531) | PASS |
| `ControlLibraryXamlTests.Destructive_buttons_use_the_danger_style` (4) | **FAIL** ×4 (47100585531) | PASS |
| `ControlLibraryXamlTests.Discarding_a_preview_is_not_shown_as_destructive` | PASS (already true) | PASS |
| `ControlLibraryXamlTests.Icon_only_buttons_use_the_icon_style_with_a_name_and_a_tooltip` | **FAIL** (47100585531) | PASS |
| `ControlLibraryXamlTests.Every_button_in_the_views_uses_a_named_style` | PASS (already true) | PASS |
| `ControlLibraryXamlTests.The_screenshot_gallery_shows_every_control` (11) | **FAIL** ×11 (47100585531) | PASS |
| `ControlLibraryXamlTests.Indeterminate_progress_is_striped_so_it_never_looks_finished` | **FAIL** (run 47103186460) | PASS |
| `PrimaryActionBrushTests.The_primary_action_colour_is_the_accent_in_every_theme` (7 themes) | **FAIL** ×7 (47100585531) | PASS |
| Harness: 80 baseline screenshots present | n/a (new) | PASS (listed in the log of 47104342610) |

Totals after: Core 207, Desktop 242, Integration 712, all three jobs green, startup self-check exit code 0.
Screenshots `gallery-cyan-100.png`, `gallery-imperial-100.png`, `gallery-titanium-100.png` and `mymods-13-details.png` read.

## U10 Settings

- Both `SettingsSectionsXamlTests` checks failed locally before the implementation on `84db885`. The corresponding [baseline Windows run](https://github.com/Agent690/ObsidianMM/actions/runs/47195895571) is separate from the implementation run.
- Focused local command: `dotnet test tests/ObsidianMM.Integration.Tests/ObsidianMM.Integration.Tests.csproj -c Release -p:RestoreLockedMode=true --filter 'FullyQualifiedName~XamlTests|FullyQualifiedName~ResourceKeyTests|FullyQualifiedName~JsonAppearanceSettingsStoreTests'`.
- Windows CI covers Apply, Cancel and Reset, a global detail preference with a per-game theme, and the existing theme, text size and spacing behavior. The harness adds Simple Appearance and Security & Safety screenshots.
- The focused local command passed 116 tests. `dotnet build tests/ObsidianMM.Desktop.Tests/ObsidianMM.Desktop.Tests.csproj -c Release -p:EnableWindowsTargeting=true -p:RestoreLockedMode=true` passed with zero warnings and errors.
- [Windows CI on `341f492`](https://github.com/Agent690/ObsidianMM/actions/runs/47196344228) passed all 1,250 tests (Core 209, Desktop 269, Integration 772), startup self-check, documentation and packaging.
- Reviewed [Windows screenshots](https://github.com/Agent690/ObsidianMM/actions/runs/47196344228/artifacts/15769389131) at default size, 150% interface size, Simple detail and in the 1,000-pixel-wide safety section. The required badges, descriptions and persistent Apply and Cancel controls fit within their sections. The existing shared top-bar game status clips in narrow and large-interface layouts. Interactive keyboard navigation was not tested manually.

## Undefined resource names (PR #95)

Branch `fix/danger-brush` from `main` at 16ce19c.

| Test | Before (run 47095095003) | After (run 47096233562) |
|---|---|---|
| `ResourceKeyTests.Every_dynamic_resource_a_view_uses_is_defined` (7 themes) | **FAIL** ×7: `DangerBrush`, `BorderBrush` | PASS |

Totals after: Core 207, Desktop 235, Integration 671, all three jobs green, startup self-check exit code 0.
Screenshot `diagnostics-1-doctor-and-storage.png` read: the finding cards have borders again. A blocking finding is
not in the screenshot fixtures, so its red is shown by the test, not by a screenshot.


## UI audit (PR #91) and sidebar spacing (PR #94)

#91: branch `fix/ui-audit` from `main` at 14813c9, merged as ae4cb28. Its first run was cancelled by the next push, so
the tests-first commit 8624a1f was run again on the temporary branch `ci/ui-audit-tests-first` (the owner can delete it).
#94: branch `fix/sidebar-spacing` from `main` at 16ce19c.

| Test | Before | After |
|---|---|---|
| `ReadabilityTests.No_text_is_smaller_than_14` | **FAIL** ×7 files (run 47086175409) | PASS (run 47087330603) |
| `UiAuditXamlTests.Text_sizes_keep_titles_above_body_and_body_above_captions` | **FAIL** (47086175409) | PASS (47087330603) |
| `UiAuditXamlTests.The_window_text_matches_the_body_text` | PASS (both 14 before) | PASS (both 15) |
| `UiAuditXamlTests.The_sidebar_scrolls_smoothly_and_never_squeezes_its_items` (2 cases) | **FAIL** ×2 (47086175409) | PASS (47087330603) |
| `UiAuditXamlTests.The_mod_details_card_holds_its_file_list` | **FAIL** (47086175409) | PASS (47087330603) |
| `UiAuditXamlTests.Drop_down_lists_have_a_dark_style` (2 cases) | **FAIL** ×2 (47086175409) | PASS (47087330603) |
| `UiAuditXamlTests.The_log_wraps_long_lines` | **FAIL** (47086175409) | PASS (47087330603) |
| Harness `CheckSidebarItems` (every screenshot) | **FAIL**: screenshot step exits 0xE0434352 (run 47091744062) | PASS (run 47092961131) |

Totals after #94: Core 207, Desktop 228, Integration 671, all three jobs green, startup self-check exit code 0.
Screenshots `mymods-13-details.png`, `profiles-1-page.png` and `diagnostics-1-doctor-and-storage.png` read.

## Appearance storage failures

Branch `fix/appearance-storage-failures` from `main` at `14813c9`.

- Four regressions use fixture stores: failed load, failed write followed by Cancel or retry, and shared-only Apply when the game-theme store rejects writes. All four failed against the original view model and passed after the fix.
- Local view-model check: `dotnet test <scratch>/ThemeAudit.Tests.csproj --no-restore` links the production appearance classes and `PerGameThemeTests.cs` and uses a fake theme applier. All 11 tests passed without WPF.
- Linux cross-build and test commands: `dotnet restore ObsidianMM.slnx --locked-mode -p:EnableWindowsTargeting=true -p:NuGetAudit=false`, `dotnet build ObsidianMM.slnx -c Release --no-restore -p:EnableWindowsTargeting=true`, `dotnet test tests/ObsidianMM.Core.Tests -c Release --no-build`, `dotnet test tests/ObsidianMM.Integration.Tests -c Release --no-build` and `dotnet format ObsidianMM.slnx --verify-no-changes --no-restore`. Zero build warnings or errors. Core 207 and Integration 663 passed.
- [Windows CI run 47086879052](https://github.com/Agent690/ObsidianMM/actions/runs/47086879052) on `7f59f10`: Core 207, Desktop 228, Integration 663. All four new cases passed, startup self-check exited 0, and the scans and ZIP, Setup and MSI checks passed.

## Theme per game (PR #90)

Branch `feature/per-game-theme` from `main` at 0640e84.

| Test | Before (run 47081539264) | After (run 47082681262) |
|---|---|---|
| `PerGameThemeTests.A_theme_chosen_for_one_game_is_used_only_while_that_game_is_in_use` | **FAIL** | PASS |
| `PerGameThemeTests.Other_settings_stay_shared_by_every_game` | **FAIL** | PASS |
| `PerGameThemeTests.Turning_the_game_theme_off_previews_the_shared_theme_and_apply_forgets_it` | **FAIL** | PASS |
| `PerGameThemeTests.Cancel_brings_back_the_game_theme` | **FAIL** | PASS |
| `PerGameThemeTests.Switching_game_discards_a_preview_that_was_not_applied` | **FAIL** | PASS |
| `PerGameThemeTests.Without_a_game_or_with_an_unknown_saved_theme_the_shared_theme_is_used` | PASS (placeholder) | PASS |
| `PerGameThemeTests.Without_a_game_theme_store_the_option_is_not_offered` | PASS (placeholder) | PASS |
| `SqliteGameThemeStoreTests.A_theme_is_saved_per_game_and_read_back_by_a_new_store` | **FAIL** | PASS |
| `SqliteGameThemeStoreTests.Saving_no_theme_forgets_the_game_theme` | PASS (placeholder) | PASS |
| `PerGameThemeXamlTests.Settings_offers_a_theme_for_the_game_in_use` (3 cases) | **FAIL** ×3 | PASS |
| `PerGameThemeXamlTests.The_game_theme_store_is_registered` | **FAIL** | PASS |

Totals after: Core 207, Desktop 224, Integration 663, all three jobs green, startup self-check exit code 0.
Screenshot `settings-game-theme-stellar-blade.png` read.

## Quick game switch (PR #89)

Branch `feature/quick-game-switch` from `main` at af28fb9.

| Test | Before (run 47074138273) | After (run 47076429139) |
|---|---|---|
| `QuickGameSwitchTests.The_game_chip_lists_the_added_games_and_switches_in_one_step` | **FAIL** | PASS |
| `QuickGameSwitchTests.The_game_in_use_and_a_missing_game_cannot_be_chosen` | **FAIL** | PASS |
| `QuickGameSwitchTests.With_one_game_the_switcher_points_to_the_games_page` | **FAIL** | PASS |
| `QuickGameSwitchTests.Switching_waits_while_a_change_is_being_applied` | **FAIL** | PASS |
| `QuickGameSwitchTests.The_palette_offers_to_switch_to_each_other_game` | **FAIL** | PASS |
| `QuickGameSwitchXamlTests.The_game_chip_opens_the_game_switcher` (5 cases) | **FAIL** ×5 | PASS |

Totals after: Core 207, Desktop 217, Integration 657, all three jobs green, startup self-check exit code 0.
Screenshot `game-switcher-open.png` read.

## Compact or comfortable spacing (PR #88)

Branch `feature/density` from `main` at 8153d13.

| Test | Before (run 47069668143) | After (run 47070907855) |
|---|---|---|
| `ThemeTests.Comfortable_spacing_is_the_default_and_compact_survives_normalize` | PASS (record default) | PASS |
| `JsonAppearanceSettingsStoreTests.Compact_spacing_is_saved_and_loaded_and_old_files_stay_comfortable` | **FAIL** | PASS |
| `AppearanceViewModelTests.Compact_spacing_previews_live_is_saved_on_apply_and_restored_by_cancel` | **FAIL** | PASS |
| `ThemeServiceTests.Density_sets_the_spacing_of_panels_buttons_and_list_rows` (2 cases) | **FAIL** ×2 | PASS |
| `DensityXamlTests.Shared_styles_take_their_padding_from_the_density` (3 cases) | **FAIL** ×3 | PASS |
| `DensityXamlTests.List_rows_take_their_spacing_from_the_density` (2 cases) | **FAIL** ×2 | PASS |
| `DensityXamlTests.Settings_offers_compact_spacing` | **FAIL** | PASS |

Totals after: Core 207, Desktop 212, Integration 652, all three jobs green, startup self-check exit code 0.
Screenshot `cyan-settings-compact.png` read.

## My Mods remembers filter and sort (PR #86)

Branch `feature/mymods-view-memory` from `main` at 1b8d5d6.

| Test | Before (run 47065364827) | After (run 47066405614) |
|---|---|---|
| `MyModsViewMemoryTests.Choosing_a_filter_and_sort_saves_them_for_that_game` | **FAIL** | PASS |
| `MyModsViewMemoryTests.The_next_run_opens_with_the_saved_filter_and_sort` | **FAIL** | PASS |
| `MyModsViewMemoryTests.Each_game_opens_with_its_own_saved_view` | **FAIL** | PASS |
| `MyModsViewMemoryTests.A_saved_view_that_isnt_understood_falls_back_to_all_and_load_order` (3 cases) | PASS (placeholder) | PASS |
| `SqliteModListViewStoreTests` (2: saved per game and read by a new store; saving again replaces) | **FAIL** ×2 | PASS |

Totals after: Core 206, Desktop 209, Integration 641, all three jobs green, startup self-check exit code 0.

## My Mods sorting (PR #85)

Branch `feature/mymods-sorting` from `main` at 8438c6a.

| Test (`MyModsSortTests`) | Before (run 47061098554) | After (run 47062076762) |
|---|---|---|
| `Load_order_is_the_default_and_the_choices_are_offered` | **FAIL** | PASS |
| `Name_sorts_a_to_z_ignoring_case_and_says_the_load_order_is_unchanged` | **FAIL** | PASS |
| `Enabled_first_keeps_the_load_order_within_each_group` | **FAIL** | PASS |
| `Sorting_works_with_a_filter` | **FAIL** | PASS |
| `Going_back_to_load_order_restores_it` | **FAIL** | PASS |
| `Updates_first_is_offered_only_when_a_mod_has_an_update` | PASS (placeholder) | PASS |

Totals after: Core 206, Desktop 203, Integration 639, all three jobs green, startup self-check exit code 0. The harness
sorts the two fixture mods by name and checks the order and the note (`mymods-15-sort-name.png`).

## Save-restore approval and rollback finalization (#87)

- Before `ee53a5e`: four fixture cases failed as expected. They cover a new save, changed save contents with the same previewed paths, startup recovery and a targeted recovery retry. [Run 47066953665](https://github.com/Agent690/ObsidianMM/actions/runs/47066953665)
- After `2f97f0a`: all three Windows CI jobs passed (Core 206, Desktop 203, Integration 643), including self-check, screenshots and packaging. [Run 47067281492](https://github.com/Agent690/ObsidianMM/actions/runs/47067281492)
- Local commands: `dotnet restore ObsidianMM.slnx --locked-mode`, `dotnet build ObsidianMM.slnx -c Release --no-restore -m:2`,
  `dotnet test tests/ObsidianMM.Core.Tests -c Release --no-build`, `dotnet test tests/ObsidianMM.Integration.Tests -c Release --no-build`,
  and `dotnet format ObsidianMM.slnx --verify-no-changes --no-restore`. Locked restore, Release cross-build (zero warnings and errors), Core 206, Integration 643 and formatting passed on Linux. Desktop and Windows-specific assertions ran in CI.

## My Mods details pane and right-click menu (PR #79)

Branch `feature/mymods-details` from `main` at d9ddf9a; `main` at 2ef696c merged in on 2026-12-03. After the merge:
pull-request run 47055570136 at 5382d75, all three jobs green: Core 206, Desktop 197, Integration 639,
startup self-check exit code 0. `mymods-13-details.png` and `mymods-14-filter-disabled.png` read: the details pane
and the filter chips work side by side, and the filtered row keeps its Details link.

| Tests | Before (run 46962817985) | After (run 46964173673) |
|---|---|---|
| `MyModsDetailsTests`: details show the mod and its files; follow the same mod on reload; 200 files then "…and N more" | **FAIL** ×3 | PASS |
| `MyModsDetailsTests`: Close hides the details; they close when another game is chosen | PASS (placeholder) | PASS |
| `MyModsViewTests`: right-click menu with Details and six row actions (7 cases); details pane on the page | **FAIL** ×8 | PASS |

Totals after: Core 199, Desktop 170, Integration 607, all three jobs green. The harness opened the details of the
fixture mod from the real fixture database (`mymods-13-details.png`: 1 file, `b1\Content\Paks\~mods\Cloak_P.pak`).
The right-click menu is a popup, which the screenshots don't capture: its look is **not verified**.

## Overview page (PR #78)

Branch `feature/overview-page` from `main` at 4853f4b; `main` at c824316 merged in on 2026-12-03. Runs started by hand
on the branch. After the merge: pull-request run 46977705773 and branch run
46977692669 at be23430, both green: Core 206, Desktop 192, Integration 631, startup self-check exit code 0. Overview
screenshots read at 1280 px and 1000 px, at the default 115 % size; at both widths the right panel is collapsed, so the
Quick actions panel was last seen in run 46951249485, before the merge.

| Test (`OverviewViewModelTests`) | Before (run 46946307807) | After (run 46951249485) |
|---|---|---|
| `The_overview_page_has_content_instead_of_a_planned_phase_placeholder` | **FAIL** | PASS |
| `Without_a_game_the_first_step_is_to_add_one` | **FAIL** | PASS |
| `An_unverified_game_says_installs_are_a_dry_run_and_offers_the_check_first` | **FAIL** | PASS |
| `A_game_without_mods_suggests_checking_an_archive` | **FAIL** | PASS |
| `Verifying_the_game_updates_the_status_and_the_steps` | **FAIL** | PASS |
| `Choosing_another_game_refreshes_the_overview` | **FAIL** | PASS |
| `The_top_bar_shows_the_game_status_instead_of_unknown` | **FAIL** | PASS |

Run 46948005085 (first implementation) caught two existing tests: `ShellViewModelTests.Palette_navigates_to_a_page`
("go back" ranked Overview above Backups because the new summary said "backups"; the summary now says "saves") and
`Settings_page_hosts_the_appearance_view_model` (it listed pages without a body; Overview now always has one, so it was
added to that list). Totals after: Core 199, Desktop 172, Integration 599, all jobs green.

## My Mods filter chips (PR #80)

Branch `feature/mymods-filters` from `main` at f6e267d. Runs started by hand on the branch.

| Test (`MyModsFilterTests`) | Before (run 46967340171) | After (run 46970470795) |
|---|---|---|
| `The_filters_show_how_many_mods_each_holds` | **FAIL** | PASS |
| `Choosing_a_filter_shows_only_those_mods_and_says_so` | **FAIL** | PASS |
| `A_filter_and_the_search_work_together` | **FAIL** | PASS |
| `Bulk_actions_use_only_the_mods_the_filter_shows` | **FAIL** | PASS |
| `Each_game_keeps_its_own_filter_while_ObsidianMM_runs` | **FAIL** | PASS |
| `With_one_mod_there_is_nothing_to_filter` | PASS (placeholder) | PASS |

Run 46968629950 stopped at CS1113 (a method group on an enum extension); fixed with lambdas. Totals after: Core 206,
Desktop 185, Integration 629, all three jobs green. The harness registers a second, disabled fixture mod for one
screenshot, checks that the Disabled filter shows exactly it, then removes the registration.

## Readability: interface size, solid panels, thinner glow (PR #74)

Branch `fix/ui-readability-scale` from `main` at 4853f4b. Tests first (edc65f1; raw-string delimiters fixed in 0cc07ea after run 46931774839 stopped at CS8998),
then the change (D-023). Runs started by hand on the branch: the pull-request event did not start CI.

| Tests | Before (run 46932506019) | After (run 46933395642) |
|---|---|---|
| `AppearanceSettingsTests`: default 115 %, `Normalize` to 100–150 in steps of 5 (6 cases) | **FAIL** ×5 | PASS |
| `ThemeServiceTests`: solid glass and backdrop (7 themes), glass colour, thin glow, scale and text formatting (3) | **FAIL** ×12 | PASS |
| `AppearanceViewModelTests`: Size previews, applies, clamps and cancels | **FAIL** ×2 | PASS |
| `ShellViewModelTests.Right_rail_collapses_by_the_room_left_after_the_interface_size_is_applied` | **FAIL** | PASS |
| `JsonAppearanceSettingsStoreTests`: `uiScale` saved, old file gets 115, out of range clamped | **FAIL** ×3 | PASS |
| `ReadabilityTests`: no text below 13 (5 files), no fading below 0.6, window scaled | **FAIL** ×7 | PASS |

Totals after: **1009 passed / 0 failed** (Core 206, Desktop 178, Integration 625); all three jobs green with the startup
self-check, screenshots and installer checks. The existing `Reduced_effects_makes_glass_opaque` test was replaced:
glass is now solid with effects on too, which is the requested change. Screenshots read: every page at 115 %, the
1000 px narrow window (chips clipped at the edge instead of under the search box), and Settings at 100 %, 115 % and
150 % (new). Not verified on a physical monitor.

## CQA-05 archive worker follow-up (#75)

- Test-first commit `d98e28e`. Five Windows cases failed as expected: mutex namespace, two mutex-open failures, cleanup with a held file lease, and Desktop refusal wording. [Run 46939238293](https://github.com/Agent690/ObsidianMM/actions/runs/46939238293)
- After `34c5f6c`, all three Windows CI jobs passed (Core 199, Desktop 165, Integration 599), including self-check, screenshot generation and installer verification. [Run 46940096005](https://github.com/Agent690/ObsidianMM/actions/runs/46940096005)
- Local commands:
  `dotnet restore ObsidianMM.slnx --locked-mode`, `dotnet build ObsidianMM.slnx -c Release --no-restore -m:2`,
  `dotnet test tests/ObsidianMM.Core.Tests -c Release --no-build`, `dotnet test tests/ObsidianMM.Integration.Tests -c Release --no-build`,
  `dotnet format ObsidianMM.slnx --verify-no-changes --no-restore`.
  Locked restore, format and Release cross-build passed on Linux with zero build warnings or errors. Core reported 199 passes and Integration reported 599. The Windows-only lease assertions and Desktop tests were not run locally.
- B3 retains the existing timeout refusal if cancellation cannot stop the worker. This preserves the message about incomplete shutdown and retained staging.

## BUG-036 NuGet scan errors

- Before: [Windows run 47417230828](https://github.com/Agent690/ObsidianMM/actions/runs/47417230828) deliberately simulated exit 17 with parseable JSON. The old step printed its no-advisories message before the regression assertion failed.
- The normal CI command is `dotnet list ObsidianMM.slnx package --vulnerable --include-transitive --format json`. [Windows run 47418014926](https://github.com/Agent690/ObsidianMM/actions/runs/47418014926) passed the normal scanner, all 1,385 tests and packaging checks.

## CQA-04: Codex's step-2 tickets (#66, #67, #68, merged 2026-12-02)

Each started from `main` at acd4888 and reported its totals against that base. After all three merges, `main` run
46921318235 had all three jobs green.

### #68: pin GitHub Actions and isolate release draft caches (RISK-012)

- Before: [Windows CI 46894255904](https://github.com/Agent690/ObsidianMM/actions/runs/46894255904) at `acd4888`.
- After: [Windows CI 46911455678](https://github.com/Agent690/ObsidianMM/actions/runs/46911455678) at `f6a4443`. All three jobs passed, including startup self-check, UI screenshots and installer checks. Core 199, Desktop 161, Integration 593 passed.
- All three ordinary CI jobs passed. Baseline is the last unchanged main run. actionlint also passed locally.
- Local commands: `dotnet restore ObsidianMM.slnx --locked-mode`, `dotnet build ObsidianMM.slnx -c Release --no-restore -m:2`,
  `dotnet test tests/ObsidianMM.Core.Tests -c Release --no-build`, `dotnet test tests/ObsidianMM.Integration.Tests -c Release --no-build`.
  Linux runtime checks used the identical application sources on PR #69. Workflow lint passed on this branch. Linux SDK 10.0.100 Release build passed. Core 199 and Integration 593 reported as passed. Desktop and Windows-only integration assertions are not verified locally.
- The owner-only Draft release run is not verified. It was not dispatched.

### #67: bound archive worker shutdown (BUG-011)

- Before: [Windows CI 46911284759](https://github.com/Agent690/ObsidianMM/actions/runs/46911284759) at `239eab4`.
- After: [Windows CI 46912676640](https://github.com/Agent690/ObsidianMM/actions/runs/46912676640) at `d8e28bc`. All three jobs passed, including startup self-check, UI screenshots and installer checks. Core 199, Desktop 162, Integration 595 passed.
- The Desktop shutdown regression failed in the initial Windows test job. The later push canceled its still-running packaging job. The shutdown regression and two staging cleanup tests passed after.
- Local commands: `dotnet restore ObsidianMM.slnx --locked-mode`, `dotnet build ObsidianMM.slnx -c Release --no-restore -m:2`,
  `dotnet test tests/ObsidianMM.Core.Tests -c Release --no-build`, `dotnet test tests/ObsidianMM.Integration.Tests -c Release --no-build`.
  Linux SDK 10.0.100 Release build passed. Core 199 and Integration 595 reported as passed. Desktop and Windows-only integration assertions are not verified locally.
- No testing on a real game or consumer Windows.

### #66: handle database errors during recovery retries (BUG-012)

- Before: [Windows CI 46911280750](https://github.com/Agent690/ObsidianMM/actions/runs/46911280750) at `8c098a1`.
- After: [Windows CI 46912680331](https://github.com/Agent690/ObsidianMM/actions/runs/46912680331) at `3b3ea17`. All three jobs passed, including startup self-check, UI screenshots and installer checks. Core 199, Desktop 163, Integration 593 passed.
- Two Desktop recovery command cases failed before (SQLite and database integrity errors) and passed after.
- Local commands: `dotnet restore ObsidianMM.slnx --locked-mode`, `dotnet build ObsidianMM.slnx -c Release --no-restore -m:2`,
  `dotnet test tests/ObsidianMM.Core.Tests -c Release --no-build`, `dotnet test tests/ObsidianMM.Integration.Tests -c Release --no-build`.
  Linux SDK 10.0.100 Release build passed. Core 199 and Integration 593 reported as passed. Desktop and Windows-only integration assertions are not verified locally.
- No testing on a real game or consumer Windows.

## CQA-03: temporary files journaled before they are written (PR #64)

Branch `stabilization/cqa-03-journal-temp` from `main` at bcd2487. Tests first (commit 4ebe70f), then
the fix with D-022 (439d487).

| Test (`CrashRecoveryTests`) | Before (run 46887664728) | After (run 46888759706) |
|---|---|---|
| `A_crash_between_the_temporary_copy_and_its_journal_record_leaves_no_hidden_file` (steps 0, 1, 2) | **FAIL** ×3 | PASS ×3 |
| `A_partly_written_temporary_file_is_removed_by_recovery` | **FAIL** | PASS |
| `A_temporary_file_the_journal_does_not_name_is_left_alone` | **FAIL** (the crash point did not exist yet) | PASS |
| `A_crash_while_recovery_restores_a_backup_leaves_no_hidden_file` | **FAIL** | PASS |

Totals after: **953 passed / 0 failed** (Core 199, Desktop 161, Integration 593); all three jobs green, with the startup
self-check, screenshots and installer checks. Every existing crash-recovery case still passes. Screenshots compared with
`main` run 46883782715: the only real change is on Diagnostics, where the journal folder is 0.6 KB larger (one more
small record per step); the rest are clock times and the known Games path wrap. Merged as 70f02ed: `main` run
46890022195 green.

## CQA-02 audit repairs

Ran on Ubuntu 24.04 x64 with .NET SDK 10.0.115 (Ubuntu package). **NuGet was blocked**, so a local empty package
source was used, with `-p:NuGetAudit=false -p:RuntimeIdentifiers= -p:EnableWindowsTargeting=false` and the lock files
removed in a scratch copy only.

| Command | Result |
|---|---|
| `dotnet build src/ObsidianMM.{Core,Application,Deployment,Games,Providers}` | PASS, 0 warnings, 0 errors (warnings as errors, repository analyzers) |
| `dotnet build src/ObsidianMM.Infrastructure` with package references removed | Only CS0246/CS0234 (missing package types); no other errors |
| `dotnet format whitespace --folder --verify-no-changes` (whole repository) | PASS |
| `dotnet format <project> --verify-no-changes` on the five projects above | PASS |
| `tests/ObsidianMM.Core.Tests`, compiled with a minimal xunit stand-in and a reflection runner | **199 passed / 0 failed** with CQA-02; **198 / 1 failed** on `main` a4465e6 with only the new test case (RISK-009) |
| Desktop, Desktop.Tests, Integration.Tests | **NOT RUN**: they need NuGet packages, WPF reference packs and Windows |

**Windows CI (PR #62, branch `stabilization/cqa-02-audit-repairs`):**

| Run | Commit | Result |
|---|---|---|
| 46881529414 | 700bcea: the CQA-02 patch (042c48f) plus one new test with a placeholder | Build and format pass. Core **199**, Integration **587**, Desktop **160 passed / 1 failed**: the failure is the new `A_refused_check_says_so_on_the_page_until_the_next_check`, as intended. Every test the patch added passes, among them BUG-008's and RISK-009's |
| 46882664777 | 7a591ca: the visible refusal message, documents corrected | **All three jobs green. 947 passed / 0 failed** (Core 199, Desktop 161, Integration 587); startup self-check, screenshots, installer and package checks. Screenshots compared with main run 46868214049: unchanged apart from clock times and the known Games path wrap |

After the merge (96ac381): `main` run 46883782715, all jobs green.

Not verified by any test: BUG-009's failure path (Windows refusing to start the worker) and RISK-010 (a link carrying
extra arguments).

## CQA-01 repairs

Ran from the repository root on Debian Linux x64 with .NET SDK 10.0.100. All game paths and provider responses were fixtures.

| Command | Result |
|---|---|
| `dotnet restore ObsidianMM.slnx --locked-mode` | PASS, including the Desktop cross-targeting lock files |
| `dotnet build ObsidianMM.slnx -c Release --no-restore` | PASS, 0 warnings and 0 errors |
| `dotnet test tests/ObsidianMM.Core.Tests/ObsidianMM.Core.Tests.csproj -c Release --no-build` | PASS, 198 passed |
| `dotnet test tests/ObsidianMM.Integration.Tests/ObsidianMM.Integration.Tests.csproj -c Release --no-build` | PASS, 586 passed, including the nine integration tests that failed during the Linux audit |
| `dotnet format ObsidianMM.slnx --verify-no-changes --no-restore` | PASS |
| Markdown relative links and `git diff --check` | PASS |

**HOLD for Windows.** The solution compiles on Linux. Desktop execution, the Windows registry cases, the archive worker
self-check, native filesystem assertions and setup/MSI checks require a Windows runner. Run 46852994853 was stopped
before any job started by the GitHub billing/spending gate.

**Later verified on Windows:** main run 46868214049 at a4465e6, which contains CQA-01 (and #61): every job green.
Windows build and test: build, formatting, **943 passed / 0 failed** (Core 198, Desktop 159, Integration 586), startup
self-check, screenshots (job 143415129361). Release candidate: 51 installer and package checks passed, among them the
S07 upgrade cleanup and the MSI/setup conflict.

## S09 performance: runs 46738279783 (before), 46740471010, 46742667005, 46744743863, 46746668270 (after)

Branch `stabilization/s09-performance`, built on the S07 repairs branch; CI started by hand. Tests first (commit
467e505), with placeholder declarations only; search in 8b999f9; the file read and the virtualized list in 466d14d;
the harness split in fe68ec0.

| Test | Before (run 46738279783) | After (run 46746668270) |
|---|---|---|
| `InstalledModSearchTests` (Core, 10 cases: empty query, case, word order, version and file name) | **FAIL** ×2 (non-matching words matched) | PASS |
| `InstalledModsSearchTests` (Desktop, 6: box from 10 mods, filtering, no match, 200-row limit, bulk actions on shown rows, search kept on reload) | **FAIL** ×6 | PASS |
| `LifecycleTests.Installed_files_read_at_once_are_the_same_as_reading_each_mod` (added with the fix) | — | PASS |

Totals after: **934 passed / 0 failed** (Integration 579, Core 198, Desktop 157).

**Measurement** (`--measure`, two runs each, CI runner with 2 processors and software rendering, not reference
hardware): 10,000 synthetic installed mods are written to the throwaway database (`SyntheticMods`: rows only, no files),
then My Mods is opened and four searches are timed until the list has rendered.

| Run | Change | Open My Mods | Frameworks refresh | Slowest search (target < 200 ms) |
|---|---|---|---|---|
| 46738279783 | Before (no search; every row built) | 120.7 s / 101.0 s | not measured | — |
| 46740471010 | Search, at most 200 rows | 90.3 s / 69.1 s | not measured | 1,335 ms / 1,302 ms |
| 46742667005 | Same, with a breakdown | 52.7 s / 58.8 s | 17,927 ms / 18,469 ms | 525 ms / 495 ms |
| 46744743863 | One read for all files; virtualized list | 0.91 s / 0.86 s | 87 ms / 91 ms | 31 ms / 45 ms |
| 46746668270 | Final (harness split) | 1.02 s / 1.04 s | 95 ms / 96 ms | **57 ms / 57 ms** |

Times vary between runners by up to about 2× (the same code took 90 s and 53 s to open). Not verified: reference
hardware (S09's `--measure` on the owner's PC); real mod names (the synthetic names follow one pattern).

**Screenshots** (compared with S05 run 46701266761, as in S06): unchanged except
- the Games-page path-wrap noise described under S06;
- from run 46744743863 on, the installed-mod rows on `mymods-8` to `-12` and `frameworks-2` (text anti-aliasing,
  at most 4 of 255 levels, 172–456 px) and the page scrollbar thumb on `profiles-3` (12 px): the list now draws inside
  its own scroll area. Not visible by eye; checked on enlarged crops.
- The harness split (run 46746668270) changed no screenshot compared with run 46744743863.

## S07 installer repairs: runs 46725982746 (before) and 46727776356 (after)

Tests first (commit cc1ff21), then the fix (commit fa53a91). Branch `stabilization/s07-installer-repairs`, built on the
S06 branch; CI started by hand. Checks in `tools/release/test-installer.ps1` (release-candidate job):

| Check | Before (run 46725982746) | After (run 46727776356) |
|---|---|---|
| Setup built with the pinned Inno Setup 6.7.4 from a hash-checked download | **FAIL**: built with the runner's preinstalled `Inno Setup 6\ISCC.exe`, version unknown (reported 0.0.0.0) | PASS: 6.7.4 from the official GitHub release, SHA-256 `a549929…0e8c`, signature Valid (Pyrsys B.V.); version confirmed from its Apps entry |
| Upgrade removes a file only the previous `FILES.sha256` listed, and the folders it emptied | **FAIL**: the file was still there | PASS |
| Upgrade keeps a no-longer-listed file that changed after it was installed | PASS | PASS |
| Upgrade keeps a file the user added | PASS | PASS |
| Upgrade ignores manifest lines outside the program folder (`..\…`, an absolute path) | PASS | PASS |

The upgrade is simulated: the installed `FILES.sha256` is extended with the lines a previous version would have had,
then the same setup is run over it. Not verified: an upgrade between two real released versions (none has been
released). In the before run, the uninstall check also failed, because the test's own clean-up left an empty folder;
the test was corrected in the fix commit (the planted file now sits in a folder of its own).

Totals after: all three jobs green; **917 tests pass** (Integration 578, Core 188, Desktop 151); every other setup, MSI,
zip and signing check passes as before.

## S06 mod lifecycle: runs 46706696659 (before) and 46708136949 (after), then the My Mods split

Tests first (commit 2f9fcd2), then the fix (commit 9e9a6ad).

| Test (`LifecycleTests`) | Before (run 46706696659) | After (run 46708136949) |
|---|---|---|
| `A_bulk_run_stopped_because_the_game_started_says_what_changed_and_undo_restores_exactly_that` (stop at mod 1, 2, 3, 4) | **FAIL** ×4: stops at mods 1–3: the mods after the stop were not marked not attempted (expected 3, 2, 1; actual 0); stop at mod 4: no "3 of 4 changed" summary | PASS ×4 |
| `A_cancelled_bulk_run_keeps_what_changed_undoable` (cancel at mod 1, 2, 3, 4) | **FAIL** ×4: the change after the cancel was not reported as cancelled | PASS ×4 |
| `A_change_that_could_not_be_undone_stops_the_run_and_says_it_needs_review` | **FAIL**: `result.Stopped` was false: the run went on after the change it could not undo | PASS |

Totals after: **917 passed / 0 failed** (Integration 578, Core 188, Desktop 151). The existing `LifecycleTests`,
`ProfileTests` and `LifecycleFlowTests` pass unchanged.

**My Mods split (MAINT-001).** Done in four steps, each verified on its own CI run. Every run passed all 917 tests, so
the member names the tests and the harness use are unchanged apart from the part they now live in (`MyMods.Check`,
`.Install`, `.Verification`, `.Installed`).

| Step | Part moved out of `MyModsViewModel` | Run | Tests | Screenshots vs S05 (run 46701266761) |
|---|---|---|---|---|
| 1 | `VerificationPanelViewModel` | 46710310567 | 917 pass | unchanged |
| 2 | `InstallPreviewViewModel` | 46713456510 | 917 pass | unchanged |
| 3 | `ArchiveCheckViewModel` | 46716117607 | 917 pass | unchanged, except Games-page noise (below) |
| 4 | `InstalledModsViewModel` (lifecycle and updates) | 46718337261 | 917 pass | unchanged, except Games-page noise (below) |

Failed runs on the way (compile errors only, fixed in the next commit): 46712327644 (a test reference missed in step
2) and 46715337597 (a nullable warning in step 3).

**How the screenshots were compared.** The harness writes each screenshot into the CI job log as base64. A script
outside the repository rebuilt the 43 PNGs from each log and compared them pixel by pixel with the S05 run 46701266761.
It ignored only the text lines that also differ between two S05 runs of identical code (46699516285 and 46701266761):
clock times and temporary folder names. Every My Mods, Profiles, Backups, Diagnostics, Frameworks, Downloads, Nexus,
theme and Stellar Blade install screenshot was identical outside those lines. In steps 3 and 4, `games-2`,
`games-3` and `stellar-blade-1` (the Games page, which the split doesn't touch) differed further: the fixture path
contains a random temporary folder id, and a different id wraps the path at another point, which moves the card
heights. That was checked by eye on cropped before/after images, not by the script. Not verified: the script is not
in the repository, so CI does not repeat the comparison.

## S05 database reliability: runs 46698152089 (before) and 46699516285 (after)

Tests first (commit e3a6ff1, with placeholder declarations only), then the fix.

| Test (`DatabaseIntegrityTests`) | Before (run 46698152089) | After (run 46699516285) |
|---|---|---|
| `Connections_write_with_full_synchronous_mode_in_WAL` | PASS (the bundled SQLite already defaults to FULL) | PASS (now set explicitly) |
| `Startup_refuses_a_database_with_a_damaged_table_and_writes_nothing_to_it` | **FAIL**: no exception; startup carried on | PASS |
| `Startup_refuses_a_file_that_is_not_a_database_and_leaves_it_as_it_is` | **FAIL**: raw `SqliteException` (error 26), unhandled by the app | PASS |
| `A_damaged_database_can_be_replaced_by_its_latest_migration_backup_and_is_kept_aside` | **FAIL**: same raw exception | PASS |
| `Only_the_newest_migration_backups_are_kept_and_other_files_are_left_alone` | **FAIL**: 8 kept, expected 5 | PASS |

Totals after: **908 passed / 0 failed** (Integration 569, Core 188, Desktop 151). The 24 existing `DatabaseTests` and
`SecurityTests` cases pass unchanged. Note: the three damaged-file tests take about 5 s each in CI (the others under
1 s); startup on a damaged database is slower but refuses correctly. The cause of the delay was not investigated.

## S04 Nexus reliability: runs 46688008436 (before) and 46689520759 (after)

Tests first (commits c081459 and 5b9591d, with declarations only), then the fix (6bf0b9a). Both runs were started by
hand on the branch while the PR targeted the S03 branch. Run 46688008436 shows as "cancelled" overall: its "Windows
build and test" job finished (6 failed, as below), and the next run on the branch cancelled its remaining jobs.

| Test (`NexusTests`) | Before (run 46688008436) | After (run 46689520759) |
|---|---|---|
| `A_download_is_verified_against_the_MD5_Nexus_records_for_this_file` | **FAIL**: not verified | PASS |
| `A_download_Nexus_does_not_confirm_is_deleted_and_not_imported` ×2 (no such MD5; MD5 of another file) | **FAIL** ×2: imported anyway | PASS ×2 |
| `When_Nexus_cannot_confirm_the_file_it_is_kept_and_marked_not_verified` | **FAIL**: no note | PASS |
| `A_stalled_download_stops_after_the_read_timeout_and_keeps_what_arrived` | **FAIL**: hung until the test's 20 s limit (`TaskCanceledException`), nothing kept | PASS (1 s) |
| `A_download_is_streamed_so_the_size_limit_stops_it_early` | **FAIL**: "The server sent 64 MiB before the 1 MiB limit stopped it." | PASS |

Totals after: **903 passed / 0 failed** (Integration 564, Core 188, Desktop 151). The existing download tests (resume,
size limits, redirects, the full nxm download) pass unchanged; the fake API gained an `md5_search` route.

## S03 archive security: runs 46681351490 (before) and 46682926920 (after)

Tests first (commit e2a444a), then the fix. Each case is measured: under 256 MiB allocated on the staging thread and 60 s.

| Test (`ArchiveCorpusTests`) | Before (run 46681351490) | After (run 46682926920) |
|---|---|---|
| `A_7z_is_staged_within_budget_whatever_LZMA2_dictionary_it_declares` ×4 (2 controls; 1.5 GiB on data; 1.5 GiB on the header) | PASS ×4 (not reproducible) | PASS ×4 |
| `A_7z_asking_for_a_huge_LZMA_dictionary_is_refused_and_says_why` ×2 (data; header) | **FAIL** ×2: refused, but as `Unreadable` ("damaged") | PASS ×2 (`TooMuchMemory`) |
| `ObsidianMM_keeps_its_own_decoder_memory_limits_even_if_something_else_raised_them` | **FAIL**: the 1.5 GiB LZMA archive was accepted | PASS |
| `Deeply_nested_folders_are_refused_before_anything_is_written` (200 levels) | PASS | PASS |
| `A_hundred_thousand_empty_entries_are_refused_within_budget` | PASS (0.4 s) | PASS |
| `Overlapping_entries_that_reuse_one_compressed_block_are_refused` (64 × 8 MB from one block) | PASS | PASS |
| `An_entry_that_lies_about_its_size_never_writes_past_the_limits` (8 MB claiming 100 bytes) | PASS | PASS |

Totals after: **897 passed / 0 failed** (Integration 558, Core 188, Desktop 151). Zip, setup, MSI and signing tests PASS.

## S02 crash recovery: runs 46659930061 (before) and 46661188296 (after)

Tests first (commit 1627a43, with test hooks only), then the fix. Before: all 13 new cases fail, 873 existing pass.

| Test | Before (run 46659930061) | After (run 46661188296) |
|---|---|---|
| `SaveBackupTests.A_restore_interrupted_at_any_point_is_finished_at_the_next_start` (6 crash points) | **FAIL** ×6: nothing finishes the restore | PASS ×6 |
| `SaveBackupTests.A_file_cut_short_by_power_loss_after_the_rename_is_rewritten_when_the_restore_is_finished` | **FAIL** | PASS |
| `SaveBackupTests.No_backup_captures_an_unfinished_restore_and_the_previous_saves_can_still_be_put_back` | **FAIL** | PASS |
| `SaveBackupTests.A_file_changed_after_the_preview_is_not_deleted_and_nothing_is_changed` | **FAIL**: restore succeeded and deleted the changed file | PASS |
| `SaveBackupTests.The_restore_preview_mentions_Steam_Cloud_for_a_Steam_game` | **FAIL** | PASS |
| `JournalDamageTests.Damage_in_the_middle_of_a_journal_blocks_for_review_instead_of_reporting_it_undone` | **FAIL**: reported undone | PASS |
| `JournalDamageTests.A_journal_whose_only_line_is_damaged_is_closed_as_undone` | **FAIL**: left `running` | PASS |
| `JournalDamageTests.A_journal_whose_begin_is_damaged_but_has_later_steps_blocks_for_review` | **FAIL**: left `running` | PASS |

Totals after: **886 passed / 0 failed** (Integration 547, Core 188, Desktop 151). `CrashRecoveryTests` (37),
`RepairRecoveryTests` (20) and `SwapTests` (5) unchanged and green; zip, setup, MSI and signing tests PASS.

## S01 deployment safety: runs 46654832425 (before) and 46656058378 (after)

Tests were written first and pushed alone (commit 20d42d0, with the `BeforeWrite` test hook), then the fix.

| Test | Before the fix (run 46654832425) | After (run 46656058378) |
|---|---|---|
| `SwapTests.Folder_swapped_for_a_junction_during_a_write_cannot_redirect_it(BeforeWrite)` | **FAIL**: a file was written in the folder outside the game (`Assert.Empty` failed) | PASS: Windows refused the swap; file installed in the real folder |
| `SwapTests.Folder_swapped_for_a_junction_during_a_write_cannot_redirect_it(AfterTempWrite)` | **FAIL**: nothing escaped, but the swap was not prevented (`Assert.NotNull` failed) | PASS |
| `SwapTests.Hard_link_placed_at_the_target_before_a_write_leaves_the_other_file_alone` | PASS (not reproducible) | PASS |
| `SwapTests.Hard_link_swapped_in_before_a_delete_is_refused_and_the_other_file_kept` | PASS (not reproducible) | PASS |
| `LifecycleTests.Bulk_run_refuses_a_change_that_no_longer_matches_its_preview` | **FAIL**: the shared file was deleted against the preview (`Assert.True` failed) | PASS |

Totals after the fix: **873 passed / 0 failed** (Integration 534, Core 188, Desktop 151). `CrashRecoveryTests` (37 cases)
unchanged and green. Zip, setup, MSI and signing tests all PASS in the same run.

## S07 distribution: run 46641886712 (branch `stabilization/s07-distribution`, commit a60d77f27b50)

All three jobs green. Unit tests: **868 passed / 0 failed** (Integration 529, Core 188, Desktop 151), unchanged from the
baseline. Every line below is a `PASS` line in the "Release candidate" job log.

| Script | What it proved |
|---|---|
| `test-clean-install.ps1` (zip) | Checksums; 263 files match `FILES.sha256`; self-contained; exe identity (ObsidianMM 0.1.0-prealpha+a60d77f27b50, file 0.1.0.0, 1 icon, NotSigned); self-check; two `--measure` runs; two real starts (115.6 / 110.3 MB); no writes into the app folder; clean removal |
| `test-installer.ps1` (setup) | Checksum, icon, version details, signature state matches the build; silent per-user install; 263 files match; exe identity; shortcuts, Apps entry with icon, marker `inno`; self-check and real start; **repair** restored a deleted `ObsidianMM.Application.dll`; **upgrade**; **MSI refused** over it (msiexec 1603, nothing changed); **uninstall** removed program, shortcuts, Apps entry, marker and our `nxm://` handler; **user data kept** after repair, upgrade and uninstall; **setup refused** over an unpacked zip copy (exit 1) and left it untouched |
| `test-msi.ps1` (MSI) | Checksum and signature state; silent per-user install; 263 files match; exe identity; Start menu shortcut, marker `msi`, one installed product; self-check; **repair** (`/fa`) restored a deleted dll; **major upgrade** replaced the product code with a new one, 263 files match; **setup refused** over it (exit 1); **uninstall** removed program, shortcut, marker, product registration and our `nxm://` handler; **user data kept** throughout |
| `test-signing.ps1` | No certificate means no signing configuration; `signing.ps1` signs a copy with a throwaway self-signed certificate, Windows reports it not trusted, and `Assert-ReleaseSigned` **refuses** to call it signed; the certificate and copy are removed |
| `write-release-manifest.ps1` | `SHA256SUMS.txt` matches every artifact; every exe and MSI is `unsigned` in an unsigned build |

Artifacts of that run (workflow artifact `release-candidate`, not published):

| File | SHA-256 | Size |
|---|---|---|
| `ObsidianMM-Setup-0.1.0-prealpha-a60d77f27b50-win-x64-unsigned.exe` | `8a1d017ab46e67ef04573ea0470308c2f0371163b5fb8c66cebd149bec1d8a9e` | 45.5 MB |
| `ObsidianMM-0.1.0-prealpha-a60d77f27b50-win-x64-unsigned.msi` | `4eaa76fe8a208aabd495582d88d3209cf45225d9f18bb6f3958a0b5933973669` | 49.2 MB |
| `ObsidianMM-0.1.0-prealpha-a60d77f27b50-win-x64-unsigned.zip` | `9e58c3bf52ecf65f89a9e8927276316821a339382d5fb0100d7b274981dd5ddf` | 61.8 MB |

**Not verified:** a real code-signing certificate (none exists); Windows 10/11 desktop editions (CI is Windows Server);
an upgrade from a version that ships fewer files (RISK-007) and a pinned Inno Setup version (RISK-008): both added in S07
repairs (section above).

**Commands** (CI is the only build environment; there is no local SDK in the assistant's workspace):

```
dotnet restore ObsidianMM.slnx --locked-mode
dotnet build ObsidianMM.slnx -c Release --no-restore
dotnet test ObsidianMM.slnx -c Release --no-build
dotnet format ObsidianMM.slnx --verify-no-changes
ObsidianMM.exe --self-check
ObsidianMM.exe --measure <file.json>
tools/release/package-release.ps1; tools/release/test-clean-install.ps1; tools/release/build-installer.ps1; tools/release/build-msi.ps1
tools/release/write-release-manifest.ps1; tools/release/test-installer.ps1; tools/release/test-msi.ps1 -UpgradeMsi <msi>; tools/release/test-signing.ps1
```

## Coverage by area

The counts are test methods, with theory cases in brackets. "Gap" lists what is not covered today and which phase adds it.

| Area | Existing tests | Gap → phase |
|---|---|---|
| Deployment planning and execution | `DeploymentTests` 20 (6); `InstallServiceTests` 31 (3); `SwapTests` 4 (5) | — (S01 added swap tests) |
| Crash recovery (deployment) | `CrashRecoveryTests` 7 (3): every fault point, crash during recovery, repeated crashes, drift, missing backup, temp ownership; `RepairRecoveryTests` 6; `JournalDamageTests` 3; `DeploymentTests.Torn_final_journal_line_is_ignored` | — (S02 added damaged-journal tests) |
| Save backups and restore | `SaveBackupTests` 15 (6) | A real power cut (only simulated) |
| Archive staging | `ArchiveStagerTests` 26 (12); `ArchiveCorpusTests` 7 (11); `ArchiveRulesTests` 11 (59); `SecurityTests` 12 (6) | Crafted RAR archives (no RAR writer) |
| Classification | `ClassifierTests` 35 (6) | — |
| Nexus API and links | `NexusTests` 37 (28) | Provider hash (if the API offers one) → S04 |
| Downloads | `DownloadQueueTests` 15; `DownloadFolderWatcherTests` 12 (8) | A slow stream over 30 minutes → S04 |
| Database | `DatabaseTests` 12; `DatabaseIntegrityTests` 5; `TaskQueueTests` 9 | Real disk damage (only simulated); the restore dialog (UI) |
| Mod lifecycle and profiles | `LifecycleTests` 26 (9 for stop points); `ProfileTests` 18; `LifecycleFlowTests` 12 | — (S06 added every stop point of a partial run) |
| Updates | `UpdateTests` 15 (5) | — |
| Frameworks | `FrameworkTests` 17 | — |
| Games and detection | `DetectionTests` 23 (12); `GameProfilesTests` 5 (shared rules for every game); `GameRepositoryTests` 4 | — |
| Game workflows (fixtures) | `WukongWorkflowTests` 13; `StellarBladeTests` 14 (6) | Real games → S10 |
| Diagnostics | `DiagnosticsTests` (Core 8 (24), Integration 10); `DiagnosticsPagesTests` 12 | — |
| Desktop pages | `AppearanceViewModelTests` 16; `GamesViewModelTests` 14; `MyModsViewModelTests` 13; `InstallFlowTests` 13; `ShellViewModelTests` 9; `ProfilesViewModelTests` 9; `NexusViewModelTests` 8; `DownloadsViewModelTests` 6; `CommandPaletteViewModelTests` 6; `FrameworksViewModelTests` 5; `VerificationFlowTests` 5; `PageCatalogTests` 4 | — |
| Themes and appearance | `ThemeTests` 14 (15); `JsonAppearanceSettingsStoreTests` 8 | An eighth theme → S08 |
| Architecture rules | `ArchitectureTests` 4 (6) | — |
| Packaging and installer | CI scripts: zip, setup, MSI, signing self-test, manifest (S07 section) | Upgrade between two real released versions (simulated only, S07); real certificate (MISS-003) |
| Performance | `--measure` in CI, with 10,000 synthetic installed mods (S09) | Reference hardware (owner) |
| Real-world | — | Owner smoke tests on Windows 10/11 → S10 |

## VNext A02a adapter registry local gate

| Coverage | Result |
|---|---|
| Ordered immutable bundled descriptors, two IDs, schema version and capabilities | Fixture PASS |
| Wukong/Stellar Blade canonical classifier equivalence; verified effective profile clone | Fixture PASS |
| Unknown/case-mismatched or altered profile: no files, variants, requirements or installability; path-free reason | Fixture PASS |
| Real app registrations: A01 archive query and install service use the same singleton | Fixture PASS |
| Pinned Release build, all isolated fixture tests and formatting | 0 warnings/errors; 1,926 pass, 0 fail (two live registry cases excluded); 0/369 format changes |
| Throwaway UI/startup evidence | Self-check exit 0; 261 PNGs, same names; strict wide/compact layout PASS |
| Hosted CI, third adapter and real-game acceptance | Not run; separate gates |

Verified local implementation `810d38f`. Independent Codex static review found no production blockers; direct reviewer workspace access unavailable, so root ran the local verification. No change to deployment/scan authority, capability claims or release HOLD.

## A03a - freshness regression gate (local, 26 December 2026)

| Gate | Result |
| --- | --- |
| Current/historical evidence, latest row/source, A-B-A, unknown fingerprint and installation isolation | PASS - real SQLite disposable fixtures |
| Read-only reporting, framework suggestions and disabled historical evidence, Doctor unknown/review | PASS |
| Explicit check/pre-launch observation, stale owner commands, fallback badges | PASS - inert fixtures and fake shell only |
| Focused A03a | 80 passed, 0 failed |
| Release fixture suite | 2,006 passed, 0 failed; two live registry tests excluded |
| Format / startup / screenshot path and strict layout | PASS (0/372, exit 0, 261 unchanged PNG names) |

Tested code: 1f23455230f8c783cf96fccebd505562af503e79. Hosted CI, signed release and physical/real-game qualification are not implied by local fixture results. See HANDOVER.md for red/green and review dispositions.
