# Architecture

How ObsidianMM is put together, and the step-by-step way to extend it. Read this before adding a game, a page, a setting, a table or a provider. The safety rules behind it are in [DEVELOPMENT_BLUEPRINT.md](DEVELOPMENT_BLUEPRINT.md) and [THREAT_MODEL.md](THREAT_MODEL.md).

## Projects and layering

```
            ┌───────────────────────── ObsidianMM.Desktop (WPF, composition root) ─────────────────────────┐
            │  Views · ViewModels · Composition · Platform · Themes · Navigation · Harness                    │
            └───────┬───────────────┬────────────────┬───────────────┬────────────────┬───────────────────────┘
                    │               │                │               │                │
        ObsidianMM.Deployment  ObsidianMM.Games  ObsidianMM.Providers  ObsidianMM.Infrastructure  ObsidianMM.Application
        (writes game folders)  (game rules)      (Nexus Mods, HTTP)     (SQLite, files, DPAPI)      (startup checks, pure queries)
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
| **Application** | Startup self-check and pure application workflow queries, including archive classification selection. | Core |
| **Desktop** | WPF views and view models, and the only place where implementations are wired to interfaces (`Composition/`). | everything |

`ArchitectureTests` enforces these rules on every build. It checks project references, keeps WPF out of everything but Desktop, keeps packages out of Core and requires central version pinning.

**The UI never writes a game file.** View models call Deployment services. Those plan a change, show it, and run it through `DeploymentCoordinator`, which holds the lock, writes the journal, takes backups and checks ownership. Every write, delete or repair in a game folder runs inside `SafeFiles.HoldFolders`, which keeps the folders on the way open so none can be swapped for a junction; new writing code must do the same. A bulk run must still match its preview (`ModLifecycleService.PreviewDifference`, DECISIONS D-014).

## A01: archive classification query

`ObsidianMM.Application/Mods/ArchiveClassificationQuery.cs` receives the Core `IPackageClassifier` port and an ordered snapshot of game profiles from Desktop composition. A known ordinal adapter ID selects exactly one profile; absent or unmatched IDs classify the catalog in order and show the first Ready/NeedsChoice result (or the first result if none fit). Desktop owns presentation and calls the query once per classification. The query performs no I/O and does not reinterpret classifier results. Existing archive staging, safety checks, target and conflict presentation, cancellation, preview and deployment ownership stay unchanged. The bundled registry preserves profile order for this fallback.

## Adapter and compatibility rules

**A02a.** [GameProfiles.Adapters](../src/ObsidianMM.Games/GameProfiles.cs) lists Black Myth: Wukong and Stellar Blade. Each [descriptor](../src/ObsidianMM.Games/BundledGameAdapter.cs) identifies a profile, schema version, classifier and capabilities. The capability flags describe support. Deployment and save restore still require their own checks for the selected installation.

**A03a.** [CompatibilityEvidence.Classify](../src/ObsidianMM.Core/Updates/CompatibilityEvidence.cs) reads the latest note for one mod version and installation. When reviewing a report, check the current game fingerprint first.

| Condition | Standing |
|---|---|
| Current build is blank or unknown | `BuildNotKnown` |
| Known build, no note | `None` |
| Current, valid owner note | `Confirmed` for tested, `Broken` for incompatible, otherwise `Review` |
| Current, valid note from another source | `Review` |
| Invalidated or mismatched note | `Earlier` only for an owner-tested note with a known recorded build, otherwise `None` |

For example, an owner reports success on build A and later reports a problem on build B. Returning to A does not revive the first report. The latest note concerns B, so the result on A is `None`. A confirmation describes the owner's report and cannot prove that a mod loaded.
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

## Diagrams

Each diagram is drawn from the source files named under it and shows what is **implemented**. Proposed work is
labelled as such. GitHub renders the Mermaid blocks; the text around them says the same in words.

### 1. System overview

```mermaid
flowchart LR
    user([User]) --> ui["Desktop: WPF views and view models"]
    ui --> dep["Deployment: install, lifecycle, verification, profiles"]
    ui --> games["Games: profiles, detection, classification"]
    ui --> prov["Providers: Nexus Mods client, download queue"]
    dep --> coord["DeploymentCoordinator: the only writer of mod files"]
    coord --> gamefolder[("Game folder")]
    dep --> saves["SaveBackupService: save restore only"]
    saves --> savefolder[("Save folders")]
    dep --> infra["Infrastructure: SQLite, library, DPAPI, private folders"]
    prov --> nexus(("nexusmods.com, HTTPS, opt-in"))
    infra --> data[("%LOCALAPPDATA%\ObsidianMM")]
```

Sources: the projects in `src/`; the two writers are the rule in [CLAUDE.md](../CLAUDE.md) and `ArchitectureTests`.

### 2. Project references

```mermaid
flowchart TD
    Desktop --> Application
    Desktop --> Infrastructure
    Desktop --> Deployment
    Desktop --> Games
    Desktop --> Providers
    Desktop --> Core
    Infrastructure --> Application
    Infrastructure --> Core
    Application --> Core
    Deployment --> Core
    Games --> Core
    Providers --> Core
```

Sources: the `ProjectReference` items in each `src/*/*.csproj`. `ArchitectureTests` fails the build if this changes
without the rules in the table above.

### 3. Installing a mod

```mermaid
flowchart TD
    a["Archive chosen, or a finished download"] --> b["Import into the immutable library (SHA-256)"]
    b --> c["Stage from the library copy: limits, path rules, Defender scan"]
    c --> d["Classify for the game profile"]
    d --> e["Pick options, scan for conflicts"]
    e --> f{"Policy decision: mode, security profile, verification"}
    f -- blocked --> x["Dry run only: the reasons are shown"]
    f -- allowed --> g["Exact plan and preview"]
    g --> h{"User approves, or a Smart Auto rule matches"}
    h -- no --> y["Nothing changes"]
    h -- yes --> i["Re-check the approval"]
    i --> j["DeploymentCoordinator.Execute"]
    j --> k["Record the mod, version and files"]
```

Sources: `InstallService` (`PrepareAsync`, `Preview`, `Install`), `ArchiveStager`, `UnrealPackageClassifier`,
`ConflictScanner`, `InstallPolicy`. Every step before `Execute` is read-only for the game folder.

### 4. One deployment transaction

```mermaid
sequenceDiagram
    participant S as Service (install, lifecycle)
    participant C as DeploymentCoordinator
    participant J as Journal file
    participant G as Game folder
    participant D as Database
    S->>C: Execute(plan)
    C->>C: lock the installation, refuse if the game runs or recovery is blocked, re-check the plan
    C->>D: BeginTransaction (Running)
    C->>J: Begin record (flushed)
    loop each step
        C->>G: back up the old file first, if the step removes or replaces one
        C->>J: intent (flushed)
        C->>G: write a temp file, rename it into place, verify
    end
    C->>D: Commit owners (Committed)
    C->>J: Commit record, then complete
    Note over C,G: Any failure: undo newest first. If the disk no longer matches, the state is RecoveryBlocked
```

Sources: `DeploymentCoordinator.Execute` and `RunStep`, `DeploymentJournal`, `TransactionState` (Running,
Committed, RolledBack, RecoveryBlocked). Folders on the way are held open while writing (`SafeFiles.HoldFolders`).

### 5. Recovery at startup

```mermaid
flowchart TD
    s["App starts"] --> m["Storage: integrity check, migrations; a damaged database is restored from its backup"]
    m --> st["Remove leftover staging folders this app created"]
    st --> r["DeploymentCoordinator.Recover"]
    r --> q{"For each unfinished transaction"}
    q -- "database says Committed" --> f["Finish: write the journal commit"]
    q -- "journal readable and disk matches" --> u["Undo, newest step first"]
    q -- "nothing journaled yet" --> n["Mark rolled back: nothing changed"]
    q -- "journal damaged or disk differs" --> b["RecoveryBlocked: no changes to this game until reviewed in Diagnostics"]
    f & u & n & b --> sv["Finish any interrupted save restore from its snapshot"]
    sv --> ui["Pages open; the status bar says what recovery did"]
```

Sources: `CompositionRoot.InitializeStorage` (order of the startup steps), `StorageBootstrapper`,
`DeploymentCoordinator.Recover`, `SaveBackupService.ResumeInterrupted`.

### 6. A Nexus Mods download

```mermaid
sequenceDiagram
    participant B as Browser
    participant A as ObsidianMM
    participant N as Nexus Mods API
    participant CDN as Download host
    B->>A: nxm:// link (handed to the running instance)
    A->>A: parse strictly, check the game, require the user's API key (DPAPI)
    A->>N: request download links (key in the header)
    N-->>A: signed link
    A->>A: queue the job (persisted, one at a time, never twice)
    A->>CDN: HTTPS GET to an allowlisted host, no credentials, Range + If-Range when resuming
    CDN-->>A: bytes, size enforced while streaming, 60 s read timeout
    A->>N: md5_search for the downloaded bytes
    alt Nexus lists this mod file
        N-->>A: match: verified
    else Nexus answers without it
        N-->>A: no match: the download is deleted, nothing is added
    else Nexus cannot be asked
        A->>A: kept, checked by size only, marked "not verified by Nexus Mods"
    end
    A->>A: import into the library, then the user checks it in My Mods
```

Sources: `NxmLink`, `NexusService`, `NexusApiClient` (`FindFilesByMd5Async`), `NexusDownloadQueue`,
`SafeDownloader`. Tested against simulated Nexus responses only.

### 7. Main database tables

```mermaid
erDiagram
    Games ||--o{ Installations : has
    Games ||--o{ Mods : has
    Installations ||--o{ Profiles : has
    Mods ||--o{ ModVersions : has
    Archives ||--o{ ModVersions : "stored as"
    ModVersions ||--o{ ModFiles : contains
    Profiles ||--o{ ProfileMods : lists
    ModVersions ||--o{ ProfileMods : "listed in"
    Installations ||--o{ FileOwners : tracks
    ModFiles ||--o{ FileOwners : owns
    Installations ||--o{ Transactions : records
    Transactions ||--o{ TransactionSteps : contains
    Backups ||--o{ TransactionSteps : preimage
    Archives ||--o{ DownloadJobs : "result of"
    ModVersions ||--o{ ProviderLinks : "linked to"
    Installations ||--o{ GameVerifications : "checked by"
    Installations ||--o{ SaveSnapshots : has
```

Sources: `Infrastructure/Database/Schema.cs`. About 30 tables in all; this shows the ones every install touches.
The rest (restore points, lifecycle history, automation rules, watched folders, compatibility evidence, task
jobs, settings) are in the same file.

### 8. Game adapters

```mermaid
flowchart LR
    gp["GameProfiles.All"] --> w["BlackMythWukongProfile"]
    gp --> sb["StellarBladeProfile"]
    w & sb --> prof["GameProfile: adapter id, Steam app, Epic names, required files, mods folder, processes, Nexus domain, frameworks, save roots, IsVerified"]
    steam["SteamDetector"] --> cand["GameCandidate"]
    epic["EpicDetector"] --> cand
    manual["Folder chosen by the user"] --> cand
    cand --> val["InstallValidator"]
    prof --> val
    val --> inst["Known installation"]
    inst --> ver["GameVerificationService: per-PC check, bound to the game build"]
    prof --> roots["DeployRoots: the only folders a deployment may write"]
```

Sources: `ObsidianMM.Games` (`GameProfiles`, `Profiles/*`, `Steam/`, `Epic/`, `InstallValidator`),
`Core/Games/GameDetection.cs`, `Core/Games/Frameworks.cs`, `Deployment/GameVerificationService.cs`. A
"Universal Game Adapter" (adapters loaded from files) is **not implemented**; adapters are compiled in and reviewed.

### 9. Release build

```mermaid
flowchart TD
    pr["Pull request into main, push to main, or run by hand"] --> ci["ci.yml"]
    ci --> bt["Windows build and test: locked restore, build, format, tests, self-check, screenshots"]
    ci --> dt["Developer tools: setup dry run, script lint, doc links"]
    ci --> rb["release-build.yml"]
    owner["Owner runs Draft release on main"] --> rd["release-draft.yml"] --> rb
    rb --> p1["Secret scan and vulnerability scan"]
    p1 --> p2["Self-contained build once; SBOM and notices; signed only with the owner's certificate"]
    p2 --> p3["Zip test, setup (Inno Setup 6.7.4, pinned), MSI (WiX 5.0.2)"]
    p3 --> p4["Install tests: setup and MSI install, repair, upgrade, conflicts, uninstall, data kept"]
    p4 --> p5["Release folder with SHA256SUMS.txt, uploaded as a workflow artifact"]
    rd --> draft["Draft pre-release: visible to collaborators; publishing is the owner's click"]
```

Sources: `.github/workflows/ci.yml`, `release-build.yml`, `release-draft.yml`; [RELEASE.md](RELEASE.md).

### 10. How the coding agents work (process, not code)

```mermaid
flowchart LR
    owner["Owner: 'start next step'"] --> agent["Claude Code (S00–S10, D-002)"]
    agent --> br["One phase per branch; one writer per branch"]
    br --> tf["Failing tests first, pushed alone: the before run"]
    tf --> fix["Fix: the after run"]
    fix --> docs["Evidence in stabilization/: HANDOVER, BUG_TRACKER, TEST_MATRIX"]
    docs --> prr["Pull request into main, CI green"]
    prr --> review["Owner reviews and merges"]
    review --> codex["Codex: S11 independent audit, when available"]
```

Sources: [AGENTS.md](../AGENTS.md), [CLAUDE.md](../CLAUDE.md), DECISIONS D-002;
[development/AGENT_WORKFLOW.md](development/AGENT_WORKFLOW.md) has the details and the handover template.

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
3. Add one reviewed descriptor in `GameProfiles.Adapters` with the supported schema version, exact classifier kind and evidence-backed descriptive capabilities. `GameProfiles.All` is derived from these descriptors; preserve profile identity and order.
4. `GameProfilesTests` now checks it automatically: unique ids, no overlap with other games, and paths inside its own project folder.
5. Add fixture tests modelled on `StellarBladeTests`: detection, validation, classification, the verification check and the full lifecycle on a temporary copy of the layout. Also add `docs/guides/SMOKE_TEST_<GAME>.md` for the owner.
6. If the game needs a different package classifier, implement and test it under `Games/Classification`, add an explicit classifier kind and route it in `BundledPackageClassifier`. Unknown IDs, altered profiles, unsupported schema versions and unknown classifier kinds fail closed; only the canonical registered profile (or an otherwise-identical verification-flag clone) may route. Capabilities describe existing support; they grant no permission to deploy. Do not stretch the Unreal rules to fit.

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
