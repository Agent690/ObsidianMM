# V3.3 progress ledger

> **History, kept as written.** The record of phases 00–19. Current work is recorded in [stabilization/HANDOVER.md](../stabilization/HANDOVER.md). Moved here from `docs/` on 2026-12-02; only relative links were adjusted.

Phase 00: documentation prepared for review; owner merged PR #2 (commit d55b0a2). Earlier V1 planning PR merged. No application build, security tests, live game tests or Nexus registration verified at that point.

## Phase 01 — Foundation
Branch: `feature/phase-01-foundation`. Status: **PASS pending owner review** (CI evidence below; not merged).

### Implemented
- `ObsidianMM.slnx` with `src/ObsidianMM.{Core,Application,Infrastructure,Deployment,Games,Providers,Desktop}` and `tests/ObsidianMM.{Core,Integration}.Tests`, following blueprint section 3. Infrastructure, Deployment, Games and Providers hold only assembly markers until their phases.
- `global.json` pins SDK 10.0.100 with `latestPatch` roll-forward (CI resolved 10.0.115). `Directory.Packages.props` pins all packages centrally with transitive pinning; `packages.lock.json` committed per project, CI restores with `--locked-mode`.
- `Directory.Build.props`: nullable, warnings as errors, analyzers (`AnalysisLevel` latest), code style enforced in build, deterministic, x64.
- WPF Desktop composition root (Microsoft.Extensions.DependencyInjection with build-time validation), Obsidian Cyan token dictionary and a startup window that states no mod features are available.
- `ObsidianMM.exe --self-check`: composes services, resolves the shell, exits 0/1 without showing UI. Performs no filesystem, network or game operations.
- `.github/workflows/ci.yml` on `windows-latest`: restore (locked), Release build, `dotnet format --verify-no-changes`, tests, self-check, test-result upload.
- `build_exe.bat` now runs restore/build/test/self-check (no packaging). README build section, CHANGELOG and NOTICE (package licenses) updated.

### Commands (CI, windows-latest)
```
dotnet restore ObsidianMM.slnx --locked-mode
dotnet build ObsidianMM.slnx --configuration Release --no-restore
dotnet format ObsidianMM.slnx --verify-no-changes --no-restore
dotnet test ObsidianMM.slnx --configuration Release --no-build
ObsidianMM.exe --self-check
```

### Results
- Run 46402914901 (commit a48cd75, unlocked restore because lock files did not exist yet): build succeeded, 0 warnings, 0 errors; format check passed; tests 20 passed / 0 failed / 0 skipped (Integration.Tests 14, Core.Tests 6); self-check exit code 0.
- Run 46403310104: same results; generated lock files emitted to the log and committed in the following commit.
- Run 46403863959 (commit 78392ea, **locked-mode restore**): build succeeded, 0 warnings, 0 errors; format check passed; tests 20 passed / 0 failed / 0 skipped; self-check exit code 0.

### Developer tool setup (added on request)
- `setup-dev.bat` / `tools/setup-dev.ps1`: one-step winget/npm install of the .NET 10 SDK, Git, GitHub CLI, PowerShell 7, Windows Terminal, Visual Studio 2026 Community (.NET desktop workload), Node.js LTS, Claude Code and Codex CLI; `-IncludeOptional` adds VS Code, Inno Setup and DB Browser for SQLite. Skips installed tools; `-DryRun` previews.
- Run 46405339892: PSScriptAnalyzer lint passed; dry run passed on PowerShell 7 and Windows PowerShell 5.1, with real winget detection on the runner (e.g. Git detected as installed, .NET 10 SDK planned). A full non-dry install has **not** been run on a real PC.

### Not verified / risks
- Build was not run in the authoring workspace (no .NET SDK or NuGet access there); all evidence is from GitHub Actions Windows runners.
- No interactive UI review, DPI/contrast or performance measurement yet (Phases 02–03).
- No secret, dependency-vulnerability or license scanning in CI yet; SBOM is a Phase 19 gate.
- Self-check runs on a CI runner desktop session; not yet tried on a clean user machine.

## Phase 02 — UI shell
Branch: `feature/phase-02-ui-shell`. Status: **PASS pending owner review** for automated gates; **HOLD** on visual/accessibility review, which needs a person on Windows.

### Implemented
- `Navigation/PageCatalog.cs`: the ten approved pages (Overview, Games, My Mods, Nexus Mods, Downloads, Frameworks, Profiles, Backups, Diagnostics, Settings), each with an honest empty state and the phase that makes it functional. No other main pages.
- `ShellViewModel`: navigation, always-visible game context bar ("No game selected", "No profile", "Game status unknown"), right rail with user toggle and automatic collapse below 1200 px width.
- `CommandPaletteViewModel`: Ctrl+K palette with multi-word filtering over titles, categories and keywords. Arrow keys move, Enter runs and Esc closes. It lists only working commands (page navigation, right panel toggle).
- `TaskCenterViewModel`: task panel bound to an empty queue using the SMART_MOD_ENGINE task states. There is no sample data; the persistent engine arrives in Phases 04/07.
- `Themes/Controls.xaml`: shared styles (accent focus visual, glass panel at 80% opacity with no blur, navigation list, subtle button, chips, palette). All brushes use DynamicResource ready for Phase 03 palettes.
- Accessibility: AutomationProperties names on navigation, buttons, panels and palette. Heading levels on page titles. Visible focus outline. Selection shown with an accent bar plus bold text, not colour alone. Keyboard navigation in the list and palette.
- `--self-check` now shows the shell off-screen, renders every page and the palette, verifies the right rail collapses at 1000 px, then exits.
- New `tests/ObsidianMM.Desktop.Tests` (net10.0-windows).

### Results (CI, windows-latest)
- Run 46407927477 (commit for Phase 02, unlocked restore for the new test project only): build 0 warnings / 0 errors; format check passed; tests 44 passed / 0 failed / 0 skipped (Desktop.Tests 24, Integration.Tests 14, Core.Tests 6); self-check exit code 0.
- Run 46408317902 (**locked-mode restore**, all lock files committed): same results, 44 passed / 0 failed, self-check exit code 0.

### Not verified / risks
- No human has looked at the UI yet. Layout at 1280x720 / 1920x1080 / 2560x1440, 100–200% DPI scaling, WCAG contrast measurements and screen-reader behaviour need a Windows review before this gate is fully met.
- Icon glyphs rely on Segoe Fluent Icons (Windows 11) with Segoe MDL2 Assets fallback (Windows 10); not visually checked.
- GitHub Actions warns that actions/checkout, setup-dotnet and upload-artifact v4 target deprecated Node.js 20; bump in a follow-up.

## Phase 03 — Themes
Branch: `feature/phase-03-themes`. Status: **PASS pending owner review** for automated gates and contrast evidence; **HOLD** on real-monitor DPI review by a person.

### Implemented
- `Core/Appearance`: `ColorRgb` (sRGB, WCAG 2.2 relative luminance and contrast ratio), `ThemePalette` with token derivation, `ThemeCatalog` (seven stable IDs: cyan default, neon, crimson, phantom, imperial, titanium, celestial; identity colours exactly as in DESIGN_SYSTEM.md), `AppearanceSettings` with normalisation, `IAppearanceSettingsStore` port.
- Text colours are neutral (faint accent tint) and contrast-tested independently of accents. `AccentText` and `Focus` are lightened automatically until they reach 4.5:1 and 3:1 on every surface.
- `Infrastructure/Settings/JsonAppearanceSettingsStore`: `%LOCALAPPDATA%\ObsidianMM\appearance.json`. Writes go to a temp file and then replace the old one. Missing, corrupt, oversized (>64 KiB) or unknown values fall back to defaults; a corrupt file is left untouched for inspection. Cosmetic settings only; the SQLite Settings table arrives with Phase 04.
- `Desktop/Themes/ThemeService`: builds one frozen ResourceDictionary per palette and swaps it with a single assignment. All brushes are DynamicResource.
- Settings → Appearance: theme cards (swatches, description, measured text contrast, check mark plus border for selection), glow slider 0–100%, reduced-effects toggle (opaque panels, no glow), live preview, Apply / Cancel / Reset to defaults, "Unsaved changes" indicator and status line. Ctrl+K "Preview theme: …" commands preview only; nothing is saved without Apply.
- Glow is drawn on separate layers with no text, so text is never rendered through an effect.
- Dark, theme-aware scroll bars. Version label moved to its own line (it was truncated).
- `app.manifest`: PerMonitorV2 DPI awareness, `asInvoker` (no admin), Windows 10/11.
- Self-check now cycles all seven themes, toggles reduced effects and verifies Cancel restores the saved settings. It never saves.
- `--screenshots <dir>` renders PNG evidence; CI uploads it as the `ui-screenshots` artifact.

### Contrast evidence (minimum against canvas, secondary, panel and elevated surfaces; from CI test output)
| Theme | TextPrimary | TextSecondary | TextMuted | AccentText | Focus | Success | Warning | Error |
|---|---|---|---|---|---|---|---|---|
| cyan | 12.68:1 | 7.56:1 | 5.71:1 | 9.29:1 | 9.29:1 | 8.01:1 | 8.70:1 | 5.10:1 |
| neon | 12.11:1 | 7.19:1 | 5.44:1 | 10.95:1 | 10.95:1 | 7.49:1 | 8.13:1 | 4.77:1 |
| crimson | 11.82:1 | 6.88:1 | 5.21:1 | 4.69:1 | 3.18:1 | 7.90:1 | 8.58:1 | 5.03:1 |
| phantom | 13.23:1 | 7.75:1 | 5.82:1 | 4.65:1 | 4.15:1 | 8.86:1 | 9.61:1 | 5.64:1 |
| imperial | 12.32:1 | 7.27:1 | 5.52:1 | 6.59:1 | 6.59:1 | 7.84:1 | 8.51:1 | 4.99:1 |
| titanium | 12.48:1 | 7.44:1 | 5.61:1 | 8.14:1 | 8.14:1 | 7.85:1 | 8.52:1 | 5.00:1 |
| celestial | 12.49:1 | 7.35:1 | 5.59:1 | 5.82:1 | 5.82:1 | 7.99:1 | 8.67:1 | 5.09:1 |

Required: TextPrimary 7:1; other text 4.5:1; Focus 3:1. OnAccent (button text on accent fill) is also tested at 4.5:1 or above. Deviation from DESIGN_SYSTEM.md: its original cyan muted text #6F8792 measures below 4.5:1 on the elevated surface, so muted text is now derived (#92A8B2 for cyan).

### Screenshot evidence (CI run 46410794921, artifact `ui-screenshots`)
Seven themes on Settings at 1280x720; My Mods at 1280x720 rendered at 100%, 150% (1920x1080 px) and 200% (2560x1440 px); 1920x1080 layout; reduced effects; command palette; 1000x700 narrow layout with the right rail collapsed. The screenshots were reviewed. Two defects found in the first run (truncated version label, light system scroll bars) are fixed.

### Results (CI, windows-latest)
- Run 46410794921: build 0 warnings / 0 errors; format check passed; tests 107 passed / 0 failed / 0 skipped (Core.Tests 47, Integration.Tests 36, Desktop.Tests 24 — counts as printed per project); self-check exit code 0; screenshots rendered.

### Not verified / risks
- DPI renders scale the same layout with RenderTargetBitmap. That is not the same as a real 150%/200% monitor; a person should check on real displays.
- The CI runner screen is 1024x768, so the live window is clamped there. Screenshots lay out at the intended size directly.
- Per-game theme preference (optional in DESIGN_SYSTEM.md) is deferred until games exist (Phase 05+).
- Screen-reader pass (Narrator) not done.

## Phase 04 — Storage
Branch: `feature/phase-04-storage`. Status: **PASS pending owner review**.

### Implemented
- **Layout** (`Core/Storage/StoragePaths`): two roots that must not overlap. `%LOCALAPPDATA%\ObsidianMM\State` holds the database, journal, secrets and database backups. `%LOCALAPPDATA%\ObsidianMM\Library` holds archives, temp, staging and backups. Relative, device (`\\?\`) and drive-root paths are rejected, and the overlap check ignores case.
- **Database** (`Infrastructure/Database`): SQLite (Microsoft.Data.Sqlite 10.0.11, SQLitePCLRaw 2.1.12) with WAL, foreign keys, busy timeout and no pooling. Schema v1 has 24 tables covering every blueprint §4/§12 table, with CHECK constraints on states, COLLATE NOCASE on Windows paths, a lower-case SHA-256 check, and a trigger that makes archive identity immutable. Foreign keys are RESTRICT, so referenced archives cannot be deleted. FileOwners keeps one row per owner of shared files.
- **Migrations**: forward-only and contiguous. Each migration and its `user_version` bump run in one transaction. Existing databases are backed up (SQLite online backup) before upgrading. A failed migration rolls back to the previous version. A database from a newer build is refused and left byte-for-byte unchanged.
- **Immutable library** (`FileContentLibrary`): streamed SHA-256 import into a private temp file, then a single move to `archives/<2 hex>/<sha256>.<ext>` and a read-only flag. Identical content is stored once. Imports have an 8 GiB default limit, support cancellation, and refuse links. Unknown extensions are stored as `.bin` (never executed). The user's original file is untouched. `Verify` reports Verified/Missing/Drifted and refuses paths outside the library. `ReconcileTemporaryFiles` removes only `*.partial` in the library's own temp folder.
- **Private ACLs** (`PrivateDirectory`): the current user and SYSTEM get full control and inheritance is removed. Links and junctions are refused.
- **DPAPI** (`DpapiSecretStore`): current-user scope with app- and name-specific entropy, so swapping blobs between names fails. Writes are atomic, plain-text buffers are zeroed, names are validated against `[a-z0-9._-]` (they cannot form paths), and size is bounded. Tampered blobs are rejected without an exception.
- **Task queue** (`SqliteTaskQueue`): idempotent enqueue by key, ordered single claim (`UPDATE … RETURNING`), bounded retries, cancellation only before start, and truncated errors. `ReconcileAfterRestart`: interrupted jobs that change game files become **recovery_blocked** (never retried blindly), jobs over their limit fail, and the rest are requeued.
- **Startup** (`StorageBootstrapper`): private folders, migration, temp cleanup and task reconciliation; idempotent. *Not yet called by the app*: wiring happens with the first consumer (Phase 05) so this phase adds no side effects to app start.
- The desktop task panel now uses the shared `Core.Tasks.TaskState`.
- CI: when dependencies change, the locked restore fails, regenerates the lock files, prints them for review, and the job fails until they are committed.

### Results (CI, windows-latest)
- Run 46412773673: failed at locked restore as designed (new packages); lock files regenerated and committed.
- Run 46413080068: build failed with CA1416 (Windows-only call reachable on all platforms in a test lambda); fixed by marking the test class Windows-only.
- Run 46413410062: build 0 warnings / 0 errors; format passed; **156 tests passed / 0 failed / 0 skipped** (Integration.Tests 73, Core.Tests 47, Desktop.Tests 36); self-check exit code 0. All 38 storage, security and recovery tests ran on Windows (DPAPI, ACL and junction tests executed, not skipped).

### Recovery evidence covered by tests
Interrupted import leftovers removed on restart with stored archives still verified; uncommitted DB transaction leaves no rows; failed migration rolls back and leaves a usable v1 database plus backup; newer schema refused unchanged; tampered or deleted archive detected; interrupted mutating task blocked for recovery; interrupted non-mutating tasks requeued or failed by attempt limit.

### Not verified / risks
- A real power-loss test (hard kill during write) was not performed; crashes are simulated by dropping connections and leaving partial files.
- File-level journal for game-file deployment is Phase 07; this phase only provides the folder and the Transactions/TransactionSteps schema.
- ACLs protect against other users, not against malware running as the same user (THREAT_MODEL.md residual risk).
- Archive size limit (8 GiB) and secret size limits are initial values for review.

## Phase 05 — Detection
Branch: `feature/phase-05-detection`. Status: **PASS pending owner review** for fixture gates. **HOLD** on a real-PC check: detection has only run against synthetic fixtures. No real Steam or Epic install has been scanned by CI, and the owner has not tested it yet.

### Implemented
- **Profile** (`Games/GameProfiles`): Black Myth: Wukong reference profile with Steam app 2358720, required `b1\Binaries\Win64\b1-Win64-Shipping.exe` and `b1\Content\Paks`, and mods path `b1\Content\Paks\~mods`. Sources: SteamDB, a Steam community crash report showing the executable path, and public mod guides. `IsVerified = false` until checked against a recorded game build. Epic matching uses the display name only, because the Epic app ID is unverified.
- **InstallValidator**: requires an absolute, real folder. Device paths, links and junctions (root or required parts) are refused, and every required file and folder must exist. If the user picks a subfolder, it suggests the real root (up to 4 levels).
- **Steam**: the client root comes from `HKCU\Software\Valve\Steam\SteamPath`. It then reads `libraryfolders.vdf` (modern and legacy formats) and only the profile's `appmanifest_2358720.acf`. `installdir` must be a single folder name, so a crafted manifest cannot point outside `steamapps\common`. Disconnected library drives produce a warning.
- **KeyValues parser**: bounded (1 MiB, depth 16, 50k nodes, 4096-char tokens). Malformed input raises a format error and is skipped with a warning.
- **Epic**: reads `%ProgramData%\Epic\EpicGamesLauncher\Data\Manifests\*.item` (up to 1000 files, 1 MiB each, JSON depth 16). Malformed or oversized manifests are skipped with a warning.
- **GameScanner** (decision logic only, never writes): merges the same folder reported by several launchers in any letter case. Confirmed installs are reported **Present**, **Moved** (old folder gone and exactly one valid install elsewhere; suggested, not applied) or **Missing** (with "several possible new locations" when it cannot tell). Two or more new valid installs are reported **ambiguous**, and nothing is chosen.
- **Persistence** (`SqliteGameRepository`): Games, Installations (case-insensitive unique root) and DetectionCandidates (upserted).
- **Startup**: storage now initialises at app start (private folders, migration, cleanup, task reconciliation). Errors show a dialog and the app closes without changing anything. Scans never run automatically; only when the user clicks.
- **Games page**: Scan for games, Add game folder (Windows folder picker), "Use <root> instead" suggestion, Add game, and Use new folder for moved installs. Adding re-validates the folder first. The game context bar shows the active game. Ctrl+K has "Scan for games".
- **CI isolation**: self-check and screenshots use a throwaway temp folder. The self-check uses no detectors; screenshots use a synthetic Steam fixture labelled build "fixture".

### Results (CI, windows-latest)
- Run 46415435857: failed `dotnet format` (using order in a test file); fixed. All files' using order is now checked locally before pushing.
- Run 46415959737: build 0 warnings / 0 errors; format passed; **201 tests passed / 0 failed / 0 skipped** (Integration.Tests 109, Desktop.Tests 56, Core.Tests 36 — counts as printed per project); self-check exit code 0; screenshots rendered, including Games before scan, fixture found and fixture added. Screenshots were reviewed; card text running under the action button was fixed by adding a 16 DIP margin.

### Fixture scenarios covered
Secondary Steam library; Epic by display name; manifest pointing to a missing folder; folder missing the executable; Steam and Epic both valid (ambiguous, nothing chosen); the same folder from both launchers in different case (one candidate); confirmed install still present; moved install (suggested, not applied, confirmation updates the path); missing with no or several replacements; disconnected library drive; crafted `installdir` path escapes; malformed VDF, Epic JSON and oversized manifest; no launchers installed; manual valid folder, subfolder suggestion, relative/device paths, unrelated folder, junction refused; duplicate add in different case; folder changed between scan and add.

### Not verified / risks
- Not yet run on a real PC with Steam or Epic. The Wukong profile is unverified (`IsVerified = false`); a real build ID and store must be recorded before Phase 11 deployment.
- Epic detection by display name could miss a localised or renamed title.
- Only the Steam registry path is used; a portable Steam install elsewhere needs the manual folder option.

## Phase 06 — Archives
Branch: `feature/phase-06-archives`. Status: **PASS pending owner review** for fixture gates. **HOLD** on real mod archives from Nexus, which have not been tried; the owner should check a few.

### Implemented
- **Entry-name rules** (`Core/Archives/ArchivePathRules`): reject `..` and `.`, absolute, rooted, drive-relative, UNC and `\\?\` device paths; `:` (blocks NTFS alternate data streams); `< > " | ? *`; control characters; invalid Unicode; reserved device names in any form (CON, con.txt, COM1–9, LPT1–9 and superscript variants); trailing dot or space; leading space; empty segments; more than 32 levels; segments over 200 or paths over 240 characters. Names are normalised to NFC.
- **Collisions**: case-insensitive plus NFKC keys catch `Mod.pak`/`MOD.PAK`, composed/decomposed `é` and full-width look-alikes. A file named like a folder (`data` and `data\x`) is refused.
- **File types** (`FileTypePolicy`): installers, scripts, shortcuts and registry files (`.exe .msi .bat .cmd .ps1 .vbs .js .lnk .reg .hta .jar` and more) are **never extracted** and are listed as blocked. `.dll .asi .lua` are staged but flagged as game-loaded code needing separate review. Extensions are a filter, not malware detection.
- **Stager** (`Infrastructure/Archives/ArchiveStager`, SharpCompress 0.50.11):
  1. The format comes from signature bytes (ZIP, 7z, RAR); otherwise only a loose `.pak` is accepted. Extensions are not trusted.
  2. Pass 1 validates **every** entry before anything is written. Encrypted, multi-volume, symlink (Unix mode 0xA000) and Windows reparse (0x400) entries are refused, plus unsafe names, collisions, more than 20,000 entries and declared sizes over the limits.
  3. Free disk space must stay 512 MiB above the declared total.
  4. Pass 2 extracts entry by entry (solid archives sequentially) with **live** limits on actual bytes per file (2 GiB) and in total (2 GiB default), plus a 15-minute time limit and cancellation. Files are created with CreateNew (never overwritten), each one's path is re-checked to be inside staging, and SHA-256 is computed per file. Any entry that was not validated in pass 1 is refused.
  5. Staging goes into a private (user + SYSTEM ACL) folder `Library\staging\<id>` with a marker file. Any failure deletes it. Cleanup only deletes marked folders directly inside the staging root. Crash leftovers are removed at startup.
- **Malware screening** (`DefenderScanner`): `MpCmdRun.exe -Scan -ScanType 3 -File <staging> -DisableRemediation`, using the newest Defender platform build, then the in-box copy. Only exit code 0 counts as "no threats detected"; Defender also uses exit 2 for failures, so other codes are a threat only when the output says so, and otherwise "failed". A threat deletes the staging folder. Unavailable or failed scans are reported and do not allow automation. No exclusions and no setting changes are made.
- **My Mods page**: "Check a mod archive…" unpacks, scans and lists files with Data/Code labels, blocked entries, the code warning and the scan verdict ("no threats detected" is shown with "does not prove the mod is safe"). The temporary copy is **always deleted** after the report. Cancel is supported, and Ctrl+K has "Check a mod archive".

### Results (CI, windows-latest)
- Run 46427253490: locked restore failed as designed (new package); lock files committed.
- Runs 46427499493 and 46427735439: two compile errors (a byte-span literal picked the wrong overload; an interpolated-string concatenation); fixed.
- Run 46428054259: 8 stager tests failed. ZIP extraction used SharpCompress's sequential reader, which did not work for non-solid archives (7z and loose .pak passed). Fixed: non-solid archives are extracted entry by entry; the sequential reader is used only for solid archives.
- Run 46428478253: build 0 warnings / 0 errors; format passed; **313 tests passed / 0 failed / 0 skipped** (Integration.Tests 144, Core.Tests 99, Desktop.Tests 70); self-check exit code 0 (now also checks a fixture archive end to end and confirms a traversal archive is refused). **Real Defender smoke test on the runner: NoThreatsDetected on an empty folder** (`DEFENDER-SMOKE` in the log).
- Screenshots reviewed: the archive report and the refused-traversal card render correctly; blank space under the refused card was removed.

### Attack fixtures covered
Traversal (`../`, nested `..`), absolute, drive and `C:` paths, ADS, reserved names, trailing dot; case-only and Unicode look-alike duplicates; file/folder clash; Unix symlink and Windows reparse entries; too many entries; compression bomb; single oversized file; low disk space; time limit; cancellation; wrong-extension files (text named `.zip`, executable named `.rar`, tar); damaged ZIP; reserved marker name; detected threat (staging deleted); unavailable or failed scan (reported); cleanup ignores foreign folders and folders outside staging; the original archive is unchanged; real 7z fixture; loose `.pak`.

### Not verified / risks
- RAR extraction is untested (no RAR fixture can be created here); the signature is detected and SharpCompress supports reading it.
- Encrypted-archive refusal is untested (no encrypted fixture could be generated); the check uses SharpCompress `IsEncrypted`.
- The parser runs in-process. A restricted parser worker (THREAT_MODEL.md "consider") is not implemented; residual risk is documented.
- Defender reports "no threats detected" for known signatures only. With third-party antivirus, Defender may report "failed" and the result is shown as not scanned.
- Nested archives are kept as files and not extracted.

## Phase 07 — Deployment
Branch: `feature/phase-07-deployment`. Status: **PASS pending owner review**. Not yet reachable from the UI (installation arrives with Phases 09–11), so no real game folder can be changed by this build.

### Implemented
- **Single writer** (`Deployment/DeploymentCoordinator`): the only code that changes game files. Pipeline: plan → preview → per-installation lock (`State\locks\<id>.lock`, exclusive) → game-running check → recovery-pending check → revalidation (plan hash, every target's current hash and owners, every source's hash) → database transaction row → journal begin → steps → single database commit → journal commit.
- **Steps**:
  - **Add** writes a verified copy to a deterministic temp file next to the target, re-checks the folder chain for links, renames without overwrite, then verifies the hash.
  - **Remove** first copies a verified backup to `Library\backups\tx-<id>\<seq>.bak`, journals the intent, re-checks the hash and deletes.
  - **AddOwner/RemoveOwner** change ownership only.
- **V1 rules**:
  - Targets must be inside the profile's mods folder (`b1\Content\Paks\~mods` for Wukong). Game executables, base paks and saves are refused.
  - Files ObsidianMM did not install are never overwritten or deleted.
  - Managed files changed outside the app (drift) are never overwritten or deleted.
  - Identical shared files gain an owner instead of being rewritten, and a file is removed only when its last owner leaves.
  - Different content for an owned path is refused (no load-order guessing).
- **Path safety**: entry-name rules; every existing folder from the game root down must be a real folder (no junctions or links), re-checked right before the rename; targets that are links or have more than one hard link (`GetFileInformationByHandle`) are refused.
- **Journal** (`DeploymentJournal`): one JSON line per record, `fsync`ed before the change it describes. A torn final line is ignored. Finished journals move to `journal\completed`.
- **Errors and cancellation** during a change are undone in-process (`DeploymentFailedException.RolledBack`).
- **Startup recovery** (`Recover`, run before the UI loads):
  - database committed → roll forward;
  - otherwise undo newest-first, checking the disk before every action: delete our own temp files, delete our added file only if its hash matches, restore removed files only from a verified backup;
  - disk that doesn't match the journal (changed by someone else, or a backup missing or damaged) → the transaction is **recovery_blocked** and the installation is locked against further changes (emergency lockdown);
  - running database rows without a journal are closed;
  - recovery is idempotent, and safe if it crashes itself.
- **Store** (`SqliteDeploymentStore`): ownership in FileOwners (per mod file, case-insensitive paths); ownership changes and the commit mark in one SQLite transaction.
- **Game running** (`ProcessGameRunningProbe`): Wukong process names `b1-Win64-Shipping` and `b1`. If the process path can't be read, it is treated as running.
- **Startup**: recovery result is shown in the right panel's Diagnostics line.

### Results (CI, windows-latest)
- Run 46430783112: `dotnet format` whitespace in switch sections; fixed.
- Run 46431124538: build 0 warnings / 0 errors; format passed; **374 tests passed / 0 failed / 0 skipped** (Integration.Tests 205, Core.Tests 99, Desktop.Tests 70); self-check exit code 0. **61 deployment tests** ran, including **30 crash-matrix cases**.

### Failure-injection evidence (TEST_PLAN.md)
- **Install**: crash after begin; after intent, temp write, rename and done for each of 3 steps; before and after the database commit (15 cases). Each is followed by a restart and recovery: the folder is byte-identical to before (temp files included) with no owners, or fully installed with owners when the database had committed. A second recovery has nothing to do.
- **Uninstall**: the same at backup, intent, delete and done for each of 3 steps, plus begin and commit points (15 cases). Each recovers to exactly the installed state, or fully removed.
- Crash during recovery (3 positions) and three repeated crashes on restart both converge to the original folder.
- File replaced by the user before restart, or backup deleted: recovery **blocks** instead of guessing, and new plans for that installation are refused.
- Real I/O error and cancellation mid-install are undone in-process.
- Torn journal line; orphan database transaction; someone else's `.tmp` file left untouched.
- Also covered: unmanaged collision, outside the mods folder (executable, base pak, save), unsafe paths, shared ownership lifecycle, conflicting owner, drift, stale plan (disk changed, plan tampered, source swapped), game running, concurrent lock, hard-linked target, junction inside the mods folder.

### Not verified / risks
- Not wired to any UI action yet; first real use is Phases 09–11 with an owner-approved, backed-up real-game smoke test.
- An external process can still launch the game between the check and a write (documented residual risk); a detected launch during deployment is not yet monitored.
- Multi-file atomicity is by journal and recovery, not by the filesystem (blueprint: "no promises of perfect atomicity").
- Empty folders created by an undone install are left in place (harmless; not deleted, to avoid removing folders ObsidianMM did not create).
- Backup retention and cleanup are Phase 17; backups currently accumulate.

## Phase 08 — Classification
Branch: `feature/phase-08-classification`. Status: **PASS pending owner review**. **HOLD** on real Nexus archives: the classification rules have only seen synthetic layouts.

### Implemented
- **Classifier** (`Games/Classification/UnrealPackageClassifier`) for Unreal games that load mods from `~mods`, applied in order:
  1. Documentation (txt, md, pdf, rtf, nfo, html, images) is ignored and never deployed.
  2. DLL/ASI → **Framework**; Lua or `LogicMods` → **Script mod** requiring UE4SS. Both are **unsupported** until Phase 15.
  3. Any other unrecognised file (ini, json, bin…) → **Unknown**: stop and list the files. Nothing is guessed.
  4. `.pak/.utoc/.ucas/.sig` map into the profile's mods folder. Anything after an existing `~mods` folder is kept (`~mods\Sub\X_P.pak`); otherwise files go straight into `~mods`. Paks packed for the main `Paks` folder go into `~mods` with a warning.
  5. IoStore needs complete `.pak + .utoc + .ucas` sets. A `.sig` without its `.pak` stops, and so do duplicate targets. A missing `_P` suffix only warns.
  6. Payload in more than one folder becomes **options**. They are exclusive if any two would install the same file name, otherwise combinable. Option names drop the `b1\Content\Paks` suffix.
  7. An order-independent fingerprint (SHA-256 over path:hash) is kept for later matching.
- **Results** (`Core/Classification`): `Ready`, `NeedsChoice`, `Unsupported`, `Unknown`. `Resolve()` enforces exactly one option for exclusive choices, refuses unknown option ids, and never resolves unsupported or unknown packages.
- **Dependencies** (`DependencyChecker`): missing requirements, too-old versions (compared part by part, so "1.2" = "1.2.0"), unparseable versions reported as unknown (never as satisfied), each incompatible pair once, and cycles (including self-requirements) once. Only declared relationships are known.
- **Conflicts** (`Deployment/ConflictScanner`, read-only): files ObsidianMM did not install (blocks), another mod with different content (blocks), identical shared files (not blocking), and targets outside the mods folder (reported). The note that **internal asset conflicts cannot be detected** is always shown.
- **My Mods report** now shows: what the archive is, its status, where each file would go, the options, notes and requirements, and conflicts against the active game.

### Results (CI, windows-latest)
- Run 46433190680: 1 failure. `System.Version` treats "1.2" as older than "1.2.0"; replaced with part-by-part comparison.
- Run 46433818727: build 0 warnings / 0 errors; format passed; **417 tests passed / 0 failed / 0 skipped** (Integration.Tests 231, Core.Tests 114, Desktop.Tests 72); self-check exit code 0 (now also checks fixture archives end to end: unsupported script mod, ready IoStore set, options choice).
- Screenshots reviewed: an IoStore fixture is shown as ready with three target paths and a blocking conflict with a hand-placed file in the fixture game; an options fixture is shown as a choice between two alternatives.

### Not verified / risks
- Rules are based on common Wukong/Unreal mod layouts, not yet tested on real Nexus archives; some valid mods may be classified as Unknown (which stops safely).
- Mods that need files outside `~mods` (for example Engine.ini tweaks) are deliberately Unknown.
- No mod manifest format is read yet; dependency checks will be fed by Nexus metadata and user declarations in later phases.

## Phase 09 — Installation
Branch: `feature/phase-09-installation`. Status: **PASS pending owner review**. Real-game installs stay **blocked** by design: the Black Myth: Wukong profile is unverified, so it gets a dry run only until the owner-approved, backed-up smoke test in Phase 11.

### Implemented
- **Install modes** (`Core/Installation/InstallPolicy`):
  - **Safe Install** is the default. Every install shows the exact plan and waits for a click.
  - **Smart Auto** is opt-in. It skips the click only when all of these hold: a scoped rule is enabled for that installation, the rule covers the package kind (PAK and IoStore mods only), the rule matches the current rules version, the scan completed with no threats, classification is Ready, and there is nothing to review. Otherwise it falls back to asking and says why.
  - **Advanced Manual** works like Safe Install and also lets the user leave individual files out.
- **Security profiles:** Balanced is the default. Maximum requires a completed clean scan.
- **Mandatory blockers** (identical in every mode, cannot be turned off): unverified game profile, threat detected, unknown or unsupported package, any game-loaded code (DLL/ASI/Lua), no files selected, blocking conflicts, Maximum security without a clean scan, and file exclusion outside Advanced Manual.
- **Review items** need an explicit "I have reviewed this — install": scan unavailable, failed or not run; classifier warnings; identical files shared with another mod; files left out; options chosen.
- **Approval binding:** an approval covers the plan hash, archive SHA-256, game build and policy revision (rules version, mode and security). `Install` re-checks all of them, re-verifies the library copy, and then the deployment coordinator re-checks the disk, the running game and any pending recovery. Changing settings after a preview voids the approval.
- **InstallService** (`Deployment/InstallService`): imports into the immutable library, stages from the library copy (not the download), then classifies, applies the chosen options and exclusions, runs the conflict scan, makes the policy decision and builds the exact plan. The mod is registered as pending only if the policy allows the install. Then it deploys and records the mod. Cancel removes pending rows and the staging copy; the library keeps the archive.
- **Persistence** (`Infrastructure/Installation`):
  - **Mod registry:** Archives, Mods, ModVersions and ModFiles rows. "Pending" means no profile entry yet; installing adds an enabled entry in a Default profile.
  - **Discarding pending rows** is idempotent and refuses anything installed or owning files.
  - **Leftover pending rows** from a crash are removed at startup.
  - **Install settings** live in the Settings table; damaged values fall back to the safe defaults.
  - **Smart Auto rules** live in the AutomationRules table, are revocable, and keep a history of revoked rules.
- **My Mods UI:**
  - Mode and security selectors and the Smart Auto rule toggle (shown only in Smart Auto).
  - **Preview install**, with option checkboxes (exclusive options allow one at a time) and file checkboxes (Advanced Manual only).
  - Blockers, review items, the exact plan, an Install button (hidden for dry runs) and **Discard preview**.
  - Each change rebuilds the preview and voids the earlier approval.

### Results (CI, windows-latest)
- Run 46438069068: build error (missing `using` in a test file).
- Run 46438863299: 2 test failures. A refusal message was overwritten by the preview refresh, and an old status text was still asserted. Both fixed.
- Run 46441740505 (head of branch):
  - Build: 0 warnings / 0 errors; format passed.
  - Tests: **481 passed / 0 failed / 0 skipped** (Integration.Tests 264, Core.Tests 134, Desktop.Tests 83).
  - Self-check exit code 0.
- Screenshots reviewed:
  - The fixture Wukong game shows **dry run only**, with the "not verified" blocker and the blocking unmanaged-file conflict.
  - A chosen option shows the exact one-line plan, with no Install button.

### Evidence (TEST_PLAN.md)
- **End-to-end installs** into temporary fixture game folders, using a verified copy of the profile: PAK and IoStore installs, an option choice, Advanced Manual exclusion, and sharing an identical file with another mod.
- **Gates:**
  - Unverified profile (dry run only, nothing registered, game folder unchanged)
  - Unmanaged collision
  - Script mod
  - Unknown layout
  - Threat (archive rejected before planning)
  - Maximum security without a clean scan
  - Running game (refused, nothing registered)
- **Approvals and stale plans:** a forged plan hash, a different game build and changed settings are each refused. A file dropped into the game folder after the preview makes the plan stale.
- **Automation opt-in, revocation and policy change:** no rule, a rule for another package kind, an incomplete scan (three verdicts), a revoked rule, and a rule outside Smart Auto mode all fall back to asking. Rules cannot cover script or framework packages.
- **Cleanup:** cancel leaves no Mods, ModVersions, ModFiles or staging, and the library copy stays verified. Orphan cleanup keeps installed mods. Installed versions cannot be discarded.
- **Policy unit tests:** every mandatory gate is checked in all three modes.

### Not verified / risks
- No real game has been changed. Real installs need Phase 11: the owner-approved smoke test with backups, which then flips `IsVerified`.
- Install is not reversible from the UI yet. Uninstall, disable and undo come in Phase 10 (the coordinator already supports uninstall plans).
- The Smart Auto rule covers PAK and IoStore mods per installation. Narrower scopes (author, source) need provider metadata (Phase 12+).
- The UI install path has only been tested with fakes and in the CI screenshot harness, not by hand on a desktop.

## Phase 10 — Lifecycle
Branch: `feature/phase-10-lifecycle`. Status: **PASS pending owner review**. As in Phase 09, the unverified Black Myth: Wukong profile blocks every change to the real game folder; all lifecycle changes are proven on temporary fixture games only.

### Implemented
- **Actions** (`Deployment/ModLifecycleService`). Every action first builds an exact plan; nothing changes until Apply, and the coordinator re-checks the disk before each change.
  - **Disable** removes the mod's files but keeps its registration and archive.
  - **Enable** deploys the files again from the library copy, after re-verifying its hash and re-staging it.
  - **Uninstall** removes the files and the registration; the archive stays in the library.
  - **Reinstall** is disable, then enable from the library copy.
  - **Repair** puts back files that are missing or were changed outside ObsidianMM.
- **Repair** uses a new coordinator step (`Restore`, `PlanRepair`):
  - It never overwrites silently. Changed files are listed in the plan for review, and the changed copy is backed up in the transaction's backup folder before it is replaced.
  - Ownership does not change. Repair refuses files ObsidianMM does not own.
  - Crash recovery undoes a repair: the backup goes back, or a restored missing file is removed again.
- **Shared ownership:** a shared file stays until its last owner leaves. The store now commits owner removals before additions.
- **Bulk actions** (enable, disable or uninstall selected mods; repair all):
  - Each mod's plan is rebuilt just before it runs, so mods sharing a file are handled correctly. The first mod only releases its ownership; the last one removes the file.
  - Results are reported per mod.
  - A running game, pending recovery, a busy lock or a failed rollback stops the run, and the remaining mods are reported as not attempted.
- **Vanilla Mode** disables every enabled managed mod and remembers which ones. Leaving it re-enables exactly those. Files ObsidianMM did not install are never touched.
- **Undo** reverses the last change:
  - install → uninstall
  - enable ↔ disable
  - uninstall → register again from the library and redeploy if the mod was enabled
  - Vanilla Mode on ↔ off

  History is kept in a new schema **v2** table, `LifecycleHistory`. The migration takes a database backup first. Undo itself is not recorded, so the next undo goes one step further back.
- **My Mods UI:**
  - An installed-mods list with Enable/Disable, Repair, Reinstall and Uninstall on each mod.
  - Selection checkboxes and bulk buttons, plus Check files, Repair all, Vanilla Mode and Undo.
  - A plan panel with blockers, exact steps and notes, and Apply/Cancel; results are shown per mod.

### Results (CI, windows-latest)
- Run 46448896814: format failure (braces in `case` blocks). Fixed.
- Run 46451040765 (head of branch):
  - Build: 0 warnings / 0 errors; format passed.
  - Tests: **533 passed / 0 failed / 0 skipped** (Integration.Tests 307, Core.Tests 134, Desktop.Tests 92).
  - Self-check exit code 0.
- Screenshot `mymods-8-installed-enable-blocked.png`: a disabled fixture mod (registered directly in the throwaway screenshot database, since the unverified fixture game cannot receive a real install) shows its exact Enable plan, blocked because the game is not verified, with no Apply button.

### Evidence (TEST_PLAN.md)
- **Crash recovery during repair:** 15 cases (changed and missing files × each fault point, from AfterBegin to AfterDatabaseCommit). Each case ends either exactly as before the repair or, after the database commit, as repaired. Recovery is never blocked, and owner rows are unchanged.
- **Repair:**
  - A missing file is restored.
  - A changed file is backed up and then restored.
  - An intact file needs no steps.
  - A file ObsidianMM does not own is refused.
  - A plan goes stale if the file changes again after the preview.
- **Lifecycle on fixture games:**
  - Disable then enable; uninstall keeps a verified library copy; uninstalling a disabled mod changes nothing on disk.
  - Reinstalling an IoStore set; already-disabled mods are skipped.
  - Enable is refused when the library copy is gone.
- **Shared ownership:**
  - A shared file stays until its last owner is disabled.
  - Bulk disable of two mods sharing a file removes the file and leaves no owner rows.
  - Bulk enable of two such mods writes the file once, with two owners.
- **Bulk runs:**
  - Partial results are reported (one mod blocked by a hand-placed file, the other applied).
  - A running game stops a bulk run with nothing changed.
- **Vanilla Mode:** only managed mods are disabled, the hand-placed file is untouched, exactly the previous set is restored, and Vanilla Mode cannot be turned on twice.
- **Undo:** of install, disable, uninstall (registered and deployed again) and Vanilla Mode; "nothing to undo" is reported.
- **Gates:** an unverified game blocks lifecycle changes; a cancelled plan leaves no staging behind.
- **Database:** a v1 database upgrades to v2 with a backup and keeps its data. The migration rollback tests now use whatever the latest schema version is.

### Not verified / risks
- Nothing has run against a real game yet. That needs the Phase 11 owner-approved smoke test.
- Undo covers only the last change, one step at a time. Repair and reinstall cannot be undone; repair keeps the replaced copies in backups.
- A bulk run's approval covers the set of mods and actions. The individual plans are rebuilt at run time, and each is still re-checked by the coordinator. Single-mod actions run exactly the plan that was shown.
- Dependency-aware ordering will use the Dependencies table once dependency data exists (Nexus metadata, Phase 12+). For now, bulk runs keep the list order.
- The UI has been checked only through fakes and CI screenshots, not by hand.

## Phase 11 — Wukong
Branch: `feature/phase-11-wukong`, merged to `main` in PR #20. Status: **HOLD — waiting for the owner's real-game smoke test** (docs/SMOKE_TEST_WUKONG.md). All code and fixture evidence below PASS on CI. No real game has been touched by this work.

### Implemented
- **Verification per installation.** The bundled Wukong profile stays `IsVerified = false`, so ObsidianMM never claims support for everyone. An installation becomes verified only after the owner runs the **verification check** on it (`Deployment/GameVerificationService`).
  - The record is bound to a fingerprint: Steam build ID (`Games/Steam/SteamBuildReader`) plus the size and timestamp of `b1-Win64-Shipping.exe`. A game update makes it **Outdated**, and installs go back to dry runs.
  - It is stored in schema **v3**, table `GameVerifications`.
- **The check runs only after a preview and an explicit approval tick.** Its steps:
  1. Confirms the game files exist.
  2. Reads the build.
  3. Confirms the game is closed.
  4. Cleans up any probe left by an earlier crash.
  5. Refuses links in the mods path.
  6. Backs up every file in `~mods`, verifying each copy against its hash, and writes a manifest.
  7. Writes one `.txt` probe file through the normal pipeline (library, registration, coordinator, journal and ownership), checks it, then removes it the same way.
  8. Proves every other file in `~mods` is byte-for-byte unchanged, and removes `~mods` again if the check created it.

  A failure records nothing.
- **Load confirmation is separate.** The owner confirms that a mod actually loaded in game; the check alone does not claim this. Verification can be revoked.
- **Effective profile.** Installs and lifecycle changes use the verified profile only when the active installation passed the check on its current build. Blocker texts now point to the check.
- **UI:**
  - A Game verification panel on My Mods (status, preview, approval, results, load confirmation, revoke).
  - Disabled buttons are now visibly dimmed everywhere.
  - Footer and diagnostics texts updated.
- **docs/SMOKE_TEST_WUKONG.md:** the owner procedure for the real game: what can change, steps, what to report, and how to undo.

### Results (CI, windows-latest)
- Run 46459199619 (head of branch):
  - Build: 0 warnings / 0 errors; format passed.
  - Tests: **551 passed / 0 failed / 0 skipped** (Integration.Tests 320, Core.Tests 134, Desktop.Tests 97).
  - Self-check exit code 0.
- The screenshot run executes the real app binary on the throwaway fixture Wukong layout:
  - verification preview → approve → check passes with all 7 steps (`mymods-9`, `mymods-10`);
  - then enabling a fixture mod is a real applied change (`mymods-11`);
  - the fixture's hand-placed `ExampleMod_P.pak` is untouched.

### Evidence (TEST_PLAN.md, fixture only)
- **Status:** an unchecked install is NotVerified, and the bundled profile is never flipped.
- **Preview and check:**
  - The preview changes nothing.
  - The check passes with all 7 steps, the folder snapshot is identical, the backup holds `UserOwn_P.pak` plus a manifest, and no mod or owner rows are left.
  - A `~mods` folder created only for the check is removed again.
- **Blocked or failed checks:**
  - A running game blocks the check, and nothing is recorded.
  - Low disk space blocks the check.
  - A missing executable fails the check.
- **Outdated verification:** a build ID change makes it Outdated. So does a changed executable when there is no build ID.
- **Load confirmation and revoke:** confirming the load requires a current verification; revoking works.
- **Crash leftovers:** a probe left by a crash is cleaned up by the next check.
- **Full local workflow with the real Wukong profile:**
  - Before the check, installs are dry runs.
  - After the check: install, then disable, enable, repair a hand-edited file, uninstall, and undo the uninstall.
  - A simulated game update then blocks changes again.
  - The game exe, `pakchunk0` and the hand-placed PAK are unchanged throughout.
- **Steam build ID:** read from `appmanifest_2358720.acf` two folders above the game; `null` for non-Steam layouts.

### Owner action needed (gate for PASS)
Run docs/SMOKE_TEST_WUKONG.md on your PC with a backed-up `~mods` and one PAK-only mod, then report:
- store and build;
- the 7 check results;
- whether the mod loaded in game;
- anything unexpected in `~mods`.

Until then Phase 11 stays HOLD and no compatibility claim is made.

### Not verified / risks
- No real Steam or Epic Wukong install has been checked yet. The Epic build ID is not read, so only the executable identifies Epic builds.
- The probe import leaves one tiny archive in the library (about 150 bytes per check) as an immutable record.
- The save location is unverified. Saves are never touched.
- The UI has not been tested by hand.

## Phase 12 — Nexus
Branch: `feature/phase-12-nexus`, merged to `main` in PR #21. The stacked PR #22 merged only into the Phase 11 branch, so this ledger entry was added to `main` separately. The owner explicitly approved starting Phase 12 while Phase 11 waits for the real-game smoke test.

Status: **PASS pending owner review** for everything tested with mocked HTTP. **HOLD** on a live check with the owner's own key; no request has been sent to the real Nexus Mods.

### Official rules checked (2026-11-30)
- **API Acceptable Use Policy** (help.nexusmods.com/article/114):
  - Every request must identify the app with `Application-Name` and `Application-Version`. Blank or impersonating metadata is prohibited.
  - Personal API keys are tolerated only for testing and personal use. A public app must be registered with Nexus Mods (which issues an SSO slug).
  - API keys must not be stored on your own server, or used without a user-initiated action.
  - Scraping (bulk fetching for rehosting) is prohibited.
- **Rate limits** (help.nexusmods.com/article/105): 20,000 requests per 24 hours, then 500 per hour.
- **Rate-limit header names** (`x-rl-daily-*`, `x-rl-hourly-*`): taken from third-party clients, not official documentation. To be confirmed in the live check.
- **Download links** for non-premium accounts need the `key` and `expires` values from a "Mod Manager Download" (nxm) link.
- **Release gate:** ObsidianMM must be registered with Nexus Mods before any public release. Until then it uses the owner's personal key, for personal use only.

### Implemented
- **API client** (`Providers/Nexus/NexusApiClient`):
  - Calls only fixed v1 endpoints: users/validate, mod, files and download_link.
  - Sends the AUP headers and a User-Agent.
  - Never follows redirects, so the key cannot leave `api.nexusmods.com`.
  - Responses are limited to 4 MB and read defensively. Server messages are shortened and stripped of control characters.
  - Reads the rate-limit headers and does not send requests while the quota is used up.
  - Error mapping:
    - 401: the key is revoked or invalid.
    - 403: non-premium accounts are pointed to the Mod Manager Download button.
    - 410: the link has expired.
    - 429: shows the retry time.
    - 5xx: Nexus is unavailable.
  - Mod and file metadata is cached for 10 minutes and revalidated with ETag. Download links are never cached.
- **nxm links** (`NxmLink`):
  - Parsed strictly: shape, numeric IDs, key charset, no duplicate parameters, and key and expiry must come together.
  - Limited to 2048 characters.
  - Has an expiry check.
  - Is redacted for display and storage.
- **Downloader** (`Providers/Downloads/SafeDownloader`):
  - HTTPS only, to `nexus-cdn.com` and `nexusmods.com` and their subdomains, with no user info and no custom ports.
  - At most 3 redirects, followed by hand, and only to allowlisted hosts.
  - Never sends a key or cookies.
  - Resumes partial downloads with Range requests.
  - Enforces the expected size and an 8 GiB cap while streaming.
- **Service** (`NexusService`):
  - **Connecting is opt-in.** The key is stored only after Nexus accepts it, encrypted with DPAPI for the current Windows user. Recheck removes a revoked key; Disconnect forgets it.
  - **Download flow:** game support → expiry → account → mod and file metadata → download links → CDN (falls back to other mirrors) → private partial file → import into the library. Partial files resume on the next click.
  - **Jobs** are stored redacted in the DownloadJobs table (schema **v4** adds file name, archive SHA-256 and error). Jobs interrupted by closing the app are paused at startup.
  - **Browser fallback:** opens the mod's Files tab.
  - **Unsupported games** are refused before any request. Only Wukong (`blackmythwukong`) is supported.
- **Desktop:**
  - **Nexus Mods page:** account panel with a password box (the key is cleared from memory after connecting), download box, recent downloads, "Check it in My Mods" and "Open the mod page in your browser".
  - **Link handler:** an opt-in toggle to handle nxm:// links for the current user (HKCU). It shows which app currently handles them and never removes another app's registration.
  - **Single-instance hand-off:** a second process passes its nxm link to the open window over a named pipe that only the current user can open, then exits.
  - **Downloads always go through My Mods:** a finished download opens My Mods for the normal check, preview and approval. Nothing is installed directly.

### Results (CI, windows-latest)
- Run 46463422741 (head of branch):
  - Build: 0 warnings / 0 errors; format passed.
  - Tests: **617 passed / 0 failed / 0 skipped** (Integration.Tests 379, Core.Tests 134, Desktop.Tests 104).
  - Self-check exit code 0.
- Screenshots `nexus-1-not-connected.png` and `nexus-2-link-without-account.png`: with no account, a clicked link does not download; the page asks you to connect and offers the browser instead. CI makes no network requests.

### Evidence (TEST_PLAN.md, mocked HTTP)
- **nxm parsing:** 14 malformed links refused, an over-long link refused, expiry and redaction checked.
- **Auth and quota:**
  - Request headers are correct, and the key goes only to the API host.
  - Rate-limit headers are read.
  - A used-up quota blocks requests until the reset time.
  - A revoked key fails, and a recheck removes it.
- **Response handling:**
  - Redirects from the API are refused, and no request reaches the foreign host.
  - Oversized responses are refused.
  - Server text is sanitised.
  - The metadata cache expires, ETag answers 304, and download links are never cached.
  - Non-premium accounts without an nxm key get a clear message.
- **Downloads:**
  - Host allowlist: 8 cases.
  - A redirect to a foreign host is not followed.
  - No API key is ever sent to the CDN.
  - A partial download resumes with Range, including across two clicks.
  - Extra bytes are discarded, the size cap is enforced, and an expired CDN link is reported.
  - A CDN outside the allowlist is never contacted, and the job is paused.
- **Service:**
  - The key is stored only after it is accepted, and obviously wrong keys send no request.
  - Without an account, nothing is downloaded.
  - A full download lands in the library with a redacted job and no temporary leftovers.
  - Unsupported games and expired links send no request.
  - Download file names are made safe.
- **UI:**
  - Starts disconnected with no calls, and the key is cleared after connecting.
  - An invalid link sends no request.
  - Without an account, the browser is offered instead.
  - A finished download is handed to My Mods.
  - The link-handler toggle changes only on user action.

### Owner action needed (gate for live PASS)
With your own personal API key, connect on the Nexus Mods page, then report:
1. Your account name and whether it shows Premium.
2. Whether "Requests left" appears (this confirms the rate-limit header names).
3. Whether a "Mod Manager Download" click for a small Wukong PAK mod (with the link-handler toggle on) downloads it and opens My Mods.

### Not verified / risks
- No live Nexus request yet. Response field names follow the public v1 API as used by existing clients and may differ in detail.
- SSO login, update checks and the v2 GraphQL API are not used. SSO needs a registered app slug.
- The nxm handler change is per-user and reversible. Turning it off does not restore a previous handler (for example Vortex); the UI says so.
- The CDN host allowlist is based on observed Nexus CDN domains. A new domain would be refused safely, and the browser fallback still works.

## Phase 13 — Downloads
Branch: `feature/phase-13-downloads`. Status: **PASS pending owner review**. Built after the owner asked to continue while the real-world checks for Phases 11 and 12 are still pending. No real Nexus download has been made.

### Implemented
- **Persistent, bounded queue** (`Providers/Nexus/NexusDownloadQueue`):
  - **Capacity:** one download runs at a time; at most 20 wait.
  - **States** (schema **v5**): pending, running, waiting, failed, cancelled, completed and recovery-blocked. `paused` from v4 becomes `waiting`.
  - **Retries:** network and server errors are retried up to 3 times with backoff (2 s, 8 s, 32 s, capped at 60 s).
  - **Waiting:** a rate limit puts the job in Waiting until the reset time and does not count as an attempt. An expired link also waits, until the user clicks "Mod Manager Download" again.
  - **No retry:** auth errors and refusals fail straight away.
  - **Cancel** keeps the partial file. **Retry** reuses the link already given, if it is still valid.
  - **Restart reconciliation:** jobs that were running become waiting. A fresh click for the same file continues the same job and its partial file.
  - **Links stay in memory:** nxm links and their keys are never written to disk.
- **Deduplication:**
  - The same Nexus file (`nexus:game:mod:file`) is never queued twice.
  - A file whose completed download still verifies in the library is not downloaded again; the user is offered to check it straight away. If the library copy is missing or changed, it is downloaded again.
  - The library itself stores content by SHA-256. A new `IContentLibrary.Find(sha)` looks a file up by its hash.
- **Validated resume** (`SafeDownloader`):
  - Each partial file has a small record: expected size, ETag and Last-Modified.
  - A resume sends `If-Range`. If the server answers with the full file because it changed, the partial is replaced, not appended to.
  - A partial without a record, or recorded for another size, is discarded and the download restarts.
  - Partials live in `Library\tmp\downloads\`, apart from the library's own import temp files.
- **Watched download folders** (`Infrastructure/Downloads/DownloadFolderWatcher`). Optional, up to 8 folders.
  - **FileSystemWatcher is only a hint.** Its events and overflows mark the folder for another look. Every decision comes from a bounded scan: at most 500 entries per folder, every 2 s while something changes and every 30 s otherwise.
  - **A file is taken only when finished:**
    - it is a .zip, .7z or .rar, at most 8 GiB;
    - it is not a browser partial (`.crdownload`, `.part`, `.partial`, `.download`, `.tmp`, `.opdownload`), hidden, or a temp name;
    - two scans show the same size and time;
    - it has reached a minimum age;
    - it is not open for writing.
  - **Copied, never touched:** the file is copied into the immutable library and hashed. The user's file is never moved, changed or deleted.
  - **Found archives** are recorded once per SHA-256 and can be dismissed. Unchanged files are not hashed again.
- **Desktop:**
  - **Downloads page:** the queue with progress, Cancel, Retry and "Check in My Mods"; watched folders with add, remove and scan now; found archives with check and dismiss.
  - **Nexus page:** links now go into the queue, and there is an "Open Downloads" button.
  - **Installing:** a downloaded or found archive still goes through My Mods (check, preview, approval).

### Results (CI, windows-latest)
- Run 46485539887:
  - Build: 0 warnings / 0 errors; format passed.
  - Tests: **659 passed / 0 failed / 0 skipped** (Integration.Tests 415, Core.Tests 134, Desktop.Tests 110).
  - Self-check exit code 0.
- Screenshot `downloads-1-watched-folder.png`: a watched fixture folder holds a finished `.zip` and a `.crdownload`. Only the finished archive is found, after two scans.

### Evidence (TEST_PLAN.md: partial download, range, ETag, watcher overflow, duplicates, incomplete imports)
- **Queue tests (15):**
  - completes and is recorded;
  - refused without an account or with an expired link;
  - same file never queued twice;
  - already in the library: not downloaded again; missing library copy: downloaded again;
  - bounded;
  - transient failures retried, then given up after the last attempt;
  - expired link waits, and a fresh click continues the same job;
  - auth failure not retried;
  - rate limit waits without using up attempts;
  - running download cancelled, then resumed with Retry;
  - queued download cancelled;
  - after a restart, a new click continues the waiting job;
  - Retry without a known link asks for a fresh click.
- **Resume tests (4):**
  - Range plus `If-Range`; the record is deleted when the download finishes;
  - a partial without a record is not resumed;
  - a partial recorded for another size is restarted;
  - a server that changed the file gets a fresh download.
- **Watcher tests (18):**
  - a finished archive is taken on the second scan and left in place;
  - files that are still growing, open for writing or too new are not taken;
  - 8 kinds of partial or non-archive names are ignored;
  - the same content under two names is recorded once, and unchanged files are not hashed again;
  - scans are bounded per folder;
  - dismissing and removing folders work;
  - folders are deduplicated and limited;
  - a live FileSystemWatcher event triggers a scan.
- **UI tests:**
  - Downloads page: actions match each row's state, cancel, check, progress updates without a list rebuild, add and remove folders, cancelled picker.
  - Nexus page: a link goes into the queue; an already-downloaded file goes straight to My Mods.

### Not verified / risks
- **Not tried for real:** no real Nexus download yet, and the watched folders have not been tried with a real browser.
- **ETag not confirmed:** whether Nexus CDNs send an ETag is unconfirmed. Without one, resume falls back to Last-Modified; without that either, to the recorded size.
- **Downloads only from Nexus links:** there is no queue for plain URLs. Watched folders cover downloads made in the browser.
- **One at a time:** downloads run one after another; parallel downloads are not offered.

## Phase 14 — Updates
Branch: `feature/phase-14-updates`. Status: **PASS pending owner review**. Built after the owner asked to continue while the real-world checks for Phases 11–13 are still pending. No real update check or update download against Nexus Mods has been made.

### Implemented
- **Per-file versions** (schema **v6**):
  - A mod downloaded through the queue is linked to its Nexus file (`ProviderLinks`). Its version label comes from the Nexus file info (`DownloadJobs.version_label`, copied to `ModVersions.version_label`).
  - My Mods shows the version next to the name, plus "Pin", "It works in game" and "Mod page".
  - Uninstall keeps the link in the undo snapshot; undoing the uninstall links the version again.
- **Opt-in update checks** (`Providers/Nexus/NexusUpdateChecker`):
  - Checks run only on "Check for updates", or once a day at startup if the user turned "Check automatically" on. Automatic checks are **off by default**.
  - A connected Nexus account is required. Only enabled, Nexus-linked, unpinned versions are checked, one request per mod (cached).
  - A rate limit stops the check; the remaining mods are reported as not checked.
  - Results follow the author's "replaced by" chain (`file_updates`, at most 50 steps, loops ignored). A replacement marked old, archived or deleted is not offered. An installed file that is marked old or removed, with no replacement, is reported as outdated.
- **Getting an update never changes the game folder:**
  - "Get update" puts the newer file into the download queue (Nexus Mods Premium). Without Premium, the message points to "Mod Manager Download" on the mod page.
  - Checking the downloaded archive in My Mods recognises it as an update of the installed mod. The preview says so, always needs a click (Smart Auto never approves it), and the old version's own files are not counted as conflicts.
  - Approving registers the archive as a **new, disabled version** of the same mod. Nothing is deployed.
- **Version switch with rollback** (`ModLifecycleService.PlanSwitchAsync`):
  - "Switch to this version" builds one previewed plan: disable the current version, enable the new one. It is applied only after approval.
  - If enabling the new version fails after the old one was disabled, the old version is put back from the library automatically.
  - Rollback is either "Switch to this version" on the old version, or Undo (the switch is recorded in history as `switch`).
- **Pins:** a pinned version is not checked, cannot get an update registered, and is not switched away from.
- **Compatibility invalidation:**
  - "It works in game" records that the version works on this game build (the verification fingerprint), only when the game is verified.
  - When the game build changes, earlier records are marked invalid and the row says to check the mod again.

### Results (CI, windows-latest)
- Run 46494092738:
  - Build: 0 warnings / 0 errors; format passed.
  - Tests: **680 passed / 0 failed / 0 skipped** (Integration.Tests 434, Core.Tests 134, Desktop.Tests 112).
  - Self-check exit code 0.
- Screenshot `mymods-12-version-and-compatibility.png`: the fixture mod linked to a fixture Nexus file shows "Cloak (fixture) 1.0", "You confirmed it works on this game build", and the Pin, It works in game and Mod page actions. The update controls show automatic checks off.

### Evidence (UpdateTests, 15 tests; LifecycleFlowTests, 2 new UI tests)
- a downloaded mod is linked to its Nexus file and version;
- an update is registered disabled, needs a click, and the game folder is byte-for-byte unchanged;
- a pinned mod refuses updates and is not switched away from;
- switching swaps the files (including a file only the new version has), and switching back restores the old files exactly;
- undo of a switch restores the previous version;
- switching between two different mods is refused;
- uninstall then undo keeps the Nexus link;
- compatibility is invalidated when the game build changes, and confirming again on the new build clears it;
- update settings are off by default and persist;
- update evaluation: replacement chain, up to date, outdated, archived replacement not offered, loops;
- automatic checks: at most once a day, only when turned on;
- the check skips pinned mods, stops after a rate limit (one request, no more), and needs a connected account;
- UI: versions, update text, "Switch to this version", "Get update" and Pin are wired; automatic checks are off until turned on.
- Fixed while testing: the lifecycle history did not know the new `switch` kind, so the first switch failed to record. Found by the new tests and fixed.

### Not verified / risks
- **Not tried for real:** no real update check, update download or version switch on a real game.
- **Automatic rollback path:** the "enable failed after disable" rollback is implemented but not forced in a test; the tests cover the manual switch back and Undo.
- **Premium only for in-app downloads:** Nexus allows direct download links only for Premium accounts. Other accounts must use "Mod Manager Download" on the mod page.
- **Only Nexus downloads are linked:** archives added by hand or from watched folders have no Nexus link, so they show no version and get no update checks.
- **Compatibility is owner-recorded only:** there is no shared or community compatibility data.

## Phase 15 — Frameworks
Branch: `feature/phase-15-frameworks`. Status: **PASS pending owner review** for what can be shown on fixtures. **No framework has been verified on a real game**: UE4SS and CSharpLoader stay "not verified by ObsidianMM" until the owner confirms them on a recorded Wukong build. Built after the owner asked to continue while the real-world checks for Phases 11–14 are still pending.

### Implemented
- **Framework profiles** (`Core/Games/Frameworks.cs`, `Games/GameProfiles.cs`). Wukong lists two frameworks, both `IsVerified = false`. Each has an exact layout taken from the official sources:
  - **UE4SS** (current RE-UE4SS layout): `b1\Binaries\Win64\dwmapi.dll` plus `b1\Binaries\Win64\ue4ss\`, with mods in `ue4ss\Mods`.
  - **CSharpLoader** (B1CSharpLoader): `b1\Binaries\Win64\version.dll` plus `b1\Binaries\Win64\CSharpLoader\`, with mods in `CSharpLoader\Mods`.
  - A game with no framework profiles offers none.
- **Allowed deploy roots** (`DeployRoots`):
  - Each plan uses the deepest allowed folder that contains all its files: `~mods`, the framework folder next to the executable, or a framework's mods folder.
  - All existing protections still apply: path containment, link checks, journal, ownership, and refusing to overwrite any file ObsidianMM did not install.
  - Which framework a mod provides or needs is derived from its file paths, so it cannot drift out of sync.
- **Strict classification** (`Games/Classification/FrameworkLayouts.cs`):
  - **Frameworks:** the proxy DLL plus the framework folder containing its signature file, and nothing else.
  - **UE4SS mods:** folders containing `Scripts\main.lua` or `dlls\main.dll`.
  - **C# mods:** folders under `CSharpLoader\Mods` that contain a DLL.
  - **Everything else stops:** mixed archives, files outside the layout, the older UE4SS layout (with an explanation), loose DLL/ASI files, and LogicMods (still unsupported).
  - A UE4SS mod without `enabled.txt` gets a warning; ObsidianMM never edits `mods.txt`.
- **Policy** (rules version 2; this voids earlier Smart Auto rules and approvals). Code can be installed only when all of these hold:
  - the layout is known;
  - the installation passed the **framework folder check**;
  - security is not Maximum;
  - the required framework is installed and enabled;
  - the user ticks a **separate consent box**. Install is refused without it, and the consent resets for every preview.
  - Code is always confirmed by hand: Smart Auto never covers it.
- **Framework folder check:** the Phase 11 verification check is extended (schema **v7**: `GameVerifications.frameworks_checked`).
  - It also writes and removes a test file in `b1\Binaries\Win64` through the pipeline.
  - It then proves every existing file there kept its size and timestamp. Game files are not hashed or backed up, because nothing there is replaced.
  - Older verification records do not allow frameworks until the check is run again.
- **Dependencies and rollback** (`ModLifecycleService`):
  - Frameworks are enabled before their mods and disabled after them.
  - A framework cannot be disabled or uninstalled while a mod that needs it stays enabled.
  - A mod cannot be enabled while its framework is not.
  - Vanilla Mode, uninstall, Undo and version switches (Phase 14) all work for frameworks.
  - Enabling, repairing or reinstalling code needs the folder check. Removing code never does.
- **Desktop:**
  - The new **Frameworks page** shows the folder-check state, each framework's layout, what it loads and its install state, which mods need it, its compatibility note, and a link to its official page.
  - "Install from an archive…" goes through My Mods.
  - The install preview shows the consent box.
  - Fixed while here: installing an update (Phase 14, register only) from the UI would have crashed on a null plan.

### Results (CI, windows-latest)
- Run 46503093501 on 2686bf6. Merging main afterwards brought in docs only.
  - Build: 0 warnings / 0 errors; format passed.
  - Tests: **731 passed / 0 failed / 0 skipped** (Integration.Tests 465, Core.Tests 143, Desktop.Tests 123).
  - Self-check exit code 0.
- **Screenshots** (synthetic text-file stand-ins, not real frameworks):
  - `frameworks-1-folder-checked.png`: the fixture game's check passed, including the framework folder.
  - `frameworks-2-consent-required.png`: the UE4SS fixture preview shows the exact plan into `b1\Binaries\Win64`, the consent box unticked and Install disabled (asserted in the harness).
  - `frameworks-3-ue4ss-installed.png`: after consent, the Frameworks page shows UE4SS installed and enabled, and "Not yet confirmed on this game build".

### Evidence (TEST_PLAN.md: no execution, unmanaged collision, dependency order, restore, policy gates)
- **FrameworkTests (17), on a fixture copy of the Wukong layout:**
  - UE4SS installs next to the executable, and the executable is byte-for-byte unchanged;
  - without consent, install is refused and nothing changes;
  - without the folder check, or with Maximum security, the install is a dry run;
  - a hand-installed `dwmapi.dll` is never replaced;
  - a Lua mod is blocked until UE4SS is installed and enabled, then goes into `ue4ss\Mods\<name>`; a disabled UE4SS does not count;
  - the framework cannot be disabled or uninstalled while its mods are enabled;
  - disabling both removes the mod first, and enabling both puts the framework first;
  - a mod alone cannot be enabled while its framework is disabled;
  - Vanilla Mode on and off restores the folder exactly;
  - uninstalling removes only the framework's own files, and Undo puts them back exactly;
  - code cannot be enabled again without the folder check, but can always be removed;
  - CSharpLoader and a C# mod install into their folders, and UE4SS and CSharpLoader can be installed side by side;
  - the verification check covers the framework folder and leaves the game folder exactly as before;
  - an older check record does not allow frameworks.
- **Classifier (16 new):**
  - recognised: current UE4SS layout (bare or packed with the game path), CSharpLoader, Lua, C++ and C# mods;
  - warning: a Lua mod without `enabled.txt`;
  - refused: the older UE4SS layout, a framework bundled with other files, a proxy without its folder, a Lua mod with files outside its folder, a Lua mod with no folder, a C# mod with no DLL, LogicMods, loose native code, and frameworks on a profile that lists none.
- **Policy (7 new, 9 cases):**
  - known code is allowed only after the folder check, and always needs a click and consent;
  - blocked: without the check, under Maximum security, with a missing framework, or in an unknown layout;
  - plain mods need no consent;
  - code kinds can never be automated.
- **UI (7 new):**
  - the consent gate, reset per preview and carried in the approval;
  - plain mods ask for no consent;
  - the Frameworks page lists frameworks, installed state and dependents, handles games without frameworks and no game, and the shell navigation works.
- The existing verification test now expects the extra "Framework folder" step.
- **Fixed while testing:** the framework profiles were initialised after the Wukong profile that uses them, which would have left them null. The compiler's null analysis caught it.

### Not verified / risks
- **No real framework tested:** neither UE4SS nor CSharpLoader has been installed on a real game. Whether a given UE4SS release works with the current Wukong build is unknown. The owner must confirm in game ("It works in game"); a game update voids that note.
- **Older UE4SS layout refused:** some older Wukong-specific UE4SS packages may use it. Those archives are refused rather than guessed.
- **`mods.txt`:** UE4SS mods without `enabled.txt` load only if listed there, and ObsidianMM never edits it.
- **Proxy DLL conflicts:** another tool that uses `dwmapi.dll` or `version.dll` (some trainers or overlays) blocks the install. Its file is never replaced.
- **Still not supported:** LogicMods (Blueprint) and loose DLL/ASI mods.
- **Detected by layout only:** frameworks are recognised by their layout and signature file name, not by a publisher signature. The consent box and the Defender scan (where available) are the only checks on what the code does.

## Phase 16 — Profiles
Branch: `feature/phase-16-profiles`. Status: **PASS pending owner review**. All evidence comes from fixtures; no real game was used. Built after the owner asked to continue; the real-world checks for Phases 11–15 are still pending.

### Implemented
- **Several profiles per game** (schema **v8**):
  - `Profiles.is_active` marks the one active profile (enforced by a unique index); `Profiles.return_profile_id` is used by test profiles.
  - The existing "Default" profile becomes active.
  - The active profile's choices are the live state of the game folder.
  - Every installed mod is in every profile, and each profile keeps its own enabled/disabled choice. A new install joins other profiles disabled; an uninstall leaves every profile.
  - Profile names are trimmed, stripped of control characters, limited to 60 characters and unique per game. There are at most 50 profiles.
  - The active profile cannot be deleted.
- **Profile switching** (`ModLifecycleService.PlanProfileSwitchAsync`):
  - A switch is one previewed plan on My Mods: disable and enable mods so the game matches the other profile.
  - It runs in dependency order, through the same journal and ownership pipeline as every other change.
  - It is all or nothing at planning time: if any mod could not be changed (a conflict, a missing framework, or code without the folder check), nothing is applied.
  - Afterwards the old profile keeps exactly its own choices, and the new one becomes active with what is actually deployed.
  - Switches are recorded in history (`profile`) and can be undone.
  - The top bar shows the active profile.
- **Test profiles:**
  - A test profile remembers which profile you came from; the Profiles page shows "Go back".
  - The UI says plainly that it is an alternate setup, not a sandbox.
- **Declared relationships** (the existing `Dependencies` table, per mod so they survive version switches):
  - "A needs B" and "A conflicts with B", added on the Profiles page.
  - Any requirement that would close a cycle is refused and the cycle is named (`ModGraph.CycleIfAdded`). A relation to itself, or the opposite relation for the same pair, is refused too.
  - The lifecycle check now covers framework requirements (Phase 15) and declared ones together:
    - a mod is not enabled before what it needs;
    - a needed mod is not removed while its dependents stay enabled;
    - conflicting mods are never enabled together;
    - runs are ordered with removals first (dependents before what they need), then additions (requirements first).
  - Relationships move to another installed version when one version is uninstalled, and go away with the last version.
- **Last Known Good** (`RestorePoints` plus the new `RestorePointMods`):
  - "It all works in game: mark as Last Known Good" records the live setup with the user's confirmation time.
  - "Restore Last Known Good" is a previewed plan that only uses mods still installed with the same archive. A mod's library copy is verified before it is deployed again.
  - If a mod from the restore point was uninstalled, restoring is refused and the mod is named; it is never restored halfway.
  - Mods installed later are disabled by the restore.
- **Profile metadata export/import** (`Core/Profiles/ProfileManifest.cs`, `Deployment/ProfileTransfer.cs`):
  - The file is versioned JSON (`obsidianmm-profile`, version 1) with game, name, test flag, export time, and for each mod: a file-local key, name, version, archive SHA-256, enabled, Nexus ids, and needs/conflicts keys.
  - It contains no archives, paths, commands or anything that runs. An export test checks that no local path appears.
  - **Import validation:**
    - at most 1 MB, at most 2000 mods and depth 8;
    - unknown fields are rejected everywhere;
    - names and ids are bounded, plain text;
    - hashes must be lowercase SHA-256;
    - references must point to keys in the file;
    - requirement cycles are rejected;
    - the game must match.
  - Import matches mods by archive hash and creates a new, **inactive** profile named "… (imported)". It lists missing mods with their Nexus Mods files page and recreates relationships between matched mods.
  - Import never downloads, installs or switches anything.
- **Profiles page:** profiles with Switch / Export / Delete, new profile or new test profile (copies of the current setup), the test-profile banner, Last Known Good, mod relationships and import.

### Results (CI, windows-latest)
- Run 46509211354 on 2232a26 (Phase 16 plus main merged in):
  - Build: 0 warnings / 0 errors; format passed.
  - Tests: **774 passed / 0 failed / 0 skipped** (Integration.Tests 483, Core.Tests 159, Desktop.Tests 132).
  - Self-check exit code 0.
- **Screenshots** on the fixture game:
  - `profiles-1-page.png`: three profiles, Last Known Good marked, one relationship.
  - `profiles-2-in-test-profile.png`: the test profile is active with a mod disabled, and "Go back" is offered.
  - `profiles-3-switch-back-preview.png`: switching back previews re-adding exactly that mod's file. The harness then applies it and checks the mod is enabled again.

### Evidence (TEST_PLAN.md: profile A-B-A, dependency cycles, restore, imported manifests, metadata limits)
- **ProfileTests (18), on the fixture game:**
  - every game starts with one active Default profile holding every mod;
  - **A-B-A:** switching to a profile without one mod removes only its file, the old profile keeps its own choice, and switching back leaves the folder byte-for-byte identical (including the hand-placed `UserOwn_P.pak`);
  - a switch can be undone exactly;
  - a test profile remembers where you came from;
  - later installs join other profiles disabled, and uninstall leaves every profile;
  - names must be unique and clean; the active profile cannot be deleted or edited outside the lifecycle;
  - switching to the active profile does nothing;
  - a requirement cycle C → A → B → C is refused and named, and self-relations are refused;
  - needed mods are enabled first and disabled last and cannot be left out;
  - conflicting mods are never enabled together, and the opposite relation is refused;
  - a profile that cannot be applied completely is not applied at all;
  - relationships go away with the last installed version;
  - Last Known Good restores exactly the confirmed folder, and then reports that the game already matches;
  - Last Known Good is refused, naming the mod, when a mod is gone;
  - export contains no local paths, and an import round trip gives the same choices and relationships without duplicates, naming repeats "(imported 2)" and changing nothing on disk;
  - import lists missing mods with their Nexus page and refuses other games;
  - the v8 migration creates the new table and index.
- **ProfileManifestTests (7 tests, 16 cases):**
  - exact round trip;
  - 10 kinds of untrusted file rejected with a reason: not JSON, wrong format, newer version, unknown field (top level and mod), bad hash, bad game id, control characters, missing mods, too deep;
  - duplicate keys and unknown or self references rejected;
  - cycles rejected and named;
  - size and mod-count limits;
  - graph rules for cycles and depth.
- **ProfilesViewModelTests (9):**
  - the list, and the active profile protected;
  - creating changes nothing in the game;
  - switching prepares the preview on My Mods;
  - the test-profile way back;
  - relationships, with refusals explained;
  - Last Known Good marking;
  - export writes the file and import lists what is missing;
  - a bad import creates nothing;
  - shell navigation and the "Profile: …" top-bar chip.
- The Phase 15 framework ordering tests pass unchanged with the generalised dependency check.

### Not verified / risks
- **Not tried on a real game:** no profile switch or Last Known Good restore has been done on a real Wukong install.
- **A failed step mid-switch:** if a step fails during an otherwise valid switch (for example the game starts), the new profile becomes active with what is actually deployed. Its own wanted state for the failed mods is then lost, and the result lists what failed.
- **No Undo for a Last Known Good restore:** use a profile or mark the current setup first if you may want to go back.
- **Uninstall and relationships:** uninstalling the last version of a mod drops its relationships. Undoing that uninstall does not bring them back.
- **No rename in the UI:** profile rename exists in the store but is not offered on the page yet.
- **Only installed mods are imported:** import matches mods you already have, by archive hash. Missing mods must be downloaded by hand (their Nexus page is listed).

## Phase 17 — Diagnostics
Branch: `feature/phase-17-diagnostics` (PR #33, merged before the last fixes; the follow-up is on `docs/phase-17-progress`). Status: **PASS pending owner review**. All evidence comes from fixtures; no real game or real save was used.

### Implemented
- **Redacted local logs** (`IAppLog`, `FileAppLog`):
  - one file per day under `State/logs`, at most 5 MB each, kept for 14 days; logging never throws;
  - every line is redacted before it is written: URL queries (including `nxm://` keys and expiry), bearer tokens, `key=`/`token=`/`password=`-style values, e-mail addresses, Steam IDs, long secret-looking tokens, the user profile path, the user name and the PC name;
  - startup, recovery, installs, mod changes, verification and unhandled exceptions are logged.
- **Save snapshots** (schema **v9**, `SaveSnapshots` table; `SaveBackupService`):
  - Wukong save locations: the game folder (`b1\Saved\SaveGames`) and Local AppData (`b1\Saved\SaveGames`). Sources disagree, so both are backed up and marked **not confirmed on a real install**;
  - a snapshot is taken only with the game closed; links are refused; limits of 20,000 files and 8 GB, and free space must cover the copy plus 64 MB;
  - each file is copied with SHA-256, the source is re-checked for changes, each copy is verified, a `manifest.json` is written, and only then is the snapshot published;
  - the newest 10 unpinned snapshots are kept; pinned snapshots are never removed automatically, and a pinned snapshot cannot be deleted.
- **Restore**:
  - a preview first verifies the snapshot's hashes and safe paths, and lists files to replace, add or remove (only in locations the snapshot covers);
  - current saves are snapshotted first ("before restore"), so a restore can be undone from the list;
  - files are written through temporary files and verified afterwards; on failure the pre-restore snapshot is put back.
- **Mod Doctor** (`ModDoctor`): read-only findings, each with evidence and a next step, sorted Blocker → Warning → Note. **There is no score.** It checks:
  - blockers: interrupted changes, missing or changed mod files, missing requirements, and conflicting mods both enabled;
  - warnings: verification not allowing changes, framework checks, outdated compatibility, and less than 2 GB free on the game or library drive;
  - notes: unconfirmed compatibility, files in the mods folder not installed by ObsidianMM, a manual proxy DLL, failed downloads, saves never backed up or older than 7 days, and the game running.
- **Pre-launch checks** ("Check and launch the game"): runs Mod Doctor and does not launch if anything blocks, or if the game is already running. It can optionally back up saves first, and does not launch if that backup fails. Steam installs are started through `steam://rungameid/`.
- **Storage manager**: sizes for mod archives, game file backups, save snapshots, temporary files, database and journal, and logs.
  - Archives that no installed mod, active import, listed found archive or pending download uses can be reviewed and removed.
  - Each archive is checked again inside a transaction just before removal, and only files inside the library archives folder are deleted.
- **Diagnostics page** with Mod Doctor, storage, a log viewer, "Open log folder", and "Save a report..." (a redacted text report you can read before sharing; nothing is ever sent).
- **Backups page** with the backup label, the launch-backup option, the restore preview, and pin/restore/delete.

### Evidence (TEST_PLAN.md: save restore, doctor findings, redaction, storage cleanup)
- Run 46593568698 on 330c2a1:
  - Build: 0 warnings / 0 errors; format passed.
  - Tests: **835 passed / 0 failed / 0 skipped** (Integration.Tests 503, Core.Tests 188, Desktop.Tests 144).
  - Self-check exit code 0.
- **Core DiagnosticsTests (8 tests, 24 cases):** secrets and personal data removed; harmless text, hashes, paths and URLs kept; control characters; short names not over-redacted; save location resolution; unsafe snapshot paths rejected; pre-launch rules.
- **SaveBackupTests (10):** manifest and verified copies; refused while the game runs; refused on low space; restore preview, restore and undo; a damaged snapshot is refused; a path-traversal manifest is refused; retention keeps pins; the snapshot being restored is never pruned; no saves; the launch-backup setting.
- **Integration DiagnosticsTests (10):** a healthy fixture has no blockers; changed files, missing requirements and enabled conflicts are blockers; low space, outdated compatibility and a running game are reported; findings are ordered with no score; only unused archives are offered and removed after review (including read-only library archives); archives still in use are skipped; logs are redacted on disk, pruned to 14 files, and never throw.
- **DiagnosticsPagesTests (12):** backup, preview, confirm and cancel, pin and delete; checks summary; launch blocked by a blocker or a running game; backup-before-launch failure stops the launch; storage review and removal; report export; navigation.
- **Bug found by CI and fixed:** library archives are stored read-only, so removal failed silently. The fix clears the read-only flag on that file just before deleting it. This fix is **not on main yet** because PR #33 was merged before it.
- **Screenshots** on the fixture game:
  - `backups-1-snapshot.png`: one verified snapshot, with the save locations found and not found.
  - `backups-2-restore-preview.png`: the restore preview lists the one save it will replace. The harness then restores it and checks the content.
  - `diagnostics-1-doctor-and-storage.png`: nothing blocks launching, with 2 notes (unconfirmed compatibility, and a hand-placed file); storage sizes with 2 unused archives; the redacted log.

### Not verified / risks
- **Save locations not confirmed:** where Wukong keeps saves has not been checked on a real install. Saves in some other folder would not be backed up.
- **Not tried on a real game:** no real save has been backed up or restored, and no real launch has gone through the pre-launch checks.
- **Launching outside ObsidianMM skips the checks:** starting the game from Steam or a shortcut runs none of them.
- **Steam Cloud** may overwrite a restored save; the page does not warn about this yet.
- **Redaction is pattern-based:** a secret in an unusual format could be missed. That is why a report is a file you read before sharing.
- **The log viewer** does not wrap long lines.

## Phase 18 — Expansion: Stellar Blade adapter
Branch: `feature/phase-18-stellar-blade` (PR #35, merged before the last fix). The fix and these notes are on `fix/phase-18-game-switch`. Status: **PASS pending owner review**. All evidence comes from fixtures; no real game was used. The owner chose Stellar Blade from the P1 candidates as the lowest-risk second adapter. It uses the same plain `~mods` PAK layout as Wukong and needs no loader.

### Implemented
- **Stellar Blade profile** (`GameProfiles.StellarBlade`, `IsVerified = false`):
  - Steam app 3489700; Epic matched by display name only.
  - Required files: `SB\Binaries\Win64\SB-Win64-Shipping.exe` and `SB\Content\Paks`.
  - Mods go into `SB\Content\Paks\~mods`. Nexus domain `stellarblade`.
  - Save locations: `%LOCALAPPDATA%\SB\Saved\SaveGames`, and `%LOCALAPPDATA%\StellarBlade\Saved\SaveGames`, which a few guides give instead. Both are backed up when they exist.
  - No framework is offered, so script, Blueprint (`LogicMods`) and native mods are refused.
  - Sources: SteamDB, Nexus Mods install notes and save guides (details in GAME_COMPATIBILITY.md).
- **Everything else is shared with Wukong:** detection, validation, classification, the per-build verification check (with no framework step), install, lifecycle, profiles, save backups and Mod Doctor all read the game's profile.
  - Fixed the one Wukong-only rule: option names now strip the game's own project folder (`b1` or `SB`).
- **Adding a game by hand** tries every supported game:
  - A folder inside a game names that game and suggests its real root.
  - Any other folder lists the supported games.
- **Choosing the game in use** (new; needed as soon as two games are added):
  - The Games page shows **Use this game** and an **In use** chip. Every page follows the chosen game, and the choice is remembered (`games.active_installation` setting).
  - If the chosen game's folder is gone, the first present game is used. Adding a game does not switch to it.
- **When the game in use changes, My Mods drops everything that belongs to the old game:**
  - the pending change plan (discarded, so it cannot be applied);
  - the install preview;
  - lifecycle results, the file check and the verification report.
  - The checked archive is classified again for the new game, so it never shows the old game's name or paths. Backups and Diagnostics already reset on a game change.
- **Cross-game guard:** an archive downloaded from Nexus for another game is blocked at install preview, naming both games.

### Evidence (TEST_PLAN.md: adapter regression, detection, classification, lifecycle on fixtures)
- Run 46597758879 on f3b13e5:
  - Build: 0 warnings / 0 errors; format passed.
  - Tests: **859 passed / 0 failed / 0 skipped** (Integration.Tests 521, Core.Tests 188, Desktop.Tests 150).
  - Self-check exit code 0.
  - All Wukong tests pass unchanged (regression).
- **StellarBladeTests (14 tests, 18 cases):**
  - the profile is bundled and unverified, with no overlap with Wukong (ids, store ids, Nexus domain, required files);
  - save locations resolve outside the game folder;
  - Steam and Epic installs are detected alongside Wukong without mixing them up; two Stellar Blade installs are ambiguous;
  - a Stellar Blade folder is not a Wukong folder, and the reverse;
  - the build ID is read from the app manifest;
  - PAKs map into `SB\Content\Paks\~mods` (3 layouts); IoStore sets and option names work; main-Paks files get a warning;
  - `LogicMods`, UE4SS scripts and DLLs are refused (3 cases);
  - the verification check passes with no framework step and both games' folders unchanged; a missing executable fails it;
  - **full workflow:** dry run before the check; then install, disable, enable, repair, uninstall and undo; a game update voids the check. Wukong's folder and the hand-placed files are untouched throughout;
  - a Nexus file for Wukong is refused for Stellar Blade, and the matching game is allowed;
  - the chosen game is stored and cleared.
- **GamesViewModelTests (+5):**
  - adding a folder by hand finds Stellar Blade;
  - a folder inside it is named, with the real root suggested;
  - an unrelated folder lists both games;
  - choosing the game in use, which is remembered across sessions;
  - a missing chosen game falls back to a present one.
- **LifecycleFlowTests (+1):** switching games discards the pending plan (it cannot be applied), clears the results and verification report, and classifies the checked archive again: "Recognised for Stellar Blade." with an `SB\...` target.
- **Screenshots** (fixture library holding both games):
  - `games-2-fixture-found.png`: both games are found.
  - `stellar-blade-1-two-games.png`: Stellar Blade is in use, and Wukong offers **Use this game**.
  - `stellar-blade-2-install-preview-dry-run.png`: a fixture PAK is recognised for Stellar Blade, with the exact plan `Add SB\Content\Paks\~mods\SuitMod_P.pak` and a dry run, because the build is not verified.
  - The harness then switches back to Wukong.
- **Bug found by CI screenshot and fixed:** the first run showed Wukong's verification report and lifecycle results under Stellar Blade. **This fix is not on main yet**, because PR #35 was merged before it.

### Not verified / risks
- **Not tried on a real game:** nothing has been checked on a real Stellar Blade install; see SMOKE_TEST_STELLAR_BLADE.md. The executable name, folder layout and save locations come from public sources, not a recorded build.
- **Epic matching** uses the display name only; the Epic app id is unknown.
- **Mods that need UE4SS are refused.** Many popular Stellar Blade mods need it. Supporting it would need a reviewed framework profile and its own verification.
- **Switching games mid-operation:** an operation already running when the game is switched finishes on the game it started with. Its result is then not shown.
- **Steam Cloud** may restore saves of its own after a save restore.

## Phase 19 — Release
Branch: `feature/phase-19-release`. Status: **HOLD — owner gates** (see [RELEASE_AUDIT.md](RELEASE_AUDIT.md)). Every automated release gate passes, and an unsigned release candidate is built on every CI run. Nothing has been published, signed or released, and no real game was used.

### Implemented
- **Packaging** (`tools/package-release.ps1`):
  - locked restore, then a self-contained win-x64 publish (no .NET install needed);
  - the zip `ObsidianMM-<version>-<commit>-win-x64-unsigned.zip`, with `README-FIRST.txt` (unsigned notice, how to run it, data locations, removal), `LICENSE`, `NOTICE.md` and a `FILES.sha256` manifest;
  - `SHA256SUMS.txt` next to the zip.
- **SBOM and licence review** (`tools/release-inventory.ps1`):
  - built from the published `ObsidianMM.deps.json`, so it lists exactly what ships, as CycloneDX 1.5 JSON;
  - `THIRD-PARTY-NOTICES.md` is generated from each package's `.nuspec`;
  - unknown or non-allow-listed licences stop the build; reviewed exceptions go in `tools/license-review.json`, which is empty.
- **Every project's lock file now includes win-x64** (`RuntimeIdentifiers` in `Directory.Build.props`), so the release publish restores in locked mode. Regenerated by CI: only the win-x64 target was added, and no package version changed (checked per file).
- **Scans in CI:**
  - gitleaks 8.30.1 over the whole history, pinned by SHA-256 `d29144de…afc4e`, which matched the release checksums;
  - NuGet vulnerability scan across all projects, failing on High or Critical.
  - `.gitleaks.toml` allows three made-up test keys, by exact value, in `tests/` only.
- **Clean install test** (`tools/test-clean-install.ps1`): checksums, self-contained files, self-check, two measurement runs, two real starts, a redacted log, nothing written to the app folder, and nothing left after removal.
- **`--measure` mode** (`Harness/PerformanceProbe.cs`): time to first frame, memory after settling, idle CPU over 10 s, and theme switch times, against a throwaway data folder.
- **New job in `ci.yml`:** "Release candidate". Artifacts are uploaded to the workflow run only. PSScriptAnalyzer now lints every script in `tools/`.
- **Docs:**
  - `docs/RELEASE.md`: policy, unsigned and no auto-update, what CI does, and the owner steps;
  - `docs/RELEASE_AUDIT.md`: a gate-by-gate audit;
  - updated NOTICE, README roadmap, docs index and CHANGELOG (Phases 17–19).

### Evidence
- Run 46602305246 on a68e48b, all three jobs green:
  - Build: 0 warnings / 0 errors; format passed.
  - Tests: **859 passed / 0 failed / 0 skipped** (Integration 521, Core 188, Desktop 150); self-check exit code 0.
  - **Secret scan:** no leaks found, over the whole history, with the tool hash verified.
  - **Vulnerability scan:** no known vulnerable packages.
  - **Inventory:** 12 third-party components, all allowed:
    - CommunityToolkit.Mvvm 8.4.2, Microsoft.Data.Sqlite(.Core) 10.0.11, Microsoft.Extensions.DependencyInjection(.Abstractions) 10.0.0, SharpCompress 0.50.11: MIT;
    - SQLitePCLRaw core/provider/lib/bundle 2.1.12: Apache-2.0;
    - .NET and Windows Desktop runtime packs 10.0.15: MIT.
  - **Package:** `ObsidianMM-0.1.0-prealpha-a68e48bb9b1b-win-x64-unsigned.zip`, 61.7 MB zipped (264 files, 137.4 MB unpacked), SHA-256 `635276af9479a52615a0e346fc56d8fd34639aa1d153e42774877eff7dbbf9d0`.
  - **Clean install test, all PASS:**
    - the zip matches its checksum, and all 263 unpacked files match `FILES.sha256`;
    - the package is self-contained, and the self-check passes from it;
    - first and second real starts stayed responsive (about 108 MB working set), created data under `%LOCALAPPDATA%\ObsidianMM`, added no `nxm` handler and exited with code 0;
    - the log contains no user name, nothing was written to the app folder, and no temp folders were left;
    - after removal nothing was left.
  - **Measurements** (CI runner: Windows Server build 26100, 2 vCPU; not reference hardware):

    | Measure | Run 1 | Run 2 | Target |
    |---|---|---|---|
    | Startup to first frame | 845 ms | 858 ms | < 3 s |
    | Working set | 111.3 MB | 111.3 MB | < 300 MB |
    | Private memory | 41.3 MB | 42.1 MB | — |
    | Idle CPU over 10 s | below resolution (< 0.16% of one core) | same | < 1% |
    | Theme switch, max of 8 | 14.5 ms | 15.9 ms | < 500 ms |

  - Search across 10k records is not applicable: no record search exists yet.
- **Found and fixed during the phase:**
  - gitleaks flagged three made-up test keys (allow-listed by exact value);
  - `-r win-x64` also applies to referenced projects, so every lock file needed the win-x64 target.

### Not verified / risks (why HOLD)
- **No real game tested:** both game profiles stay unverified.
- **Nexus Mods registration:** not done (owner). The app uses a personal API key, which is fine for testing only.
- **Windows 10/11 not covered:** the clean-install and measurement results come from Windows Server CI. Consumer Windows 10/11 and reference hardware still need the owner's run.
- **Unsigned:** SmartScreen will warn. Users are told to check the SHA-256.
- **Not byte-for-byte reproducible:** the zip records file times, so rebuilding gives a different zip hash. The per-file hashes in `FILES.sha256` are the stable check.
- **Owner approval:** not given. Claude never publishes releases.

All 20 phases (00–19) now have code or documents in review; release waits on the owner gates above.
