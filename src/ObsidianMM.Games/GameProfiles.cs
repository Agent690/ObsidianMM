using ObsidianMM.Core.Games;

namespace ObsidianMM.Games;

/// <summary>
/// Bundled, reviewed game profiles. Adding a game here only enables detection; deployment needs a verified adapter.
/// </summary>
public static class GameProfiles
{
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
    };

    public static IReadOnlyList<GameProfile> All { get; } = [BlackMythWukong];

    public static GameProfile? FindByNexusDomain(string domain) =>
        All.FirstOrDefault(p => string.Equals(p.NexusDomain, domain, StringComparison.OrdinalIgnoreCase));

    public static GameProfile? Find(string adapterId) =>
        All.FirstOrDefault(p => string.Equals(p.AdapterId, adapterId, StringComparison.Ordinal));
}
