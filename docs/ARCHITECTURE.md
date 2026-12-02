# Architecture

How ObsidianMM is put together, and the step-by-step way to extend it. Read this before adding a game, a page, a setting, a table or a provider. The safety rules behind it are in [DEVELOPMENT_BLUEPRINT.md](DEVELOPMENT_BLUEPRINT.md) and [THREAT_MODEL.md](THREAT_MODEL.md).

## Projects and layering

```
            ┌───────────────────────── ObsidianMM.Desktop (WPF, composition root) ─────────────────────────┐
            │  Views · ViewModels · Composition · Platform · Themes · Navigation · Harness                    │
            └───────┬───────────────┬────────────────┬───────────────┬────────────────┬───────────────────────┘
                    │               │                │               │                │
        ObsidianMM.Deployment  ObsidianMM.Games  ObsidianMM.Providers  ObsidianMM.Infrastructure  ObsidianMM.Application
        (writes game folders)  (game rules)      (Nexus Mods, HTTP)     (SQLite, files, DPAPI)      (startup self-check)
                    │               │                │               │                │
                    └───────────────┴────────────────┴───────┬───────┴────────────────┘
                                                     ObsidianMM.Core
                                       (models, ports, policies — no I/O, no packages)
```

| Project | Owns | May reference |
|---|---|---|
| **Core** | Domain records, interfaces ("ports"), pure policies such as install rules, dependency checks and redaction. No file, database, network or WPF code, and no packages. | nothing |
| **Games** | Game profiles (`Profiles/`), detection (Steam, Epic, manual), install validation, package classification, the running-game probe. | Core |
| **Deployment** | Everything that changes a game folder: the journaled coordinator, installs, lifecycle, verification check, save backups, Mod Doctor, storage clean-up. | Core |
| **Providers** | Nexus Mods API client, download queue, safe downloader, update checks. | Core |
| **Infrastructure** | SQLite stores, the content library, archive staging, DPAPI secrets, logs, settings. | Core, Application |
| **Application** | Startup self-check. | Core |
| **Desktop** | WPF views and view models, and the only place where implementations are wired to interfaces (`Composition/`). | everything |

`ArchitectureTests` enforces these rules on every build. It checks project references, keeps WPF out of everything but Desktop, keeps packages out of Core and requires central version pinning.

**The UI never writes a game file.** View models call Deployment services. Those plan a change, show it, and run it through `DeploymentCoordinator`, which holds the lock, writes the journal, takes backups and checks ownership. Every write, delete or repair in a game folder runs inside `SafeFiles.HoldFolders`, which keeps the folders on the way open so none can be swapped for a junction; new writing code must do the same. A bulk run must still match its preview (`ModLifecycleService.PreviewDifference`, DECISIONS D-014).

## Desktop folders

| Folder | Contents |
|---|---|
| `Composition/` | `CompositionRoot.Build` plus one `*Services.cs` per area: `PlatformServices`, `StorageServices`, `GameServices`, `ModServices`, `NexusServices` and `ViewModelServices`. Also `AppEnvironment` (what differs between a normal run and CI checks) and `StartupStatus`. |
| `ViewModels/` | One view model per page. My Mods is a page view model with four parts (S06, DECISIONS D-019): `ArchiveCheckViewModel` (`MyMods.Check`), `InstallPreviewViewModel` (`.Install`), `VerificationPanelViewModel` (`.Verification`) and `InstalledModsViewModel` (`.Installed`, with search, D-021), sharing a `MyModsContext`. `IActiveGame` is the game every page works on. |
| `Views/` | One `ResourceDictionary` per page holding a `DataTemplate` for its view model, merged in `MainWindow.xaml`. |
| `Navigation/` | `PageKey` and `PageCatalog`: titles and descriptions of the ten pages. |
| `Platform/` | Windows adapters: pickers, shell, the `nxm://` registration and the single-instance hand-off. |
| `Themes/` | Seven palettes and the shared control styles. |
| `Harness/` | CI only: `--self-check`, `--screenshots`, `--measure`, and the synthetic fixtures they use. The screenshots of each page are in their own `ShellHarness.<Page>.cs` file (S09). |

## Conventions

- **One game in use.** Pages read `IActiveGame.ActiveInstallation` when they act, and drop per-game state in `ActiveGameChanged`. Never default to a particular game: with no game chosen, a page explains that instead of guessing.
- **Profiles are data.** Game-specific paths, process names, store ids, frameworks and save locations live in a `GameProfile`, never in `if (game == …)` code.
- **Settings keys** are listed once, in `Infrastructure/Database/SettingKeys.cs`, and read and written through `SettingsTable`. A missing key means "not set", and each feature picks its safe default.
- **SQL** goes through `Infrastructure/Database/Sql` (`Command`, `Execute`, `Scalar`, `Timestamp`). Parameters are always bound, and timestamps are ISO 8601 UTC.
- **Sizes** shown to people use `Core.Text.ByteSize` (`Format`, or `FormatProgress` for values that change while you watch).
- **Logs** go through `IAppLog`, and every line is redacted. Never log keys, signed URLs or personal paths yourself.
- **Style:** file-scoped namespaces, `System` usings first, warnings are errors, and `dotnet format` must leave the tree unchanged.

## Recipes

### Adding a game

1. Collect evidence: store ids, executable, project folder, mod folder, save locations and the Nexus domain. Record the sources in `docs/GAME_COMPATIBILITY.md`.
2. Add `src/ObsidianMM.Games/Profiles/<Game>Profile.cs` with a static `Profile` (and frameworks, if any have been reviewed), using `StellarBladeProfile.cs` as the model. Keep `IsVerified = false`.
3. List it in `GameProfiles.All` and, if useful, add a shortcut property next to the existing ones.
4. `GameProfilesTests` now checks it automatically: unique ids, no overlap with other games, and paths inside its own project folder.
5. Add fixture tests modelled on `StellarBladeTests`: detection, validation, classification, the verification check and the full lifecycle on a temporary copy of the layout. Also add `docs/SMOKE_TEST_<GAME>.md` for the owner.
6. If the game's mods are not Unreal `~mods` PAKs, add a classifier for it under `Games/Classification`. Today a single `UnrealPackageClassifier` serves every game, so this also means choosing the classifier by profile in `ModServices`. Do not stretch the Unreal rules to fit.

### Adding a page

1. Add a value to `PageKey`, plus its title and description to `PageCatalog`.
2. Write `ViewModels/<Name>ViewModel.cs`. Take dependencies through the constructor, including `IActiveGame` if it is per game, and subscribe to `ActiveGameChanged`.
3. Write `Views/<Name>View.xaml` as a `DataTemplate` for the view model, and merge it in `MainWindow.xaml`.
4. Register the view model in `Composition/ViewModelServices.cs`, then give it a constructor parameter and a page-map entry in `ShellViewModel`.
5. Add view-model tests using the fakes in `Desktop.Tests/Fakes.cs` (`TestActiveGame`, `FakeStager`, …), and a screenshot method in a new `Harness/ShellHarness.<Name>.cs`, called from `RenderScreenshots` in `ShellHarness.cs`.

### Adding a stored setting

Add a constant to `SettingKeys` with a comment saying what the value means. Read and write it with `SettingsTable`, either from a small store interface in Core or from an existing store in that area.

### Changing the database

1. Append a `Migration(n + 1, "…", Vn+1)` in `Infrastructure/Database/Schema.cs`. Never edit an earlier migration.
2. Update `DatabaseTests` (expected tables) and add a migration test.
3. Older databases are migrated on start after a backup, and a database newer than the app is refused.

### Adding a provider (another mod site)

1. Put its API client and download logic in `Providers/<Name>/`, behind Core interfaces. Downloads go through `SafeDownloader` with an explicit host allow-list.
2. Downloaded files enter the content library and are recorded with a `ProviderFileRef(provider, gameDomain, …)`. `InstallService` already refuses a file made for another game.
3. Register it in a new `Composition/<Name>Services.cs`, call that from `CompositionRoot.Build`, and test it with mocked HTTP only.

## Where to look next

| Topic | File |
|---|---|
| Phase evidence and known risks | [PROGRESS.md](history/PROGRESS.md) |
| Release process and gates | [RELEASE.md](RELEASE.md), [RELEASE_AUDIT.md](history/RELEASE_AUDIT.md) |
| Game support status | [GAME_COMPATIBILITY.md](GAME_COMPATIBILITY.md) |
| Test strategy | [TEST_PLAN.md](TEST_PLAN.md) |
