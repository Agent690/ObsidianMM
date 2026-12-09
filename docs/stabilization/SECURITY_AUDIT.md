# Security audit (S00 baseline)

- **Scope:** `main` at **521b14e**, read on 2026-12-01 by Claude Code.
- **Method:** I read the code in each area against [THREAT_MODEL.md](../THREAT_MODEL.md) and the blueprint, then checked which tests cover each control. No dynamic attack testing was done in S00. Findings are filed in [BUG_TRACKER.md](BUG_TRACKER.md).
- **Not independent:** the same assistant wrote much of this code. An independent review (S11) is still required before any public release.

**Overall:** no Critical or High issue was found. The main controls are in place and tested. The gaps are about crash-safety outside the deployment coordinator, path-based rather than handle-based link checks, and decoder memory limits.

## 1. Filesystem and deployment safety

**In place (verified by reading the code):**
- **One writer.** `DeploymentCoordinator` is the only code that changes game files. Every change is planned and sealed with a SHA-256 plan hash, then re-checked step by step before anything runs: `Revalidate` refuses on any difference.
- **Each step:** journal the intent (fsync) → back up → write to a temp file next to the target → re-check for links → rename without overwrite → verify the hash afterwards.
- **Never touches what isn't ours:** unmanaged files are never overwritten or deleted. A managed file changed outside the app ("drift") blocks the change.
- **Strict targets:** `ResolveTarget` keeps every target inside the deploy root, rejects `..`, rooted, device and UNC names, and refuses a path through a link or junction. `EnsurePlainFile` refuses symlinks and files with more than one hard link.
- **Locks and the game:** one lock file per installation (`FileShare.None`), and the app checks the game process before forward writes and rollback and defers recovery if the game is running. The process can still start between a check and a write.
- **Lockdown:** any running or recovery-blocked transaction stops all further changes to that game (`EnsureNotBlocked`).

**Risks:**
- RISK-001: link checks are by path, not by handle (TOCTOU). **Fixed in S01** (folders held during writes; run 46656058378).
- RISK-002: bulk runs execute rebuilt plans rather than the previewed ones. **Fixed in S01** (compared with the preview; run 46656058378).

**Tests:** `DeploymentTests` (20), `CrashRecoveryTests` (7), `RepairRecoveryTests` (6), `InstallServiceTests` (31), `LifecycleTests` (22), plus the Wukong and Stellar Blade workflow tests.

## 2. Crash recovery and data-loss prevention

**In place:**
- **Startup recovery** runs before any page loads (`CompositionRoot.InitializeStorage`):
  - committed transactions are finalised;
  - anything else is undone newest-first, checking the disk before each undo;
  - anything that doesn't match blocks for review instead of guessing.
  - It is idempotent and survives a crash during recovery itself (tested).
- **The journal** writes one JSON line per record with `Flush(flushToDisk: true)`, and a torn final line is ignored (tested).
- **Database:** migrations back the database up first, run each step in a transaction, and a database newer than the app is refused.
- **Save snapshots** are copied with SHA-256, re-checked against the source, and published by an atomic folder rename. Pinned snapshots are never pruned.

**Defects:**
- BUG-001: a save restore isn't journaled, so a crash part-way leaves mixed saves.
- BUG-002: corruption in the middle of a journal stops recovery early.
- BUG-003: save restore copies without flushing.
- BUG-004: a journal without its first line leaves a stale `running` row.
- BUG-005: restore deletes without re-hashing.

**S02:** BUG-001 to BUG-005 fixed and tested (`JournalDamageTests`, `SaveBackupTests`; run 46661188296). Still untested: a real power cut.

## 3. Archive security

**In place (`ArchiveStager`, `ArchivePathRules`, `FileTypePolicy`):**
- **Format** is recognised by signature bytes; the extension is trusted only for a loose `.pak`.
- **Entries are validated before anything is written:**
  - encryption and multi-volume archives are refused;
  - symlink and junction entries are refused (Windows reparse and Unix mode bits);
  - unsafe names are refused (path traversal included): absolute, `..`, device names, reserved characters, depth or length limits;
  - Windows case and look-alike name collisions, and file/folder name clashes, are refused;
  - the declared size per entry and in total is checked;
  - installers and scripts are excluded and never extracted.
- **Live limits during extraction:** 20,000 entries, 2 GiB per file and in total, 15 minutes, a free-space margin, and `CreateNew` writes only, inside a marked private staging folder.
- **Clean-up** removes a folder only if it is directly in the staging root and carries the marker file.
- **Malware scan:** Microsoft Defender runs on the staged folder, and a detection deletes everything. The app never claims a scan passed when the scanner was unavailable.

**Risk:** RISK-003, decoder dictionary memory for crafted 7z/RAR archives. **S03:** not reproducible as written with SharpCompress 0.50.11; ObsidianMM now sets the decoder limits itself before every staging, and a crafted-archive corpus runs in CI (`ArchiveCorpusTests`, run 46682926920).

**Tests:** `ArchiveStagerTests` (26 tests, 12 cases), `ArchiveRulesTests` (11 tests, 59 cases), `SecurityTests` (12).

## 4. Nexus download integrity

**In place:**
- **API key:** stored with DPAPI (current user) and sent per request on `api.nexusmods.com` only, never as a default header (`NexusApiClient` L193).
- **Redirects:** followed by hand (at most 3). Every hop must be HTTPS on an allow-listed host (`nexus-cdn.com`, `nexusmods.com` and their subdomains), on the default port, with no user-info.
- **Partial files:** resumed only for the same recorded resource with a strong ETag or Last-Modified value and a matching byte range and total size. The app restarts ambiguous partial downloads. Partial files never install.
- **Size limits:** an over-limit or longer-than-expected stream is discarded.
- **NXM links** are parsed strictly: scheme, game, numeric ids, `key` and `expires` together, and an expiry check. Signed query values are redacted from logs.
- **Cross-game guard:** a file downloaded for one game is refused for another (Phase 18).

**Risks:**
- RISK-005: downloads are verified by size only, with no provider hash. **Fixed in S04:** checked with Nexus by MD5 (`md5_search`, D-017; run 46689520759).
- RISK-006: the 30-minute client timeout interrupts large slow downloads. **Fixed in S04**, and it was worse: bodies were held in memory before writing. Now streamed, with a 60-second read timeout (run 46689520759).

**Tests:** `NexusTests` (37 tests, 28 cases), `DownloadQueueTests` (15), `DownloadFolderWatcherTests` (12).

### 4a. Framework downloads from GitHub (owner request, 2026-12-04, PR #114)

**In place:**
- **Source:** only the repository the game profile names for each framework (`UE4SS-RE/RE-UE4SS`, `czastack/B1CSharpLoader`). The release list comes from `api.github.com` without an account or token.
- **What is offered:** stable releases only (no drafts or pre-releases), and in each only the asset matching the profile's pattern, served from `https://github.com/<repository>/releases/download/`.
- **Integrity:** a file is downloaded only if GitHub publishes a SHA-256 for it, and kept only if it matches. A mismatch deletes the file. This is the owner's choice of trust (GitHub's published digest); ObsidianMM pins no checksums of its own.
- **Transport:** `SafeDownloader` with the hosts release origin `github.com` and exact GitHub asset hosts `release-assets.githubusercontent.com`, `objects.githubusercontent.com` and `github-releases.githubusercontent.com`, HTTPS, at most 3 redirects, a 512 MB limit.
- **Installing is unchanged:** the downloaded archive goes through the archive check, Defender scan, preview, code consent and Apply on My Mods.

**Risks:** a compromised upstream release would carry a matching digest; the scan, the preview and the owner's consent are the remaining checks. GitHub’s asset hosts serve content from other repositories. The download starts at the configured upstream repository and must match its published digest.

**Tests:** `FrameworkReleasesTests` (9), `FrameworkDownloadTests` (7), `FrameworkDownloadXamlTests` (3 cases).

## 5. SQLite reliability

**In place:**
- WAL journal mode, `busy_timeout = 5000`, foreign keys on, and no connection pooling, so every operation gets a fresh, short-lived connection.
- Migrations are numbered without gaps; there is a backup before migrating and a `foreign_key_check` after it.
- Values are always bound as parameters. SQL text is built only from constants (`Columns`, `Select`, `UnusedCondition`) and generated parameter names (`$m0…` in `SqliteDeploymentStore.GetOwnedPaths`). I checked every interpolated `CommandText`.

**Risk:** RISK-004, no startup integrity check, and `synchronous` is not set explicitly. **Fixed in S05** (`quick_check` before any write, restore from the latest migration backup, `synchronous = FULL`; run 46699516285).

**Tests:** `DatabaseTests` (12), `TaskQueueTests` (9), and store tests inside each feature suite.

## 6. Mod lifecycle

**In place:**
- Enable, disable, repair, uninstall and undo all go through the coordinator.
- Dependency and conflict checks block unsafe changes; a profile switch rolls back the first step if the second fails.
- Vanilla Mode remembers what to restore.

**Risk:** RISK-002. **Maintainability:** MAINT-001.

## 7. Installer

**In place (`installer/ObsidianMM.iss`):**
- Per-user install with no administrator rights and nothing machine-wide (tested: no HKLM entry).
- No wildcard deletes.
- Disable and uninstall restore the saved per-user `nxm://` association if it still points at this install. Uninstall keeps user data.
- Restart Manager closes a running copy before installing.
- **Tested on every CI run:** install, file hashes, shortcuts, Apps entry, self-check, a real start, upgrade and uninstall.

**Risks:**
- RISK-007: upgrades leave stale files. **Fixed in S07 repairs:** only unchanged files the previous `FILES.sha256`
  listed (run 46727776356). CQA-01 adds a plain-path check and holds parent directories during cleanup. Installers still need a fresh Windows run.
- RISK-008: the Inno Setup version isn't pinned. **Fixed in S07 repairs:** 6.7.4, hash- and signature-checked (D-020).
- MISS-003: releases are unsigned.

## 8. Supply chain and secrets (from Phase 19, re-checked at baseline)

On run 46617634522:
- Locked restore, pinned SDK and packages.
- gitleaks found no leaks across the whole history.
- No known vulnerable packages.
- SBOM and licence allow-list: 12 third-party components, all MIT or Apache-2.0.

## 9. Frameworks and native code (added 2026-12-02)

**In place (`FrameworkLayouts`, `FileTypePolicy`, `InstallPolicy`, `GameVerificationService`):**
- `.dll`, `.asi` and `.lua` files are blocked everywhere except inside an exact, reviewed framework layout: UE4SS and
  CSharpLoader for Wukong. Stellar Blade offers none.
- A framework installs only after the verification check has also covered the framework folder on the current game
  build, and only with the user's consent each time. It is never installed automatically, and Maximum Security
  blocks it.
- ObsidianMM never runs framework or mod code. The game loads it when it starts.

**Limit:** once the game loads a framework, that code runs with the user's rights. A checksum or a clean scan doesn't
make it safe (THREAT_MODEL), so this is a residual risk (section 10).

**Tests:** `FrameworkTests`, `InstallPolicyTests`.

## 10. Residual risks (added 2026-12-02)

These remain by design or because nothing can remove them. Each is stated in THREAT_MODEL.md or found in the code.

- **Same-user malware** can change files, the database, logs and backups. ObsidianMM detects what it can
  (hashes, drift, the startup integrity check) but cannot prevent it.
- **Code the game loads** (frameworks and their mods) runs with the user's rights once the game starts.
- **Archive parsing runs restricted, but not in an AppContainer.** Since CQA-01 it runs in a separate worker process
  (`ObsidianMM.exe --archive-worker`, `Platform/ArchiveWorker.cs`), so a decoder that hangs or crashes can be stopped
  without the app. Since PR #116 (`Platform/WorkerSandbox.cs`) the worker lowers itself to **low integrity** before it
  reads the archive, so it can write only into its staging folder (the one folder labelled for low integrity), and it
  runs in a **job object** that ends it with ObsidianMM, lets it start no other program, caps it at 1 GB and keeps it off
  the clipboard and the desktop and display settings. ObsidianMM uses an extraction only from a worker that reports low
  integrity; any failure to restrict refuses the archive. **Residual risk:** the worker still runs as the user, so a
  decoder flaw could read that user's files and use the network. It is also limited by size, entry count, time, disk
  space and decoder memory (S03), and stopped after 10 seconds if it does not exit (CQA-04).
- **Malware scanning can miss things**, and it may be unavailable. The five scan states are shown honestly. Only
  Defender is supported.
- **The game can be started between the running check and a write.** The window is short and is detected where
  possible (`ProcessGameRunningProbe`); recovery handles an interrupted change.
- **Logs are local, bounded and redacted, but not tamper-proof.** Backup hashes detect corruption, not same-user
  tampering.
- **A Nexus download that Nexus can't confirm** (no MD5 answer) is kept, checked by size only and labelled "not
  verified by Nexus Mods" (S04).
- **Builds are unsigned** until the owner provides a certificate (MISS-003).
- **No real-game run** (MISS-001), and **no independent review** yet (S11).

## 11. Edge inputs (AUDIT-01, 2026-12-09)

Code read at `main` `cf1e565`; nothing was run against a real game. Each area lists the evidence that it holds, or a finding.

| Area | What was checked | Evidence | Result |
|---|---|---|---|
| Archive entry names | `..`, absolute and UNC paths, drive letters, alternate data streams, reserved device names (including COM0/LPT0), 8.3 short names, trailing dots and spaces, invalid characters, Unicode forms, collisions | `ArchivePathRules`; 75 data rows in `ObsidianMM.Core.Tests/ArchiveRulesTests.cs` | Holds |
| Archive link entries | Unix symlink type in zip attributes, Windows reparse attribute, `LinkTarget` from SharpCompress | `ArchiveStager.IsLinkEntry` (`ArchiveStager.cs:505`); `ArchiveStagerTests.Symlink_entries_are_rejected`, `Windows_reparse_point_entries_are_rejected` | Holds for zip. RAR and 7z links rely on `LinkTarget` and have no test (**not verified**); any link that reached disk is still refused by `StagedFolderVerifier` (BUG-037) |
| Archive size and shape | Nesting depth, entry count, lying sizes, overlapping blocks, decoder memory | `ArchiveCorpusTests` (hostile corpus), `ArchiveStagerTests` | Holds |
| Worker report | File list, risk labels, hashes, links and blocked types re-checked on disk | `StagedFolderVerificationTests` (BUG-037) | Holds |
| Junctions inside the game folder | Every folder from the game root to the target is opened without following reparse points and held against rename while writing | `SafeFiles.HoldFolders` (`SafeFiles.FolderHold.cs`), used at `DeploymentCoordinator.cs:321,351,380,618` | Holds |
| Same game folder registered twice | Game roots are stored after `Path.GetFullPath` only (`InstallValidator.cs:31`); `root_path` is unique case-insensitively (`Schema.cs:38`) | Code read; `FolderIdentityTests` | **Finding A1**, fixed (BUG-040) |
| Named pipe | `PipeOptions.CurrentUserOnly` on both ends, one message per connection read to the end, 4096-character cap; messages are either "activate" or an nxm link that the user still reviews | `SingleInstance.cs:26,49-55`; `StartupGateTests` (BUG-029) | Holds; **finding A2** fixed (BUG-041) |
| nxm:// links | Strict shape (game, mod and file ids), 2048-character cap, regex time-outs, duplicate parameters, key and expiry together, unsupported games refused before any request | `NxmLink.TryParse`; `NexusTests` (15 rejected shapes, `NexusTests.cs:121-135`), `Unsupported_game_links_are_not_opened` | Holds |

**A1 (Medium): one game folder can be registered as two installations.** `GetFullPath` does not resolve 8.3 short names (`C:\PROGRA~2\…`), `subst` drive letters or junctions, so the same folder can be added twice under different spellings. Each installation has its own lock and its own file-ownership table, so one could remove or overwrite a file the other owns. Fixed by BUG-040 (PR #150): adding a game or confirming a move compares the folder's volume serial number and file id with every stored installation (`FolderIdentity.IsSameFolder`) and refuses a match.

**A2 (Low): a process running as the same Windows user can hold the pipe open.** The listener reads until the client closes (`ReadBlockAsync`), with no time limit, and accepts one connection at a time. A client that connects and never closes blocks link hand-over until ObsidianMM restarts; a second launch then shows "ObsidianMM is already open". Only a program already running as the user can do this. Fixed by BUG-041 (PR #151): each connection gets 2 seconds to send and close; a slower sender is dropped with whatever it sent.

## Threat-model coverage

| THREAT_MODEL control | Status |
|---|---|
| Journaled, verified deployment; no unmanaged overwrite | In place; folders held against swaps since S01 |
| Strict archive validation and limits | In place; decoder memory limits pinned since S03 |
| HTTPS, approved endpoints, no credential forwarding on redirects | In place |
| Strict NXM parsing; signed values redacted | In place |
| DPAPI user-scope secrets; revoke and logout | In place |
| Redacted, bounded local logs | In place (pattern-based; reports are reviewed before sharing) |
| Emergency lockdown on unresolved recovery | In place |
| Pinned dependencies, secret scan, vulnerability scan, SBOM, licence review | In place |
| Signed releases, or disclosed unsigned with no auto-update | Disclosed unsigned; no auto-update code |
| Independent security review | **Pending (S11)** |
