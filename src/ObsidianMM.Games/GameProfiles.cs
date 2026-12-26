using ObsidianMM.Core.Games;
using ObsidianMM.Games.Profiles;

namespace ObsidianMM.Games;

/// <summary>
/// The registry of bundled, reviewed game profiles. Each game lives in its own class under <c>Profiles/</c>.
/// To add a game: create <c>Profiles/&lt;Game&gt;Profile.cs</c>, list its descriptor in <see cref="Adapters"/> and add its
/// fixture tests (see docs/ARCHITECTURE.md, "Adding a game"). <see cref="All"/> is derived from the same descriptors.
/// <c>GameProfilesTests</c> checks every listed profile against the shared rules, so a new game cannot overlap an existing
/// one. A profile only enables detection and dry runs; changing a game folder still needs the per-installation
/// verification check.
/// </summary>
public static class GameProfiles
{
    // Declared before All: static initializers run in textual order.

    /// <summary>The registered descriptor of every bundled game, in the order they are shown and scanned.</summary>
    public static IReadOnlyList<BundledGameAdapter> Adapters { get; } = Array.AsReadOnly<BundledGameAdapter>(
    [
        new BundledGameAdapter(
            BlackMythWukongProfile.Profile,
            BundledGameAdapter.CurrentSchemaVersion,
            GameClassifierKind.UnrealPackage,
            GameAdapterCapabilities.Pak | GameAdapterCapabilities.IoStore | GameAdapterCapabilities.Frameworks | GameAdapterCapabilities.SaveSnapshots),
        new BundledGameAdapter(
            StellarBladeProfile.Profile,
            BundledGameAdapter.CurrentSchemaVersion,
            GameClassifierKind.UnrealPackage,
            GameAdapterCapabilities.Pak | GameAdapterCapabilities.IoStore | GameAdapterCapabilities.SaveSnapshots),
    ]);

    /// <summary>Every bundled game, in the order they are shown and scanned.</summary>
    public static IReadOnlyList<GameProfile> All { get; } = [.. Adapters.Select(a => a.Profile)];

    public static GameProfile BlackMythWukong => BlackMythWukongProfile.Profile;

    public static GameProfile StellarBlade => StellarBladeProfile.Profile;

    public static FrameworkProfile Ue4ssForWukong => BlackMythWukongProfile.Ue4ss;

    public static FrameworkProfile CSharpLoaderForWukong => BlackMythWukongProfile.CSharpLoader;

    public static GameProfile? FindByNexusDomain(string domain) =>
        All.FirstOrDefault(p => string.Equals(p.NexusDomain, domain, StringComparison.OrdinalIgnoreCase));

    public static GameProfile? Find(string adapterId) =>
        All.FirstOrDefault(p => string.Equals(p.AdapterId, adapterId, StringComparison.Ordinal));

    /// <summary>The registered descriptor for an adapter ID (exact, case-sensitive match), or null.</summary>
    public static BundledGameAdapter? FindAdapter(string adapterId) =>
        Adapters.FirstOrDefault(a => string.Equals(a.Profile.AdapterId, adapterId, StringComparison.Ordinal));
}
