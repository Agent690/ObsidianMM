# Changelog

All notable changes are listed here. Evidence for phases 00–19 is in [docs/history/PROGRESS.md](docs/history/PROGRESS.md). The [stabilization handover](docs/stabilization/HANDOVER.md) records later changes. The public Windows pre-alpha is available on [GitHub Releases](https://github.com/Agent690/ObsidianMM/releases/tag/v0.1.0-prealpha-build.1).

## Unreleased

### Fixed
- On windows narrower than about 1500, the Overview shows one column: the game, then what needs you, then the summary, so nothing is squeezed into narrow columns.
- Undoing an uninstall puts the mod back in its place in the load order and keeps its "works in game" mark.
- Undoing an uninstall now says how many game files it puts back, instead of "No game files change".

## 0.1.0-alpha.1 · release candidate, not yet published

First alpha candidate: the stabilization work so far, the Glass + Violet redesign and the December 2026 audits. The S09–S11 release gates are still open (see the [release checklist](docs/stabilization/RELEASE_CHECKLIST.md)). The date and release link are added when the owner publishes it.

### Added
- The result of an action on Profiles, Nexus, Downloads, Backups, Games and Settings shows in a small panel with an info icon.
- My Mods search shows what it searches, has a clear button, clears with Esc, and Ctrl+F jumps to it.
- Tooltips and the Settings sliders now follow the app's theme instead of the plain Windows look.
- My Mods shows an icon beside its Game verification, Installed mods and archive check headings.
- Profiles shows an icon beside each section, counts the profiles in its heading, and gives each profile an icon tile.
- Nexus shows an icon beside its Account and Download headings.
- Frameworks shows an icon beside its heading and on each framework card, and shows the file layout in monospace.
- Settings shows an icon beside each group, puts the theme list in its own panel, and gives each required protection its own icon.
- Diagnostics shows an icon beside each section, counts the findings in the Mod Doctor heading, and lists storage as a table.
- Backups shows an icon beside each section, counts the snapshots in the timeline heading, and lists snapshots as a table.
- Downloads shows an icon and a count beside each section, lists found archives as a table, and shows watched folder paths in a fixed-width font.
- A mod's details panel shows a cover tile with the mod's initials beside its name.
- Game cards on the Games page have a cover tile with the game's initials, matching the new Overview header.

- A ninth theme, Violet Unified, from the V2 design kit: deep indigo with a solid violet main button and dark text.
- On the Frameworks page, Download… lists the stable releases of UE4SS and CSharpLoader from their official GitHub pages, with the installed version marked.
- Download and check keeps a file only if it matches the SHA-256 GitHub publishes for it, then opens it in My Mods' check. Installing still needs the preview, your consent to code and Apply.
- My Mods shows, for each mod, whether it is confirmed on this game build, what it needs (its framework or other mods), and, for frameworks, which version is confirmed on this build.
- "Check compatibility" also checks every enabled mod's files and this PC (64-bit Windows 10 or 11, the verification check, free space).
- New "Doesn't work in game" note next to "It works in game". Diagnostics warns about enabled mods marked as not working and about a framework version other than the confirmed one.
- The install preview and the planned change say what the check found. Nothing is enabled, disabled or blocked by the check itself.
- A Tasks button in the top bar opens the Task Center: downloads and changes being applied, in Active, Queued, Completed and Failed tabs. Cancel and Retry appear where a task allows them.
- Settings → Appearance can keep a theme for the game in use only. Other games keep the shared theme, and the theme changes when you switch games. Size, spacing and effects stay the same for every game.
- Click the game name in the top bar to see your added games and switch to another one. Ctrl+K also offers "Switch to" each other game. Switching waits while a change is being applied.
- Settings → Appearance → Size has a "Compact spacing" option. Panels, buttons, the sidebar and list rows sit closer together so more fits on screen; text stays the same size. It is off by default.
- With two or more installed mods, you can sort the list by load order (the default), name, enabled first, or updates first. Sorting only changes how the list is shown; the load order the game uses stays the same.
- Each installed mod has a Details link that shows its version, status, archive and the files it put in your game folder.
- Right-click an installed mod for the same actions as its buttons, plus Details. Every change still shows its plan first.
- With two or more installed mods, chips above the list show All, Enabled, Disabled, and Updates or Pinned when there are any, each with its count. They work together with the search.

### Changed

- Overview has a new game header (a cover tile with the game's initials, the status in one strip, one main button) and icons on its summary tiles.
- Games shows the last scan in a status line, counts each section ("Your games · 2"), and has a single main button, Scan for games.
- Overview lists what needs you as a short table ("Needs you · 3": item, why, action), and its summary tiles match the new design.
- A mod's details in My Mods are grouped into Checks, Details, In game and Files, with Uninstall at the bottom.
- My Mods shows where your mods stand in one line ("3 mods · 2 on · 1 off · 1 needs review"), and a Needs review filter appears when the compatibility check finds a problem.
- My Mods rows are simpler: an on/off switch, the status in words, only the one action that fits, and a ⋯ button for the rest. The switch still shows the plan first; nothing changes until you apply it.
- Before an install, update, uninstall, profile switch or save restore, one summary says what changes, what was checked and what is backed up first.
- When a change can't go ahead, the message says what happened, what it means and what to do. Nothing changes until you confirm.
- The arrow keys move through the list: Enter opens a mod's details, Space selects it, and Delete shows its uninstall plan. Nothing changes until you choose Apply.
- Column headers with a select-all box, and a bar with the selected count and bulk actions while mods are selected.
- The planned change stays at the bottom of the page with Apply and Cancel, however far you scroll.
- The sidebar shows the logo, and in a narrow window it shows icons only.
- The top bar has labelled Game and Profile drop-downs. Choosing a profile shows its changes on My Mods first, as on the Profiles page.
- A status bar along the bottom shows the game, profile, installed mods, tasks, downloads and whether the game is verified.
- Uninstall and Delete buttons are red, so they stand out from actions that change nothing.
- Check boxes and text boxes match the theme, with clear hover, focus, disabled and error states.
- Each game's filter and sort on My Mods are kept when you close ObsidianMM, and come back the next time you open that game.
- The Overview page now shows your game, whether it is verified on this PC, your installed mods, updates, the latest save backup and Mod Doctor, a "Check and launch" button, and what to do next.
- The right panel's Quick actions list the same next steps, and the top bar shows whether the game is verified.
- Text, buttons and spacing are 15 % larger by default. Settings → Appearance → Size changes this from 100 % (the original size) to 150 %.
- The smallest text is larger, and disabled buttons are easier to read.
- Panels are solid instead of see-through, and the glow around cards and the selected page is a thin edge instead of a wide blur.

### Fixed
- An archive in a watched folder with a modified time in the future is now found, instead of being skipped and rescanned forever.
- A Nexus file named like a Windows device with more than one dot, such as CON.tar.gz, is saved under a safe name instead.

- During rollback of a version switch, the restored mod files and enabled state are saved together so an interruption cannot leave the mod listed as disabled with its files deployed.
- On wide screens, page content now lines up under the page title instead of sitting in the middle.
- Frameworks has one main button, and shows one way to download at a time.
- Mods downloaded from Nexus Mods now show a tidy name, such as "Wukong Gun Mod 0.11.1", instead of the full download file name with its id, date and code. Mods you already installed are shown the same way.

- Mod Doctor clears the missing or old save-backup note after a verified pre-launch backup, including in exported findings.
- Text boxes and drop-down lists now have an outline you can see in every theme.
- If ObsidianMM stops in the middle of an uninstall, a reinstall or an undone uninstall, a mod is no longer shown as on while its files are gone, or the other way round.
- Undoing an uninstall now lists the files it will put back before you apply it.
- Another program can no longer stop Nexus links from reaching an open ObsidianMM by connecting to it and never finishing.
- A game folder that is already added can no longer be added a second time under another spelling, such as a short name or a path through a junction.
- Reinstall now lists the files it will put back before you apply it, and puts back nothing if that no longer matches what you reviewed.
- After ObsidianMM restores its database from a backup, uninstalling a mod no longer fails, earlier change logs are kept, and an interrupted change is undone instead of being mistaken for a different, finished one.
- If ObsidianMM or Windows stops right after a mod is turned on or off, the mod list now matches the game folder at the next start.
- Mods and frameworks that include a LICENSE, COPYING, NOTICE or README file without an extension are no longer refused. The B1CSharpLoader 1.2.0 release from Nexus Mods now installs as the C# loader.
- The update check and Frameworks page now report network timeouts without closing ObsidianMM.
- A download that times out is retried automatically instead of showing as cancelled, and one unexpected error no longer stops later downloads.
- Opening ObsidianMM a second time now brings the open window to the front instead of starting a second copy that could stop its downloads, cancel an import in progress, or crash while it was changing game files.
- A Mod Manager Download link clicked while ObsidianMM is still starting is kept and shown once the window is ready.
- Profiles now confirm deletion before removing a profile’s mod choices and load order. Downloads also confirm before stopping a folder watch.
- Diagnostics: the Check and launch card no longer has an empty band under its buttons before you launch.
- Save recovery keeps interrupted restore records and the snapshots they need. Backups asks before permanently deleting a snapshot.
- Mod Doctor findings that block launching are shown in red again, and the finding cards and the log have their borders back.
- Text is larger: captions and small labels are 14, normal text 15 and section titles 15, so headings stand out from the text under them.
- The sidebar keeps its spacing after compact spacing is turned off.
- A mod's file list stays inside its details card, drop-down lists use the dark theme, and long log lines wrap.
- If a game's theme cannot be read, the app shows the shared theme and keeps the saved game preference. If a game theme fails to save, Apply reports whether the shared settings were saved, and Cancel restores the latest saved appearance.
- If ObsidianMM stops while it is copying a mod file into the game folder, the next start now removes the hidden temporary file it was writing. Before, it could be left in the mods folder.
- Checking an archive from the Downloads or Nexus page while My Mods is busy no longer closes ObsidianMM. That check is not started, My Mods says so, and a running install keeps its busy state; check it again from Downloads once My Mods is free.
- If Windows or security software blocks the archive checker from starting, the archive is refused with a clear message instead of closing ObsidianMM.
- When ObsidianMM is opened from a "Mod Manager Download" link, it ignores every other command-line option.

### Security

- Release CI fails when the NuGet vulnerability scanner exits with an error or returns an invalid report.
- ObsidianMM now checks the archive checker's report against the files it actually unpacked. A mismatch, a hidden extra file, a link or an installer stops the archive, and code is always marked as code.
- Maximum security now keeps mods that contain code out of the game on every action, not only at install: enabling, reinstalling, repairing, switching versions, leaving Vanilla Mode, switching profiles and undo. Turning such a mod off or uninstalling it still works.
- The process that unpacks archives now runs restricted: it can write only into its own temporary folder, cannot start other programs or use the clipboard, has a memory cap, and ends with ObsidianMM. If Windows can't restrict it, nothing is unpacked.
- Download links, profile files and stored-secret names with a hidden trailing line break are now refused.

## [0.1.0-prealpha-build.1](https://github.com/Agent690/ObsidianMM/releases/tag/v0.1.0-prealpha-build.1) · 2026-12-02

Package and development history through the first published Windows pre-alpha.

### Documentation
- New user guide, support page, GitHub and coding-agent workflow guides, per-game compatibility tables, and ten architecture diagrams drawn from the code.
- The security specifications now say which requirements are implemented and list the residual risks.
- The zip download is no longer called portable: like the setup, it keeps its data in `%LOCALAPPDATA%\ObsidianMM`.

### Performance (stabilization S09)
- My Mods has a search box once a game has ten or more installed mods. It finds mods by name, version or archive file name.
- My Mods opens in about a second with 10,000 installed mods instead of one to two minutes, and the list shows at most 200 rows at a time.
- "Enable selected", "Disable selected" and "Uninstall selected" act only on selected mods that are shown in the list.

### Installer repairs (stabilization S07)
- Upgrading with the setup now removes program files the previous version installed that the new version no longer ships, if they are unchanged. Files you changed or added are kept.
- The setup is always built with the same, verified version of Inno Setup (6.7.4).

### Mod lifecycle (stabilization S06)
- When a change to several mods stops part-way, ObsidianMM now says exactly what happened, for example "2 of 4 changed; 0 failed, 2 not attempted. Undo restores all 2.", and marks each mod as done, not changed or failed.
- Cancelling a change to several mods now stops before the next mod; what already changed can be undone.
- If a change fails and cannot be undone safely, the run stops and says the game needs review in Diagnostics, instead of going on to the next mods.
- The My Mods page was reorganized internally; it looks and behaves the same.

### Database reliability (stabilization S05)
- At startup ObsidianMM checks its database before writing anything. If it is damaged, nothing is written to it, and you can restore the latest backup; the damaged file is kept aside. Before, a damaged database could be written to, or stop ObsidianMM from starting with an unexplained error.
- Old database backups are cleaned up; the five newest are kept.
- Every database write is flushed to disk before it counts as done.

### Nexus downloads (stabilization S04)
- Each Nexus download is checked with Nexus Mods by MD5. A file Nexus doesn't confirm as the requested mod file is deleted and not added to the library; if Nexus can't be asked, the download says "not verified".
- Downloads are written to disk as they arrive instead of being held in memory first, so large files no longer need that much memory and an interrupted download resumes.
- A download stops only if no data arrives for 60 seconds, instead of after 30 minutes in total, so large files on slow connections finish.

### Archive security (stabilization S03)
- An archive that would need more than 64 MiB of memory to unpack one file is refused with a clear reason instead of "damaged". ObsidianMM now sets this limit itself every time, so nothing else can loosen it.
- A set of deliberately malformed archives (huge dictionaries, deep folders, 100,000 entries, overlapping or lying zip entries) is tested in CI against memory and time limits.

### Crash recovery (stabilization S02)
- A save restore interrupted by a crash or power cut is finished at the next start from its verified snapshot, and ObsidianMM says where your previous saves are. Until then, no new backup is made of half-restored saves.
- Restored save files are flushed to disk and checked before they replace your saves.
- A restore no longer deletes a save file that changed after the preview; it stops and changes nothing.
- A change journal damaged on disk now locks that game for review instead of being reported as undone.
- The restore preview mentions Steam Cloud for Steam games.

### Deployment safety (stabilization S01)
- While a file in a game folder is written, deleted or repaired, ObsidianMM keeps every folder on the way open so another program cannot swap one for a junction. Before, such a swap could put a file outside the game folder.
- A bulk change (several mods, a profile switch) now stops if a mod's change no longer matches its preview, and asks you to preview again. Before, it could delete a shared file the preview said would be kept.

### Distribution (stabilization S07)
- One Release build, three packages: the setup (recommended), a portable zip, and an optional per-user MSI.
- The app, window, shortcuts, setup and MSI carry an icon (a placeholder until the final logo) and version details.
- The setup and the MSI repair and upgrade in place, and refuse to install over each other or over an unpacked copy. Uninstalling always keeps `%LOCALAPPDATA%\ObsidianMM`.
- Signing runs only with the owner's certificate and only counts if Windows reports the signature Valid; otherwise files stay named `-unsigned`.
- One-click **Draft release** workflow: builds and tests like CI, then attaches the release folder to a draft pre-release that only the owner publishes.
- `release-manifest.json` lists every file with its SHA-256 and signature state. CI tests install, repair, upgrade, conflicts and uninstall for every package.

### Repository
- Code organised for growth (no behaviour change except the first point):
  - With no game chosen, My Mods no longer assumes Black Myth: Wukong. It names every supported game an archive fits and asks you to choose one before showing target paths.
  - One class per game under `Games/Profiles/`; `GameProfilesTests` checks every listed game against shared rules.
  - Shared `Sql`, `SettingsTable` and `SettingKeys` replace five copies of the settings code; one `ByteSize` formatter replaces four.
  - A typed `IActiveGame.ActiveGameChanged` event replaces a property-name string in five pages.
  - The composition root is split into `Composition/*Services.cs`, and test fakes are shared.
  - New `docs/ARCHITECTURE.md` with recipes for adding a game, page, setting, migration or provider.
- Desktop app organised by role: one XAML view per page in `Views/` (the main window went from about 1,200 lines to about 200), Windows adapters in `Platform/`, the password box helper in `Controls/`, and the CI self-check and screenshot run in `Harness/`.
- The lifecycle service is split into focused files: public contracts, the service, dependency rules and profiles. No behaviour change.
- CI caches NuGet packages, keyed on the committed lock files.
- README updated for Phases 13–16, with Profiles and Frameworks screenshots; docs index links the Wukong smoke-test guide.
- Clearer README with screenshots, roadmap and repository layout; docs index; issue and PR templates; Dependabot; CODEOWNERS; `.gitattributes`.
- `build_exe.bat` renamed to `build.bat` (it builds and tests; it never produced an exe). `.gitignore` is now .NET-only.
- CI actions moved off deprecated Node.js 20 (checkout v5, setup-dotnet v5, upload-artifact v6).

### Installer
- One-click per-user setup (`ObsidianMM-Setup-…-unsigned.exe`, Inno Setup): no admin rights, Start menu shortcut, Settings → Apps entry; uninstall keeps your data folder. Built and install/upgrade/uninstall-tested on every CI run.

### Phase 19 — Release candidate (not released)
- CI builds an unsigned, self-contained win-x64 zip with SHA-256 checksums, a per-file hash manifest, a CycloneDX SBOM and generated third-party notices; licences are checked against an allow-list.
- Secret scan of the whole history (gitleaks, pinned) and NuGet vulnerability scan on every run.
- Clean-install test: unpack, self-check, two real starts, nothing written to the app folder, nothing left after removal.
- `--measure` mode for startup, memory, idle CPU and theme-switch timings. Every project's lock file now includes win-x64.
- Release policy (docs/RELEASE.md) and gate audit (docs/RELEASE_AUDIT.md): HOLD on owner gates.

### Phase 18 — Stellar Blade (real-game check optional)
- Second adapter: Stellar Blade PAK and IoStore mods in `SB\Content\Paks\~mods`; scripts, Blueprint and native mods refused.
- Choose which added game every page works on ("Use this game"), remembered across restarts; switching drops the old game's plan, preview and results.
- A Nexus file downloaded for one game is refused for another.

### Phase 17 — Diagnostics
- Mod Doctor with evidence-based findings and no score; pre-launch checks that refuse to launch on blockers.
- Verified save snapshots with pins, retention, previewed restore and undo. Schema v9.
- Storage manager with reviewed removal of unused archives; redacted local logs and a redacted report you can save.

### Phase 16 — Profiles
- Several profiles per game; previewed, all-or-nothing switching with undo; the top bar shows the active profile.
- Test profiles that remember where you came from ("Go back").
- "Needs" and "conflicts with" relationships between mods; cycles are refused and changes run in dependency order.
- Last Known Good: mark a setup that works and restore it later, only from mods still installed with a verified library copy.
- Profile metadata export/import: versioned, strictly validated JSON with no archives or paths; import never installs or switches. Schema v8.

### Phase 15 — Frameworks (real-game check pending)
- UE4SS and CSharpLoader for Wukong, plus UE4SS Lua/C++ mods and CSharpLoader C# mods, in exact known layouts only.
- Code installs need the framework folder check, a separate consent each time and Balanced security; they are never auto-approved.
- Frameworks are enabled before their mods and removed after them; a hand-installed proxy DLL is never replaced. Frameworks page. Schema v7.

### Phase 14 — Updates (live check pending)
- Version per Nexus-downloaded mod, pins, opt-in update checks (off by default) following the author's replacement chain.
- A newer file is added as a disabled version; a previewed version switch deploys it, and switching back or Undo rolls back.
- Compatibility notes per game build, cleared when the game updates. Schema v6.

### Phase 13 — Downloads (real browser check pending)
- Persistent download queue: one at a time, retries with backoff, rate-limit waits, cancel and retry, restart reconciliation, no duplicate downloads.
- Validated resume (size, ETag/Last-Modified, `If-Range`).
- Optional watched download folders: only finished archives are taken, copied into the library and never moved. Schema v5.

### Phase 12 — Nexus Mods (live check pending)
- Opt-in connection with your personal API key, checked with Nexus Mods and stored with DPAPI. Requests identify ObsidianMM as the API Acceptable Use Policy requires, respect rate limits and never follow redirects.
- Strict nxm:// link parsing, an opt-in per-user link handler and single-instance hand-off.
- HTTPS-only downloads from Nexus CDN hosts, with resume and size limits, into the library; finished downloads go to My Mods for checking.
- Tested with simulated Nexus responses only.

### Phase 11 — Wukong verification (real-game smoke test pending)
- Per-PC verification check: backs up `~mods`, writes and removes a probe file through the deployment pipeline, and proves nothing else changed. The result is bound to the game build.
- Full local workflow tested on a copy of the Wukong folder layout. Owner smoke-test guide added.

### Phase 10 — Lifecycle
- Enable, disable, uninstall, reinstall, repair (changed files backed up first), bulk actions with per-mod results, Vanilla Mode and undo. Schema v2.

### Phase 09 — Installation
- Safe Install, Smart Auto (opt-in, scoped rules) and Advanced Manual; mandatory blockers in every mode; exact plan approval bound to plan, archive, game build and settings; dry run for unverified games.

### Phase 08 — Classification
- PAK and IoStore recognition, options, refusal of code mods, conflict scan and dependency checks.

### Phase 07 — Deployment engine
- Journaled transactions with verified copies, backups, file ownership, link checks, game-running and stale-plan refusal, and crash recovery tested at every fault point.

### Phase 06 — Archives
- ZIP, 7z and RAR staging with path, size, count and ratio limits; blocked file types; Microsoft Defender scan; nothing is executed.

### Phase 05 — Game detection
- Black Myth: Wukong detection via Steam (registry, `libraryfolders.vdf`, `appmanifest_2358720.acf`), Epic manifests and manual folder selection.
- Install validation (required files, no links or junctions, subfolder root suggestion); bounded KeyValues parser.
- Moved, missing and ambiguous installs are reported and never resolved without confirmation.
- Games page; storage starts with the app.

### Phase 04 — Storage
- SQLite schema v1 (24 tables) with forward-only migrations, pre-migration backup, rollback and downgrade refusal.
- Immutable, content-addressed SHA-256 archive library; private ACL folders; DPAPI secret store; persistent task queue with crash reconciliation.

### Phase 03 — Themes
- Seven themes with live preview, Apply/Cancel/Reset, glow control and reduced effects; WCAG 2.2 AA contrast tested for every theme.
- PerMonitorV2 DPI awareness; CI-rendered screenshot evidence.

### Phase 02 — UI shell
- Ten pages with honest empty states, Ctrl+K command palette, collapsible right panel and task panel.

### Phase 01 — Foundation
- Added the .NET 10 modular solution (`ObsidianMM.slnx`): Core, Application, Infrastructure, Deployment, Games, Providers and the WPF Desktop shell.
- Pinned the SDK (`global.json`) and packages (`Directory.Packages.props`, central management, lock files).
- Added Windows GitHub Actions CI: restore, Release build, format check, tests and a startup self-check.
- Added architecture tests that enforce the layering rules and a startup self-check.
- No mod management features yet. See docs/PROGRESS.md for verified results.

### Phase 00 — Planning baseline
- Corrected premature V3.0 implementation and release claims; no V3.0 binary or CI results verified.
- Proposed Windows C#/.NET 10 WPF architecture in place of the unimplemented Python specification.
- Defined local-first operation and opt-in Nexus Mods networking, approved Obsidian Glass UI, development stages and acceptance gates.
- Disabled the obsolete Python executable builder pending an actual .NET implementation.

