namespace ObsidianMM.Core.Appearance;

/// <summary>Controls which appearance options and explanations are visible.</summary>
public enum AppearanceDetail
{
    Simple,
    Advanced,
    Expert,
}

/// <summary>
/// User appearance preferences. Purely cosmetic: no security setting may live here (DESIGN_SYSTEM.md).
/// </summary>
public sealed record AppearanceSettings(string ThemeId, int GlowIntensity, bool ReducedEffects,
    int UiScale = AppearanceSettings.DefaultUiScale, bool Compact = false, AppearanceDetail DisplayDetail = AppearanceDetail.Expert)
{
    /// <summary>Smallest size of the whole interface, in percent of the original design.</summary>
    public const int MinUiScale = 100;

    /// <summary>Largest size of the whole interface, in percent.</summary>
    public const int MaxUiScale = 150;

    /// <summary>Size used when nothing is saved: larger than the original design, so text is easy to read (D-023).</summary>
    public const int DefaultUiScale = 115;

    /// <summary>The size changes in steps of this many percent.</summary>
    public const int UiScaleStep = 5;

    public const int MinGlow = 0;
    public const int MaxGlow = 100;
    public const int DefaultGlow = 40;

    public static AppearanceSettings Default { get; } = new(ThemeCatalog.DefaultId, DefaultGlow, false);

    /// <summary>
    /// Replaces unknown themes with the default and clamps glow and size, so bad or old settings files can never
    /// break startup.
    /// </summary>
    public AppearanceSettings Normalize() => this with
    {
        ThemeId = ThemeCatalog.Find(ThemeId)?.Id ?? ThemeCatalog.DefaultId,
        GlowIntensity = Math.Clamp(GlowIntensity, MinGlow, MaxGlow),
        UiScale = NormalizeUiScale(UiScale),
        DisplayDetail = Enum.IsDefined(DisplayDetail) ? DisplayDetail : Default.DisplayDetail,
    };

    /// <summary>Rounds to the nearest step and keeps the size between <see cref="MinUiScale"/> and <see cref="MaxUiScale"/>.</summary>
    public static int NormalizeUiScale(int percent)
    {
        var stepped = (int)Math.Round(percent / (double)UiScaleStep, MidpointRounding.AwayFromZero) * UiScaleStep;
        return Math.Clamp(stepped, MinUiScale, MaxUiScale);
    }

    /// <summary>True when effects (glow, translucency) should be drawn.</summary>
    public bool EffectsEnabled => !ReducedEffects && GlowIntensity > 0;
}

/// <summary>Port for loading and saving appearance preferences. Implemented in Infrastructure.</summary>
public interface IAppearanceSettingsStore
{
    /// <summary>Returns saved settings, or <see cref="AppearanceSettings.Default"/> if none exist or they cannot be read.</summary>
    AppearanceSettings Load();

    void Save(AppearanceSettings settings);
}
