# Game compatibility
No game currently verified. P0 Black Myth: Wukong PAK first; candidate paths b1/Content/Paks/~mods and b1/Saved/SaveGames require verification per store/build. P1 candidates WUCHANG, Phantom Blade Zero, Stellar Blade; P2 Cyberpunk 2077, Ghost of Tsushima, Elden Ring, Resident Evil/RE Engine. Themes do not imply support. Each adapter records store/build, executable, roots, package types, framework versions, protected paths, launch and ordering capabilities, fixture and owner-approved smoke evidence. Compatibility states tested/incompatible/review required/unknown with evidence source and date; invalidate on game/mod/framework change. No universal UE support or anti-cheat bypass. Frameworks and IoStore only after dedicated verification.

Phase 05: detection profile for Black Myth: Wukong (Steam app 2358720; required b1\Binaries\Win64\b1-Win64-Shipping.exe and b1\Content\Paks). Detection only, `IsVerified = false`; no real install has been recorded yet.

Phase 11: the bundled Wukong profile stays `IsVerified = false`. Each installation must pass an owner-approved verification check before mods can be installed. The check runs on the owner's PC and:
- backs up `~mods`;
- writes and then removes one `.txt` probe file through the deployment pipeline;
- proves that every other file in `~mods` is byte-for-byte unchanged.

The result is recorded per installation and bound to the build ID plus the size and timestamp of the game executable, so a game update voids it. Whether the game actually loads a PAK from `~mods` is recorded separately, only when the owner confirms it. Status: fixture-tested only, with no real-game result yet. See [SMOKE_TEST_WUKONG.md](guides/SMOKE_TEST_WUKONG.md).

Phase 15: the Wukong profile lists two frameworks, both **not verified** on a recorded build:
- **UE4SS** in its current layout: `b1\Binaries\Win64\dwmapi.dll` plus `b1\Binaries\Win64\ue4ss\`, with mods in `ue4ss\Mods`. The older layout (UE4SS.dll and Mods next to the executable) is refused.
- **CSharpLoader**: `b1\Binaries\Win64\version.dll` plus `b1\Binaries\Win64\CSharpLoader\`, with mods in `CSharpLoader\Mods`.

They can be installed only after the verification check has also covered the framework folder, and only with the owner's consent each time. Whether they work on the owner's build is recorded per build with "It works in game". Status: fixture-tested only.

Phase 18: the second adapter, **Stellar Blade** (SHIFT UP, Unreal Engine), bundled as `stellar-blade` with `IsVerified = false`:
- Steam app 3489700; Epic matched by display name ("Stellar Blade", "Stellar Blade™") only.
- Required: `SB\Binaries\Win64\SB-Win64-Shipping.exe` and `SB\Content\Paks`. Processes `SB-Win64-Shipping` and `SB`.
- Mods: PAK and complete IoStore sets into `SB\Content\Paks\~mods`, the same rules as Wukong.
- Not supported: script, Blueprint (`LogicMods`) and native mods. No framework is offered; the UE4SS build for this game is a community fork that has not been reviewed.
- Saves: `%LOCALAPPDATA%\SB\Saved\SaveGames` (most guides) and `%LOCALAPPDATA%\StellarBlade\Saved\SaveGames` (a few). Both are backed up when they exist. Steam Cloud keeps its own copy.
- Nexus domain `stellarblade`. A Nexus file downloaded for one game is refused for any other game.
- Sources (public, not a recorded build): SteamDB (app id), Nexus Mods install notes (`SB\Content\Paks\~mods`, executable name), save-location guides.

The same per-installation verification check applies; it has no framework step for this game. Status: fixture-tested only. See [SMOKE_TEST_STELLAR_BLADE.md](guides/SMOKE_TEST_STELLAR_BLADE.md).
