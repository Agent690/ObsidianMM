namespace ObsidianMM.Core.Appearance;

/// <summary>
/// User appearance preferences. Purely cosmetic: no security setting may live here (DESIGN_SYSTEM.md).
/// </summary>
public sealed record AppearanceSettings(string ThemeId, int GlowIntensity, bool ReducedEffects)
{
    public const int MinGlow = 0;
    public const int MaxGlow = 100;
    public const int DefaultGlow = 40;

    public static AppearanceSettings Default { get; } = new(ThemeCatalog.DefaultId, DefaultGlow, false);

    /// <summary>Replaces unknown themes with the default and clamps glow, so bad or old settings files can never break startup.</summary>
    public AppearanceSettings Normalize() => this with
    {
        ThemeId = ThemeCatalog.Find(ThemeId)?.Id ?? ThemeCatalog.DefaultId,
        GlowIntensity = Math.Clamp(GlowIntensity, MinGlow, MaxGlow),
    };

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
