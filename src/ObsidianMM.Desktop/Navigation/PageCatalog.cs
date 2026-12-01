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
            "Download queue, progress, retries and watched download folders.",
            "No downloads",
            "Downloads start only from a Nexus Mods link you click or paste.",
            13),
        new(PageKey.Frameworks, "Frameworks", "\uE943",
            "UE4SS and CSharpLoader where the game's layout is known, with separate consent and undo.",
            "No frameworks available",
            "Frameworks run code inside the game, so they are only offered for games whose framework layout is known, after the framework folder check.",
            15),
        new(PageKey.Profiles, "Profiles", "\uE77B",
            "Mod setups per game, test profiles, Last Known Good, mod relationships and profile export/import.",
            "No profiles",
            "Choose a game first. Each game starts with one profile, \"Default\".",
            16),
        new(PageKey.Backups, "Backups", "\uE81C",
            "Verified save snapshots, pins and restore.",
            "No backups",
            "Choose a game first. Save snapshots are offered for games whose save locations are known.",
            17),
        new(PageKey.Diagnostics, "Diagnostics", "\uE95E",
            "Mod Doctor, pre-launch checks, storage and redacted logs.",
            "Nothing to diagnose",
            "Choose a game first. Diagnostics only read; they change nothing until you act on a finding.",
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
