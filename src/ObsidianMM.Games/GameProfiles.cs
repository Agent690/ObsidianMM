using ObsidianMM.Core.Diagnostics;
using ObsidianMM.Core.Games;

namespace ObsidianMM.Games;

/// <summary>
/// Bundled, reviewed game profiles. Adding a game here only enables detection; deployment needs a verified adapter.
/// </summary>
public static class GameProfiles
{
    /// <summary>
    /// RE-UE4SS in its current layout: only the proxy <c>dwmapi.dll</c> next to the game executable, everything else in a
    /// <c>ue4ss</c> folder (github.com/UE4SS-RE/RE-UE4SS, docs.ue4ss.com). The older layout with UE4SS.dll and Mods in the
    /// executable folder is not supported. Not verified on a recorded Wukong build.
    /// </summary>
    public static FrameworkProfile Ue4ssForWukong { get; } = new(
        Id: "ue4ss",
        DisplayName: "UE4SS",
        InstallRelativePath: @"b1\Binaries\Win64",
        ProxyFileName: "dwmapi.dll",
        FolderName: "ue4ss",
        SignatureFile: "UE4SS.dll",
        ModsFolder: "Mods")
    {
        Homepage = "https://github.com/UE4SS-RE/RE-UE4SS",
        Loads = "Lua and C++ script mods (ue4ss\\Mods)",
    };

    /// <summary>
    /// B1CSharpLoader: the proxy <c>version.dll</c> next to the game executable and a <c>CSharpLoader</c> folder; C# mods go
    /// in <c>CSharpLoader\Mods\&lt;name&gt;</c> (github.com/czastack/B1CSharpLoader). Not verified on a recorded Wukong build.
    /// </summary>
    public static FrameworkProfile CSharpLoaderForWukong { get; } = new(
        Id: "csharploader",
        DisplayName: "CSharpLoader",
        InstallRelativePath: @"b1\Binaries\Win64",
        ProxyFileName: "version.dll",
        FolderName: "CSharpLoader",
        SignatureFile: "CSharpManager.bin",
        ModsFolder: "Mods")
    {
        Homepage = "https://github.com/czastack/B1CSharpLoader",
        Loads = "C# mods (CSharpLoader\\Mods)",
    };

    /// <summary>
    /// Black Myth: Wukong reference profile. Steam app 2358720; executable and mods folder taken from public
    /// crash reports and mod guides. Not yet verified against a recorded game build, so <c>IsVerified</c> is false.
    /// Epic matching uses the display name only, because the Epic app identifier has not been verified.
    /// </summary>
    public static GameProfile BlackMythWukong { get; } = new(
        AdapterId: "black-myth-wukong",
        DisplayName: "Black Myth: Wukong",
        SteamAppId: 2358720,
        EpicDisplayNames: ["Black Myth: Wukong"],
        RequiredFiles: [@"b1\Binaries\Win64\b1-Win64-Shipping.exe"],
        RequiredDirectories: [@"b1\Content\Paks"],
        ModsRelativePath: @"b1\Content\Paks\~mods",
        IsVerified: false)
    {
        ProcessNames = ["b1-Win64-Shipping", "b1"],
        NexusDomain = "blackmythwukong",
        Frameworks = [Ue4ssForWukong, CSharpLoaderForWukong],

        // Most guides put saves in the install folder (b1\Saved\SaveGames\<Steam ID>); some report the same layout under
        // %LOCALAPPDATA%\b1. Both are backed up when they exist. Not verified on a recorded build.
        SaveRoots =
        [
            new SaveRootTemplate("game", @"{GameRoot}\b1\Saved\SaveGames", "Game folder (b1\\Saved\\SaveGames)"),
            new SaveRootTemplate("appdata", @"{LocalAppData}\b1\Saved\SaveGames", "Local AppData (b1\\Saved\\SaveGames)"),
        ],
    };

    public static IReadOnlyList<GameProfile> All { get; } = [BlackMythWukong];

    public static GameProfile? FindByNexusDomain(string domain) =>
        All.FirstOrDefault(p => string.Equals(p.NexusDomain, domain, StringComparison.OrdinalIgnoreCase));

    public static GameProfile? Find(string adapterId) =>
        All.FirstOrDefault(p => string.Equals(p.AdapterId, adapterId, StringComparison.Ordinal));
}
