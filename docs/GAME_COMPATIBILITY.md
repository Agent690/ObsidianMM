# Game compatibility

The owner reported a working Black Myth: Wukong mod on Steam build `21393610` on 2026-12-10. Diagnostics record the per-PC verification check and mod operations. See the [test matrix](stabilization/TEST_MATRIX.md#s10-wukong-gameplay-and-consumer-windows) for the evidence and remaining checks. Stellar Blade has fixture coverage. Each real installation still needs the per-PC verification check for its current build. [Wukong smoke test](guides/SMOKE_TEST_WUKONG.md)

## Rules for every adapter

- **Adapters are compiled in and reviewed.** Each is a `GameProfile` in `src/ObsidianMM.Games/Profiles/`, listed in
  `GameProfiles.Adapters` with schema version, explicit classifier kind, and descriptive capability flags; `GameProfiles.All` derives from this registry and is checked by `GameProfilesTests`. The registry currently contains only Black Myth: Wukong and Stellar Blade. Unknown or altered profiles are refused by the bundled classifier; capability flags never authorize file writes. How to add one: [ARCHITECTURE.md](ARCHITECTURE.md), "Adding a game".
- **Each adapter records:** store and build, executable, roots, package types, framework versions, protected paths,
  launch and ordering capabilities, fixture and owner-approved smoke evidence.
- **Compatibility states** are tested, incompatible, review required or unknown, each with its evidence source and date.
  They are invalidated when the game, mod or framework changes.
- **What adapters do not claim:** themes do not imply support. There is no universal Unreal Engine support, no
  universal Nexus Mods compatibility and no anti-cheat bypass. Frameworks and IoStore are supported only after
  dedicated verification.

### The verification check (Phase 11)

Each installation must pass an owner-approved check before mods can be installed into the real game folder. It runs on
the owner's PC and:

- backs up `~mods`;
- writes and then removes one `.txt` probe file through the deployment pipeline;
- proves that every other file in `~mods` is byte-for-byte unchanged.

The result is recorded per installation and bound to the build ID plus the size and timestamp of the game executable,
so a game update voids it. Whether the game actually loads a PAK from `~mods` is recorded separately, only when the
owner confirms it. Frameworks additionally need the framework folder check (Phase 15).

### What every adapter protects

Shared by both adapters (`Core/Games/Frameworks.cs` `DeployRoots`, `Core/Archives/FileTypePolicy.cs`,
`DeploymentCoordinator`):

- **Deployment folders only:** the mods folder; for frameworks, the folder next to the game executable (the proxy
  DLL and the framework folder only), and the framework's own mods folder. Anything else is refused.
- **Files ObsidianMM didn't create are never overwritten or deleted.** A managed file changed outside the app (drift)
  is not touched until reviewed.
- **Blocked file types:** executables and installers (`.exe`, `.msi`, `.scr`, …) are never deployed; native code and
  scripts (`.dll`, `.asi`, `.lua`) only inside an exact, reviewed framework layout.
- **The game must be closed:** every change is refused while one of the adapter's processes is running.

## Black Myth: Wukong

| Field | Value |
|---|---|
| Adapter id | `black-myth-wukong` (`Profiles/BlackMythWukongProfile.cs`) |
| Platforms | Steam (app 2358720), Epic (matched by display name "Black Myth: Wukong" only; the Epic app id is not verified), or a folder the user chooses |
| Detection | Required: `b1\Binaries\Win64\b1-Win64-Shipping.exe` and the folder `b1\Content\Paks`. Running processes: `b1-Win64-Shipping`, `b1` |
| Mods folder | `b1\Content\Paks\~mods` |
| Mod formats | `.pak` (with `.sig`) and complete IoStore sets (`.pak` + `.utoc` + `.ucas`); options when an archive has several folders; readme and images ignored |
| Frameworks | **UE4SS** (current layout: `b1\Binaries\Win64\dwmapi.dll` + `b1\Binaries\Win64\ue4ss\`, mods in `ue4ss\Mods`; the older layout with `UE4SS.dll` next to the executable is refused). **CSharpLoader** (`b1\Binaries\Win64\version.dll` + `b1\Binaries\Win64\CSharpLoader\`, mods in `CSharpLoader\Mods`). Both need the framework folder check and the owner's consent each time; "It works in game" is recorded per build |
| Refused | Native code and scripts outside those layouts, `LogicMods`, unknown layouts |
| Saves | `{GameRoot}\b1\Saved\SaveGames` (most guides) and `%LOCALAPPDATA%\b1\Saved\SaveGames` (some reports); both are backed up when they exist |
| Nexus domain | `blackmythwukong` |
| Fixture evidence | `WukongWorkflowTests`, `FrameworkTests`, `DetectionTests`, and the CI screenshots of the Games, My Mods and Frameworks pages |
| Real-game evidence | Owner diagnostics show installations, profile changes, undo and save backups. Mod loading in game is pending. |
| Owner's per-PC verification | Steam build `21393610` passed the installation check. |
| Known issues | MISS-001 remains open until the full smoke test is recorded. |

## Stellar Blade (Phase 18)

| Field | Value |
|---|---|
| Adapter id | `stellar-blade` (`Profiles/StellarBladeProfile.cs`) |
| Platforms | Steam (app 3489700), Epic (matched by display name "Stellar Blade" or "Stellar Blade™" only), or a folder the user chooses |
| Detection | Required: `SB\Binaries\Win64\SB-Win64-Shipping.exe` and the folder `SB\Content\Paks`. Running processes: `SB-Win64-Shipping`, `SB` |
| Mods folder | `SB\Content\Paks\~mods` |
| Mod formats | PAK and complete IoStore sets, the same rules as Wukong |
| Frameworks | **None offered.** The UE4SS build for this game is a community fork that has not been reviewed |
| Refused | Script, Blueprint (`LogicMods`) and native mods |
| Saves | `%LOCALAPPDATA%\SB\Saved\SaveGames` (most guides) and `%LOCALAPPDATA%\StellarBlade\Saved\SaveGames` (a few); both are backed up when they exist. Steam Cloud keeps its own copy |
| Nexus domain | `stellarblade`. A Nexus file downloaded for one game is refused for any other game |
| Fixture evidence | `StellarBladeTests`, `DetectionTests`, and the CI screenshots `stellar-blade-*` |
| Real-game evidence | **none** ([guides/SMOKE_TEST_STELLAR_BLADE.md](guides/SMOKE_TEST_STELLAR_BLADE.md), optional) |
| Last verified build | **none** |
| Known issues | MISS-001; MISS-007 (mods that need UE4SS, and `LogicMods`, are refused) |

Sources for these values (public, not a recorded build): SteamDB (app id), Nexus Mods install notes
(`SB\Content\Paks\~mods`, executable name), save-location guides. The verification check has no framework step for
this game.

## Candidates (not supported)

None of these has an adapter. Each would need its own reviewed profile, fixture tests and an owner smoke test.

| Priority | Games |
|---|---|
| P1 | WUCHANG, Phantom Blade Zero, Stellar Blade (now bundled, above) |
| P2 | Cyberpunk 2077, Ghost of Tsushima, Elden Ring, Resident Evil (RE Engine) |

**Proposal, not implemented: a Universal Game Adapter System**, meaning adapters described in data files instead of
compiled code. It is not planned in S00–S11. Any such format would still need the same review, the same protected
folders and the same verification check, and it would be untrusted input under the [threat model](THREAT_MODEL.md), which allows only bundled, reviewed
adapter schemas and no arbitrary plugins.

## History

- **Phase 05:** Wukong detection profile; detection only, `IsVerified = false`.
- **Phase 11:** the verification check above; Wukong stays unverified until the owner's check.
- **Phase 15:** UE4SS and CSharpLoader for Wukong, fixture-tested only.
- **Phase 18:** Stellar Blade as the second adapter, fixture-tested only.
