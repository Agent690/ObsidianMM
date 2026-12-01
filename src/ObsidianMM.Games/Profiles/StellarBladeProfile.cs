using ObsidianMM.Core.Diagnostics;
using ObsidianMM.Core.Games;

namespace ObsidianMM.Games.Profiles;

/// <summary>Stellar Blade (SHIFT UP, Unreal Engine). Added in Phase 18 as the second adapter.</summary>
public static class StellarBladeProfile
{
    /// <summary>
    /// Stellar Blade (SHIFT UP, Unreal Engine). Steam app 3489700; also sold on the Epic Games Store. Project folder <c>SB</c>:
    /// executable <c>SB\Binaries\Win64\SB-Win64-Shipping.exe</c>, PAK mods in <c>SB\Content\Paks\~mods</c>, saves in
    /// <c>%LOCALAPPDATA%\SB\Saved\SaveGames\&lt;Steam ID&gt;</c>. Taken from SteamDB, Nexus Mods install notes and save guides;
    /// not verified on a recorded game build, so <c>IsVerified</c> is false and installs stay dry runs until the per-build check.
    /// No framework is offered: UE4SS for this game is a community fork that has not been reviewed, so script and
    /// Blueprint (LogicMods) mods are refused. Epic matching uses the display name only.
    /// </summary>
    public static GameProfile Profile { get; } = new(
        AdapterId: "stellar-blade",
        DisplayName: "Stellar Blade",
        SteamAppId: 3489700,
        EpicDisplayNames: ["Stellar Blade", "Stellar Blade\u2122"],
        RequiredFiles: [@"SB\Binaries\Win64\SB-Win64-Shipping.exe"],
        RequiredDirectories: [@"SB\Content\Paks"],
        ModsRelativePath: @"SB\Content\Paks\~mods",
        IsVerified: false)
    {
        ProcessNames = ["SB-Win64-Shipping", "SB"],
        NexusDomain = "stellarblade",
        Frameworks = [],

        // Most guides give %LOCALAPPDATA%\SB\Saved\SaveGames\<Steam ID>; a few say %LOCALAPPDATA%\StellarBlade\Saved\SaveGames.
        // Both are backed up when they exist. Steam Cloud keeps its own copy. Not verified on a recorded build.
        SaveRoots =
        [
            new SaveRootTemplate("appdata", @"{LocalAppData}\SB\Saved\SaveGames", "Local AppData (SB\\Saved\\SaveGames)"),
            new SaveRootTemplate("appdata-alt", @"{LocalAppData}\StellarBlade\Saved\SaveGames", "Local AppData (StellarBlade\\Saved\\SaveGames)"),
        ],
    };
}
