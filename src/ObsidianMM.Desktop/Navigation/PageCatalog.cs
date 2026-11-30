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
            "No game selected",
            "Game detection is not available yet, so there is nothing to summarise. Nothing on your PC has been scanned or changed.",
            5),
        new(PageKey.Games, "Games", "\uE7FC",
            "Detected and manually added games.",
            "No games detected",
            "Steam, Epic and manual game paths are added in a later phase. ObsidianMM has not looked for games on this PC.",
            5),
        new(PageKey.MyMods, "My Mods", "\uEA37",
            "Install, enable, disable and uninstall mods.",
            "No mods installed",
            "Mod installation is not available yet. ObsidianMM has not installed, moved or deleted any files.",
            10),
        new(PageKey.NexusMods, "Nexus Mods", "\uE774",
            "Browse and download from Nexus Mods with your own account.",
            "Not connected",
            "Nexus Mods integration is planned. No network requests are made and no account is linked.",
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
