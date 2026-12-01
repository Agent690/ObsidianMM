# Test matrix

**Baseline:** run **46617634522** on `main` at 521b14e, Windows (GitHub `windows-latest`, build 26100):

| Check | Result |
|---|---|
| Build | 0 warnings / 0 errors (`TreatWarningsAsErrors`); `dotnet format --verify-no-changes` passes |
| Tests | **868 passed / 0 failed / 0 skipped**: Integration 529, Core 188, Desktop 151 |
| `--self-check` | Exit code 0 |
| Release candidate | gitleaks reports no leaks; no vulnerable packages; 12 licensed components; zip and clean-install test all PASS |
| Installer | Install, files, shortcuts, Apps entry, self-check, real start, upgrade and uninstall all PASS |
| `--measure` | Startup 737–741 ms, working set 111.5 MB (CI runner, not reference hardware) |

**Commands** (CI is the only build environment; there is no local SDK in the assistant's workspace):

```
dotnet restore ObsidianMM.slnx --locked-mode
dotnet build ObsidianMM.slnx -c Release --no-restore
dotnet test ObsidianMM.slnx -c Release --no-build
dotnet format ObsidianMM.slnx --verify-no-changes
ObsidianMM.exe --self-check
ObsidianMM.exe --measure <file.json>
tools/package-release.ps1; tools/test-clean-install.ps1; tools/build-installer.ps1; tools/test-installer.ps1
```

## Coverage by area

The counts are test methods, with theory cases in brackets. "Gap" lists what is not covered today and which phase adds it.

| Area | Existing tests | Gap → phase |
|---|---|---|
| Deployment planning and execution | `DeploymentTests` 20 (6); `InstallServiceTests` 31 (3) | Junction or hard link swapped between check and write → S01 |
| Crash recovery (deployment) | `CrashRecoveryTests` 7 (3): every fault point, crash during recovery, repeated crashes, drift, missing backup, temp ownership; `RepairRecoveryTests` 6; `DeploymentTests.Torn_final_journal_line_is_ignored` | Journal corrupted in the middle; journal without "begin" → S02 |
| Save backups and restore | `SaveBackupTests` 10 | Crash during restore; power loss after the rename; re-hash before delete → S02 |
| Archive staging | `ArchiveStagerTests` 26 (12); `ArchiveRulesTests` 11 (59); `SecurityTests` 12 (6) | Decoder dictionary memory; adversarial corpus → S03 |
| Classification | `ClassifierTests` 35 (6) | — |
| Nexus API and links | `NexusTests` 37 (28) | Provider hash (if the API offers one) → S04 |
| Downloads | `DownloadQueueTests` 15; `DownloadFolderWatcherTests` 12 (8) | A slow stream over 30 minutes → S04 |
| Database | `DatabaseTests` 12; `TaskQueueTests` 9 | Startup integrity check; damaged database → S05 |
| Mod lifecycle and profiles | `LifecycleTests` 22; `ProfileTests` 18; `LifecycleFlowTests` 12 | Bulk-run preview fidelity → S01; stop points in partial runs → S06 |
| Updates | `UpdateTests` 15 (5) | — |
| Frameworks | `FrameworkTests` 17 | — |
| Games and detection | `DetectionTests` 23 (12); `GameProfilesTests` 5 (shared rules for every game); `GameRepositoryTests` 4 | — |
| Game workflows (fixtures) | `WukongWorkflowTests` 13; `StellarBladeTests` 14 (6) | Real games → S10 |
| Diagnostics | `DiagnosticsTests` (Core 8 (24), Integration 10); `DiagnosticsPagesTests` 12 | — |
| Desktop pages | `AppearanceViewModelTests` 16; `GamesViewModelTests` 14; `MyModsViewModelTests` 13; `InstallFlowTests` 13; `ShellViewModelTests` 9; `ProfilesViewModelTests` 9; `NexusViewModelTests` 8; `DownloadsViewModelTests` 6; `CommandPaletteViewModelTests` 6; `FrameworksViewModelTests` 5; `VerificationFlowTests` 5; `PageCatalogTests` 4 | — |
| Themes and appearance | `ThemeTests` 14 (15); `JsonAppearanceSettingsStoreTests` 8 | An eighth theme → S08 |
| Architecture rules | `ArchitectureTests` 4 (6) | — |
| Packaging and installer | CI scripts (see above) | Upgrade that removes files; pinned Inno Setup → S07 |
| Performance | `--measure` in CI | 10k-record search; reference hardware → S09 |
| Real-world | — | Owner smoke tests on Windows 10/11 → S10 |
