namespace ObsidianMM.Core.Appearance;

/// <summary>
/// The appearance themes (docs/DESIGN_SYSTEM.md). IDs are stable and persisted.
/// Theme names describe colours only; they do not imply that any game is supported.
/// </summary>
public static class ThemeCatalog
{
    public const string DefaultId = "cyan";

    public static IReadOnlyList<ThemePalette> All { get; } =
    [
        Create("cyan", "Obsidian Cyan", "Default. Dark glass with electric cyan.", "#0B1117", "#141C24", "#1CE8EA", "#EAF7F7"),
        Create("neon", "Neon Protocol", "Smoked black with electric yellow and ice cyan.", "#080B10", "#17212B", "#FCEE09", "#00E5FF"),
        Create("crimson", "Crimson Shadow", "Black, crimson and ash white.", "#080808", "#1C1C1C", "#D62839", "#E5E5E5"),
        Create("phantom", "Phantom Blood", "Midnight black and blood red.", "#080608", "#1A1014", "#FF2438", "#870D20"),
        Create("imperial", "Imperial Gold", "Obsidian black and metallic gold.", "#0B0906", "#211C13", "#D4AF37", "#FFE4A0"),
        Create("titanium", "Titanium Platinum", "Graphite black and platinum silver.", "#090C10", "#181D24", "#BFC7D2", "#F1F3F5"),
        Create("celestial", "Celestial Dynasty", "Black stone, antique gold and imperial red.", "#0C0907", "#211A14", "#C6A15B", "#B91C1C"),
        Create("obsidian-pro", "Obsidian Pro", "Dark glass with cyan selection and gold primary actions.", "#0B1117", "#141C24", "#1CE8EA", "#F5B82E")
            with { PrimaryActionOverride = ColorRgb.Parse("#F5B82E") },
        // ObsidianMM V2 Violet Unified design kit (06_Design_Tokens/tokens.json): solid violet primary actions with dark text.
        Create("violet", "Violet Unified", "Deep indigo with soft violet accents and violet primary actions.", "#0C0D15", "#171925", "#B9A1FF", "#9370F5")
            with { PrimaryActionOverride = ColorRgb.Parse("#9370F5") },
    ];

    public static ThemePalette Default => Find(DefaultId)!;

    public static ThemePalette? Find(string? id) =>
        id is null ? null : All.FirstOrDefault(t => string.Equals(t.Id, id, StringComparison.OrdinalIgnoreCase));

    private static ThemePalette Create(string id, string name, string description, string canvas, string panel, string accent, string secondary) =>
        new(id, name, description, ColorRgb.Parse(canvas), ColorRgb.Parse(panel), ColorRgb.Parse(accent), ColorRgb.Parse(secondary));
}
