namespace ObsidianMM.Desktop.Navigation;

/// <summary>
/// Stable identifiers for the ten main pages (docs/DESIGN_SYSTEM.md, Navigation).
/// No additional main pages are allowed by the V3.3 scope.
/// </summary>
public enum PageKey
{
    Overview,
    Games,
    MyMods,
    NexusMods,
    Downloads,
    Frameworks,
    Profiles,
    Backups,
    Diagnostics,
    Settings,
}

/// <summary>
/// Static description of a page, including the honest empty state shown until its phase is delivered.
/// </summary>
/// <param name="Glyph">Segoe Fluent Icons / Segoe MDL2 Assets code point.</param>
/// <param name="PlannedPhase">Roadmap phase (docs/CODEX_PHASES.md) that makes the page functional.</param>
public sealed record PageDefinition(
    PageKey Key,
    string Title,
    string Glyph,
    string Summary,
    string EmptyTitle,
    string EmptyMessage,
    int PlannedPhase);

public static class PageCatalog
{
    public static IReadOnlyList<PageDefinition> All { get; } =
    [
        new(PageKey.Overview, "Overview", "\uE80F",
            "Game summary, launch and quick actions.",
            "Nothing to summarise yet",
            "Add your game on the Games page. The overview fills in once mod installation exists. Nothing on your PC has been changed.",
            11),
        new(PageKey.Games, "Games", "\uE7FC",
            "Find your games through Steam and Epic, or add a folder yourself.",
            "No games added",
            "Scan for games or add a game folder. Scanning only reads launcher files.",
            5),
        new(PageKey.MyMods, "My Mods", "\uEA37",
            "Check a mod archive, preview exactly what installing it would change, and approve it.",
            "No mods installed",
            "Nothing is installed without a preview you can see. Games whose support is not verified yet get a dry run only.",
            10),
        new(PageKey.NexusMods, "Nexus Mods", "\uE774",
            "Connect your own Nexus Mods account and download with \"Mod Manager Download\" links.",
            "Not connected",
            "Nothing is sent to Nexus Mods until you connect with your own API key.",
            12),
        new(PageKey.Downloads, "Downloads", "\uE896",
            "Download queue, progress and retries.",
            "No downloads",
            "The download queue is added together with Nexus Mods support. Nothing is being downloaded.",
            13),
        new(PageKey.Frameworks, "Frameworks", "\uE943",
            "Supported mod frameworks such as UE4SS, after verification.",
            "No frameworks available",
            "Frameworks run code inside the game, so each one is added only after it is verified for a specific game build.",
            15),
        new(PageKey.Profiles, "Profiles", "\uE77B",
            "Separate mod setups per game.",
            "No profiles",
            "Profiles are added after mod installation works. There is currently one implicit, empty setup.",
            16),
        new(PageKey.Backups, "Backups", "\uE81C",
            "Save backups and restore points.",
            "No backups",
            "Save snapshots and the Mod Time Machine are planned. No backups have been made yet, so do keep your own.",
            17),
        new(PageKey.Diagnostics, "Diagnostics", "\uE95E",
            "Smart Mod Doctor, logs and recovery.",
            "Nothing to diagnose",
            "Diagnostics need installed games and mods. The integrity status of your files is unchecked, not verified.",
            17),
        new(PageKey.Settings, "Settings", "\uE713",
            "Appearance now. Security, storage and credentials are added with the features they control.",
            "Settings",
            "Appearance settings are available. Other settings are added with the features they control.",
            3),
    ];

    public static PageDefinition Get(PageKey key) =>
        All.FirstOrDefault(p => p.Key == key)
        ?? throw new ArgumentOutOfRangeException(nameof(key), key, "Unknown page.");
}
