using ObsidianMM.Core.Games;
using ObsidianMM.Games.Profiles;

namespace ObsidianMM.Games;

/// <summary>
/// The registry of bundled, reviewed game profiles. Each game lives in its own class under <c>Profiles/</c>.
/// To add a game: create <c>Profiles/&lt;Game&gt;Profile.cs</c>, list it in <see cref="All"/> and add its fixture tests
/// (see docs/ARCHITECTURE.md, "Adding a game"). <c>GameProfilesTests</c> checks every listed profile against the shared
/// rules, so a new game cannot overlap an existing one. A profile only enables detection and dry runs; changing a game
/// folder still needs the per-installation verification check.
/// </summary>
public static class GameProfiles
{
    /// <summary>Every bundled game, in the order they are shown and scanned.</summary>
    public static IReadOnlyList<GameProfile> All { get; } = [BlackMythWukongProfile.Profile, StellarBladeProfile.Profile];

    public static GameProfile BlackMythWukong => BlackMythWukongProfile.Profile;

    public static GameProfile StellarBlade => StellarBladeProfile.Profile;

    public static FrameworkProfile Ue4ssForWukong => BlackMythWukongProfile.Ue4ss;

    public static FrameworkProfile CSharpLoaderForWukong => BlackMythWukongProfile.CSharpLoader;

    public static GameProfile? FindByNexusDomain(string domain) =>
        All.FirstOrDefault(p => string.Equals(p.NexusDomain, domain, StringComparison.OrdinalIgnoreCase));

    public static GameProfile? Find(string adapterId) =>
        All.FirstOrDefault(p => string.Equals(p.AdapterId, adapterId, StringComparison.Ordinal));
}
