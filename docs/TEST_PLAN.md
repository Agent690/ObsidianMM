# Acceptance and test plan V3.3

The requirements below are V3.3 as approved, one sentence per line with the words unchanged (reflowed on 2026-12-02 from one paragraph per section). What is and isn't implemented is listed after them, with evidence.

## Evidence and gates

- Every phase records exact commands, commit, environment, pass/fail/skip counts and evidence.
- Windows fixtures only until owner-approved backed-up real-game test.
- Locked restore, Release build, xUnit, analyzers, secret/dependency/license scans, SBOM.
- Test traversal, absolute/UNC/device/ADS/reserved names, Unicode/case aliases, reparse/hardlinks, malformed/nested/bomb archives, limits/cancel/disk full, scanner unavailable/threat, no execution.
- Inject failure before/after each journal, filesystem and DB transition; restart repeatedly, verify original hashes or explicit blocked recovery.
- Test shared ownership, unmanaged collision, drift, locked files, running game, stale plan, concurrency, backup corruption, migration rollback, profile A-B-A, dependency cycles, version pins, restore and cleanup references.
- Mock Nexus auth/revoke/429/TLS/redirect/NXM/expired links/range/ETag/size/partial download; watcher overflow/duplicates/incomplete imports.
- Test automation opt-in/revocation and policy change, imported manifests, metadata and thumbnail limits.
- Test all seven palettes, persistence, keyboard, contrast, 1280x720/1920x1080/2560x1440 and 100–200% DPI, reduced effects, measured performance.
- Clean Windows installer/uninstaller, signed artifacts or unsigned disclosure/no auto-update, checksums, SBOM, license notices, public Nexus registration and owner approval.
- No unresolved critical/high security or data-loss defects.
- No tests executed in Phase 00.

## Where each gate is tested

| Gate | Where |
|---|---|
| Commands, commit, counts and evidence per phase | [history/PROGRESS.md](history/PROGRESS.md) (00–19), [stabilization/TEST_MATRIX.md](stabilization/TEST_MATRIX.md) (S00 onward) |
| Locked restore, Release build, xUnit, analyzers, secret, dependency and license scans, SBOM | `.github/workflows/ci.yml`, `release-build.yml` |
| Paths, archives, limits, scanner states | `ArchivePathRulesTests`, `ArchiveStagerTests`, `ArchiveCorpusTests` |
| Failure injection at every journal, file and database step; repeated restarts | `CrashRecoveryTests` (fault injector) |
| Ownership, collisions, drift, locks, running game, stale plans, concurrency, migrations, profiles A-B-A | `DeploymentTests`, `LifecycleTests`, `ProfileTests`, `DatabaseTests` |
| Nexus (mocked), NXM, ranges, partial downloads, watched folders | `NexusTests`, `DownloadFolderWatcherTests` |
| Seven palettes, contrast, DPI and sizes, reduced effects, performance | `ThemeCatalogTests`, CI screenshots, `--measure` |
| Installer and uninstaller, checksums, SBOM, notices | `test-installer.ps1`, `test-msi.ps1`, `test-clean-install.ps1` |
| Signed artifacts, public Nexus registration, owner approval | **open**: MISS-003, MISS-002, [RELEASE_CHECKLIST](stabilization/RELEASE_CHECKLIST.md) |
| Owner-approved real-game test | **open**: MISS-001, [guides/SMOKE_TEST_WUKONG.md](guides/SMOKE_TEST_WUKONG.md) |
