# Decisions log (stabilization)

Newest last. Each entry says what was decided, why, and what would change it.

## D-001 — S00 is read-only for runtime code (2026-12-01)

- **Decision:** S00 changes documentation only (`CLAUDE.md`, `docs/stabilization/`). No file under `src/`, `tests/`, `installer/`, `tools/` or `.github/` changes.
- **Why:** this is the owner's S00 instruction. A baseline must describe the code as it is.
- **Revisit:** never for S00. S01 onwards changes code under the roadmap rules.

## D-002 — Claude Code is the primary engineer for S00–S10 (2026-12-01)

- **Decision:** Codex is unavailable, so Claude Code does S00–S10. Completed work is not redone when Codex returns.
- **Why:** this is the owner's instruction. HANDOVER.md keeps enough context for any tool to continue.
- **Revisit:** when Codex is available. It takes S11 (independent audit), not a redo.

## D-003 — How findings are classified (2026-12-01)

- **Decision:** every finding is a *Defect*, a *Risk* or *Missing* functionality, with a severity from Critical to Low (definitions in BUG_TRACKER.md). A defect is confirmed by reading the code, but it is only "Reproduced" once a failing test exists. No fix lands without that test.
- **Why:** it keeps "we think" apart from "we showed", which is the owner's rule against unproven claims.

## D-004 — Security sign-off stays pending until an independent review (2026-12-01)

- **Decision:** SECURITY_AUDIT.md is a self-review. Release readiness needs S11 by another reviewer.
- **Why:** the same assistant wrote and reviewed much of the code.

## D-005 — "OG branding" and the eighth theme need an owner spec (2026-12-01)

- **Decision:** S08 doesn't start until the owner provides or approves:
  - the logo, with confirmation of the rights to it;
  - a definition of the eighth theme.
- **Why:** neither is defined anywhere in the repository. The app has seven themes and no icon. Inventing a brand would be guessing, and artwork rights are a release gate.

## D-006 — Uninstall keeps user data (carried over from the installer PR #39)

- **Decision:** the uninstaller removes the program, the shortcuts and our `nxm://` handler, and keeps `%LOCALAPPDATA%\ObsidianMM`.
- **Why:** that folder holds game-file backups and save snapshots, and deleting them silently could lose data.
- **Revisit:** if the owner wants an opt-in "also delete my data" checkbox (S07).

## D-007 — Installer never wildcard-deletes (carried over from PR #39)

- **Decision:** the installer has no pre-install `{app}\*` delete. Stale-file clean-up (RISK-007) must use the previous version's file manifest (S07). **Done in S07 repairs** (`installer/ObsidianMM.iss`, `RemoveFilesNoLongerShipped`).
- **Why:** a wildcard delete against a wrong folder would destroy unrelated files.

## D-008 — S07 runs before S01–S06 (owner waiver, 2026-12-01)

- **Decision:** S07 (professional distribution) is done now, out of roadmap order. S00 is approved (#40, merged).
  S01–S06 had not started when S07 began.
- **Why:** the owner chose this when asked. Packaging is mostly independent of the deployment, recovery and database
  fixes, and doesn't change how the app treats game files.
- **Consequence:** the S01–S06 findings (BUG-001…BUG-005, RISK-001…RISK-006) are still open and still block a public
  release (RELEASE_CHECKLIST.md). S07 doesn't claim to close them.

## D-009 — Placeholder icon until the OG logo arrives (owner choice, 2026-12-01)

- **Decision:** an original placeholder mark (a cyan ring around a faceted diamond, in the default theme colours) is the
  app, window, shortcut, setup and MSI icon. It lives in one file, `src/ObsidianMM.Desktop/Assets/ObsidianMM.ico`
  (source and script in `branding/`).
- **Why:** no approved "ObsidianMM OG" logo exists yet (MISS-004). A recognisable icon is better than the default Windows
  icon, and swapping one file replaces it everywhere.
- **Revisit:** S08, when the owner provides the logo with confirmed rights.

## D-010 — MSI built with WiX 5.0.2, pinned (2026-12-01)

- **Decision:** the optional MSI uses the WiX Toolset .NET tool 5.0.2, installed into a private tool folder and checked by
  version. Inno Setup stays the primary installer.
- **Why:** WiX v5 has built-in file harvesting (`Files`). WiX v6 and later require an "Open Source Maintenance Fee",
  which the owner hasn't decided on.
- **Revisit:** if the owner accepts the WiX v6 terms, or the MSI is dropped.

## D-011 — One installation per user, across package formats (2026-12-01)

- **Decision:** the setup and the MSI both install to `%LOCALAPPDATA%\Programs\ObsidianMM` and write
  `HKCU\Software\ObsidianMM\Installation\Kind` (`inno` or `msi`). Each refuses to install while the other's installation
  exists, or while a copy not installed by it (for example, unpacked from the zip) is in that folder. The zip is
  portable and is told to go elsewhere. All formats share `%LOCALAPPDATA%\ObsidianMM`, and no format deletes it.
- **Why:** two installers owning the same files would uninstall each other's files and leave broken shortcuts and Apps
  entries. Refusing is predictable and loses nothing.
- **Also:** both uninstallers remove the `nxm://` handler only if it points at their copy (the app's own
  `--unregister-nxm-handler` for the MSI, the same rule in the setup's script).

## D-012 — Final release folder with plain file names (owner request, 2026-12-01)

- **Decision:** a release is one folder, `ObsidianMM/`, holding exactly `ObsidianMM-Setup-x64.exe`,
  `ObsidianMM-Setup-x64.msi`, `ObsidianMM-x64.zip`, `SHA256SUMS.txt`, `ObsidianMM.sbom.cdx.json`, `README.txt`, `LICENSE`
  and `THIRD-PARTY-NOTICES.md`. `tools/release/assemble-release.ps1` builds it from the tested packages and fails if a copy
  differs from what was tested or if the folder holds anything else.
- **What moved:** the version, commit and the word "unsigned" leave the file names. README.txt states them, generated
  from `signing.json`, and the exe and installers still carry the version in their version details. An unsigned build
  is never called signed: README.txt says UNSIGNED and explains the SmartScreen warning.
- **Kept:** the versioned `-unsigned` packages, `release-manifest.json`, logs and measurements stay in the CI artifact
  `release-candidate` as the build record.

## D-013 — Releases are drafted by a workflow and published only by the owner (2026-12-01)

- **Decision:** `.github/workflows/release-draft.yml` (manual trigger, `main` only) builds and tests with the same
  reusable workflow as CI (`release-build.yml`) and creates a **draft** pre-release. Only that job has
  `contents: write`. It needs a green CI run on the same commit and never overwrites an existing release.
- **Why:** the owner asked for a download page. Drafts aren't public, so publishing stays a deliberate owner action, as
  AGENTS.md requires.
- **Note:** S01–S06 are still open (D-008). Until they close, publish only as a pre-release for testers.

## D-014 — What a bulk run may change after the preview (S01, 2026-12-01)

- **Decision:** in a bulk run each mod's rebuilt plan must match its preview step for step (same files, actions and
  hashes), with one exception. On a file that an earlier change **in the same run** already touched, "write" may become
  "share with another mod" (and back), and "keep for another mod" may become "delete" (and back). Anything else refuses
  that change with a message to preview again, and stops the run.
- **Why:** the roadmap wording ("refuse anything but ownership-only differences") would refuse the case the code exists
  for: disabling two mods that share a file, where the second must delete what the preview showed as kept. Tying the
  exception to files touched in the same run keeps that case and refuses changes from outside the run.

## D-015 — An interrupted save restore is finished, not undone (S02, 2026-12-01)

- **Decision:** if ObsidianMM stops part-way through a save restore, the next start finishes that restore from the
  snapshot the user chose, verifies every file, and says which "Before restoring…" snapshot holds the previous saves.
  If it can't be finished (the game is running, the snapshot was damaged), nothing is guessed: the message says so, and
  new backups are refused so none captures half-restored saves. Restoring any snapshot, including "Before restoring…",
  stays possible as the way out.
- **Why:** both outcomes come from verified snapshots, so either is safe. Finishing matches what the user asked for and
  also works when there were no saves before the restore (no "before" snapshot exists then). Undoing stays one click
  away in Backups.

## D-016 — Decoder memory limit: 64 MiB per file, set by ObsidianMM (S03, 2026-12-01)

- **Decision:** before every staging, `ArchiveStager` sets SharpCompress's `DictionarySizeLimits` to 64 MiB for LZMA,
  LZMA2, PPMd and RAR5, 4 MiB for RAR4 (the format maximum) and 128 MiB for Zstandard (the library default). An archive
  needing more is refused as `TooMuchMemory`, with a message suggesting a re-pack with a 64 MB dictionary or less.
- **Why:** 64 MiB matches 7-Zip's largest standard preset ("Ultra" uses a 64 MB dictionary), so ordinary mods are not
  affected. The limits are process-wide, so ObsidianMM sets them itself rather than trusting whatever value is current.
  An LZMA2 archive may still *declare* a larger dictionary: SharpCompress only stores history actually decoded, up to
  the limit, so declaring alone costs nothing.
- **Revisit:** if a real mod needs more, raise the constant (`ArchiveStager.MaxDecoderMemoryBytes`) after a memory test.

## D-017 — How a Nexus download is verified (S04, 2026-12-01)

- **Decision:** after a download, ObsidianMM computes its MD5 and asks Nexus Mods (v1 `md5_search`) which mod files have
  it. If Nexus answers and the requested mod file is not among them, the download is deleted and not imported. If Nexus
  can't be asked (network, quota, server error), the file is kept, the size check still applies, and the job says
  "not verified by Nexus Mods".
- **Why:** Nexus file lists carry no hash (official client types), so this lookup is the only provider check. Refusing
  every download whenever the API is briefly unavailable would make downloads unreliable for little gain. A mismatch,
  though, is never imported.
- **MD5:** it is what Nexus records. It detects corruption and substitution by anyone who can't make the original upload
  collide. ObsidianMM's own SHA-256 still identifies files in the library.
- **Cost:** one API request per completed download.

## D-018 — A damaged database is replaced, never repaired in place (S05, 2026-12-01)

- **Decision:** startup runs `PRAGMA quick_check` before anything writes. If it fails, ObsidianMM writes nothing to the
  file and offers to replace it with the newest migration backup, keeping the damaged file and its WAL files aside
  unchanged. Without a backup it closes and names the file. ObsidianMM never tries `REINDEX`, `VACUUM` or similar
  repairs on a damaged file.
- **Why:** an in-place repair can lose more data and cannot be undone; a kept copy can still be examined or recovered by
  hand. The backup may be older than the damage, and the message says what that means: game folders are not changed,
  and mod files installed after the backup show as files ObsidianMM doesn't manage, so they are never overwritten.
- **Retention:** the 5 newest migration backups are kept; only files matching ObsidianMM's backup name pattern are ever
  removed.

## D-019 — How the My Mods page was split (S06, 2026-12-02)

- **Decision:** `MyModsViewModel` keeps its public surface as four child view models: `Check`, `Install`,
  `Verification` and `Installed`. Members keep their names; callers change only by the part they go through
  (`MyMods.Install.InstallCommand`). Shared state is one `MyModsContext`: the game in use, the log and a single
  busy flag, so only one thing runs on the page at a time, as before. The page view model creates the parts, owns
  Cancel, and on a game change resets every part in the old order.
- **Why:** moving members unchanged lets the existing 151 desktop tests and the screenshot harness prove that behaviour
  did not change; renaming at the same time would have hidden real changes among mechanical ones. Updates stay with
  the installed list (`Installed`) because they fill the same rows.
- **How it was checked:** one part per commit and CI run; CI screenshots compared pixel by pixel with S05, ignoring only
  text that differs between two runs of identical code (TEST_MATRIX.md, "S06").

## D-020 — Inno Setup pinned to 6.7.4, checked by hash and signature (S07 repairs, 2026-12-02)

- **Decision:** the setup is built with Inno Setup 6.7.4. CI downloads `innosetup-6.7.4.exe` from the official
  `jrsoftware/issrc` GitHub release and installs it per-user into a private folder only if its SHA-256 is
  `a549929319f9120716677c685535ca4671e4b937b5fdc87e2585f32d8eb30e8c` and Windows reports a Valid signature from
  Pyrsys B.V. Any other version is refused. A local build without `-InstallInnoSetup` may use another Inno Setup 6, with
  a warning; release builds come from CI.
- **Why 6.7.4 and not 7:** 6.7.4 (2026-10-28) is the newest release of the major version the script was written and
  tested for. Inno Setup 7 (recommended upstream since 2026) is a new major version; moving to it is a separate change
  with its own test run. jrsoftware asks commercial users to buy a licence; ObsidianMM is GPL and not sold, and the
  licence text (NOTICE.md) allows free use. Revisit with the owner if that changes.
- **Where the hash comes from:** jrsoftware.org publishes signatures, not hashes. The hash was taken from the official
  release download on 2026-12-02, and CI also checks the signature, so a changed file is refused either way.
- **To update:** change the version, hash, URL and publisher together in `tools/release/build-installer.ps1` and the
  version in `tools/release/test-installer.ps1`; record the new hash here.

## D-021 — How installed-mod search and the long list work (S09, 2026-12-02)

- **Decision:** search matches every word of the query, ignoring case, in a mod's name, version label or archive file
  name. The search box appears once a game has 10 or more installed mods. The list is virtualized and shows at most 200
  matching rows, with a line saying what is left out. "Enable/Disable/Uninstall selected" act only on selected rows
  that are shown; "Repair all" still covers every installed mod. The search is kept when the list reloads and cleared
  when another game is chosen.
- **Why:** with 10,000 mods the page took minutes to open (BUG-007). Acting only on visible selections means a hidden
  selection can never be changed by surprise; every action still shows its exact plan before Apply.
- **Short lists:** with fewer than 10 mods nothing changes on screen, which keeps the existing screenshots comparable.

## D-022 — Temporary files are journaled before they are written (CQA-03, 2026-12-02)

- **Decision:** before copying a file into a game folder, the coordinator journals a `temporary-planned` record with the
  temporary file's random name (`.omm-<id>.tmp`). After the verified copy it journals `temporary-written`, as before;
  only then may the file be moved into place. Recovery's own restore from a backup does the same.
- **What recovery does with a planned name that has no `temporary-written` record:** it removes the file if it exists
  and is a plain file, whatever its content (missing, partial or complete). It was never moved into place, because the
  move comes after `temporary-written`, and its name was chosen at random and journaled first, so it is ours. A link
  with that name is not followed or removed; recovery stops for review instead. A `.omm-*.tmp` the journal does not
  name is never touched.
- **Why:** a crash between the copy and the old journal record left a hidden file in the mods folder that no one knew
  about (NEXT_PHASE_ROADMAP.md, step 2). Evidence: `CrashRecoveryTests`, six cases failing in run 46887664728.


## D-023 — Larger interface by default, solid panels, thinner glow (readability, 2026-12-02)

- **Decision:** Settings → Appearance gains **Size** (text and layout, 100–150 %, steps of 5). The whole window is laid
  out larger through one `LayoutTransform`, so text, controls and spacing grow together. The default is **115 %**, and
  a settings file saved before the setting existed gets the default too. At 100 % text keeps `Display` formatting; at
  larger sizes it uses `Ideal`, which is drawn at the scaled size instead of being snapped at the original one. The
  smallest window and the right-rail collapse width are measured after scaling.
- **Panels are solid:** the glass brush is no longer see-through. With effects on it is the colour that 80 % panel
  over the canvas gave before, so themes look the same; reduced effects uses the plain panel colour. The command
  palette's backdrop is the solid canvas colour. This supersedes the "72–82 % opacity" glass token in DESIGN_SYSTEM.md.
- **Glow is a thin halo:** blur radius 2–10 (was 4–20), opacity 0.12–0.42 (was 0.15–0.60). It still never sits on text.
- **Floors:** no text below 13 units before scaling (15 at the default size); disabled controls fade to 60 % (was 45 %).
  `ReadabilityTests` checks every XAML file.
- **Why:** the owner found the text too small and the glow and see-through panels blurry (2026-12-02).
