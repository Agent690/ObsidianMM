using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Effects;
using ObsidianMM.Core.Appearance;

namespace ObsidianMM.Desktop.Themes;

/// <summary>Applies appearance settings to the running UI.</summary>
public interface IThemeApplier
{
    AppearanceSettings? Current { get; }

    void Apply(AppearanceSettings settings);
}

/// <summary>
/// Builds one ResourceDictionary per palette and swaps it in a single assignment, so every
/// DynamicResource updates together (DESIGN_SYSTEM.md: atomic palette replacement).
/// </summary>
public sealed class ThemeService : IThemeApplier
{
    private readonly ResourceDictionary _appResources;
    private ResourceDictionary? _active;

    public ThemeService()
        : this(System.Windows.Application.Current?.Resources
               ?? throw new InvalidOperationException("ThemeService requires a running WPF application."))
    {
    }

    public ThemeService(ResourceDictionary appResources)
    {
        ArgumentNullException.ThrowIfNull(appResources);
        _appResources = appResources;
    }

    public AppearanceSettings? Current { get; private set; }

    public void Apply(AppearanceSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var normalized = settings.Normalize();
        var palette = ThemeCatalog.Find(normalized.ThemeId) ?? ThemeCatalog.Default;

        var next = BuildDictionary(palette.Derive(), normalized);
        var merged = _appResources.MergedDictionaries;
        var index = _active is null ? -1 : merged.IndexOf(_active);

        if (index >= 0)
        {
            merged[index] = next;
        }
        else
        {
            // Palette goes first so shared control styles merged after it can reference its keys.
            merged.Insert(0, next);
        }

        _active = next;
        Current = normalized;
    }

    public static ResourceDictionary BuildDictionary(ThemeTokens tokens, AppearanceSettings settings)
    {
        ArgumentNullException.ThrowIfNull(tokens);
        ArgumentNullException.ThrowIfNull(settings);

        var dict = new ResourceDictionary();

        void Add(string name, ColorRgb color, double opacity = 1.0)
        {
            var c = Color.FromRgb(color.R, color.G, color.B);
            dict[name + "Color"] = c;
            var brush = new SolidColorBrush(c) { Opacity = opacity };
            brush.Freeze();
            dict[name + "Brush"] = brush;
        }

        Add("Canvas", tokens.Canvas);
        Add("Secondary", tokens.Secondary);
        Add("Panel", tokens.Panel);
        Add("Elevated", tokens.Elevated);
        Add("Accent", tokens.Accent);
        Add("AccentHover", tokens.AccentHover);
        Add("AccentText", tokens.AccentText);
        Add("Focus", tokens.Focus);
        Add("OnAccent", tokens.OnAccent);
        Add("SecondaryAccent", tokens.SecondaryAccent);
        Add("TextPrimary", tokens.TextPrimary);
        Add("TextSecondary", tokens.TextSecondary);
        Add("TextMuted", tokens.TextMuted);
        Add("Success", tokens.Success);
        Add("Warning", tokens.Warning);
        Add("Error", tokens.Error);

        // Reduced effects: opaque surfaces and no glow (also helps low-end GPUs and remote sessions).
        var glass = settings.ReducedEffects ? 1.0 : 0.8;
        dict["GlassBrush"] = Frozen(new SolidColorBrush(Color.FromRgb(tokens.Panel.R, tokens.Panel.G, tokens.Panel.B)) { Opacity = glass });
        dict["BorderSubtleBrush"] = Frozen(new SolidColorBrush(Color.FromRgb(tokens.Elevated.R, tokens.Elevated.G, tokens.Elevated.B)));
        dict["OverlayBrush"] = Frozen(new SolidColorBrush(Color.FromRgb(tokens.Canvas.R, tokens.Canvas.G, tokens.Canvas.B))
        {
            Opacity = settings.ReducedEffects ? 0.92 : 0.72,
        });

        dict["AccentGlowEffect"] = settings.EffectsEnabled ? CreateGlow(tokens.Accent, settings.GlowIntensity) : null;

        return dict;
    }

    private static DropShadowEffect CreateGlow(ColorRgb accent, int intensity)
    {
        var t = intensity / (double)AppearanceSettings.MaxGlow;
        var glow = new DropShadowEffect
        {
            Color = Color.FromRgb(accent.R, accent.G, accent.B),
            ShadowDepth = 0,
            BlurRadius = 4 + (16 * t),
            Opacity = 0.15 + (0.45 * t),
            RenderingBias = RenderingBias.Performance,
        };
        glow.Freeze();
        return glow;
    }

    private static T Frozen<T>(T freezable)
        where T : Freezable
    {
        freezable.Freeze();
        return freezable;
    }
}
