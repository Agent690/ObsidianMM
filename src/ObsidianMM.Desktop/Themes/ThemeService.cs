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
    /// <summary>The smallest window the layout was designed for, before the interface size is applied.</summary>
    public const double MinWindowWidth = 960;

    /// <inheritdoc cref="MinWindowWidth" />
    public const double MinWindowHeight = 600;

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

        var densityChanged = Current is { } previous && previous.Compact != normalized.Compact;
        _active = next;
        Current = normalized;

        if (densityChanged)
        {
            RemeasureOpenWindows();
        }
    }

    /// <summary>
    /// A new padding from the swapped dictionary does not always make list items measure again, so items laid out with
    /// the old spacing kept their old height and cut off their text (UI audit, 2026-12-03). After the spacing changes,
    /// every element in the open windows is measured again. Runs only when compact spacing is turned on or off.
    /// </summary>
    private static void RemeasureOpenWindows()
    {
        if (System.Windows.Application.Current is not { } app)
        {
            return;
        }

        foreach (Window window in app.Windows)
        {
            InvalidateMeasure(window);
        }
    }

    private static void InvalidateMeasure(DependencyObject node)
    {
        if (node is UIElement element)
        {
            element.InvalidateMeasure();
        }

        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(node); i++)
        {
            InvalidateMeasure(VisualTreeHelper.GetChild(node, i));
        }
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

        Add("PrimaryAction", tokens.PrimaryAction);
        Add("PrimaryActionHover", tokens.PrimaryActionHover);
        Add("OnPrimaryAction", tokens.OnPrimaryAction);
        Add("ControlBorder", tokens.ControlBorder);

        // Panels and the palette backdrop are solid colours, never see-through, so text on them is drawn sharply
        // and nothing behind shows through it (D-023). With effects on, glass is the colour that 80 % panel over the
        // canvas used to give; reduced effects uses the plain panel colour.
        var glass = settings.ReducedEffects ? tokens.Panel : Mix(tokens.Panel, tokens.Canvas, 0.8);
        dict["GlassBrush"] = Frozen(new SolidColorBrush(Color.FromRgb(glass.R, glass.G, glass.B)));
        dict["BorderSubtleBrush"] = Frozen(new SolidColorBrush(Color.FromRgb(tokens.Elevated.R, tokens.Elevated.G, tokens.Elevated.B)));
        dict["OverlayBrush"] = Frozen(new SolidColorBrush(Color.FromRgb(tokens.Canvas.R, tokens.Canvas.G, tokens.Canvas.B)));

        dict["AccentGlowEffect"] = settings.EffectsEnabled ? CreateGlow(tokens.Accent, settings.GlowIntensity) : null;

        // Interface size: the whole window is laid out larger, so text, controls and spacing grow together.
        // Display formatting snaps glyphs to pixels at the unscaled size only, so scaled text uses Ideal.
        var scale = AppearanceSettings.NormalizeUiScale(settings.UiScale) / 100.0;
        dict["UiScaleTransform"] = Frozen(new ScaleTransform(scale, scale));
        dict["UiTextFormattingMode"] = scale == 1.0 ? TextFormattingMode.Display : TextFormattingMode.Ideal;
        // Density: comfortable (the original spacing) or compact, for panels, buttons, navigation and list rows.
        var compact = settings.Compact;
        dict["PanelPadding"] = new Thickness(compact ? 10 : 16);
        dict["ButtonPadding"] = compact ? new Thickness(10, 3, 10, 3) : new Thickness(12, 6, 12, 6);
        dict["NavItemPadding"] = compact ? new Thickness(10, 5, 10, 5) : new Thickness(12, 9, 12, 9);
        dict["RowPadding"] = compact ? new Thickness(8, 4, 8, 4) : new Thickness(10, 8, 10, 8);
        dict["RowMargin"] = compact ? new Thickness(0, 1, 0, 1) : new Thickness(0, 3, 0, 3);

        return dict;
    }

    // The actual monitor work area is in this window's DIPs; the system work area is only a fallback.
    internal static Size WindowMinimum(int percent, Size systemWorkArea, Size? monitorWorkArea)
    {
        var scale = AppearanceSettings.NormalizeUiScale(percent) / 100d;
        var available = monitorWorkArea ?? systemWorkArea;
        return new Size(Math.Min(MinWindowWidth * scale, available.Width),
            Math.Min(MinWindowHeight * scale, available.Height));
    }

    private static ColorRgb Mix(ColorRgb top, ColorRgb bottom, double topWeight)
    {
        static byte Channel(byte a, byte b, double w) => (byte)Math.Round((a * w) + (b * (1 - w)), MidpointRounding.AwayFromZero);
        return new ColorRgb(Channel(top.R, bottom.R, topWeight), Channel(top.G, bottom.G, topWeight), Channel(top.B, bottom.B, topWeight));
    }

    private static DropShadowEffect CreateGlow(ColorRgb accent, int intensity)
    {
        var t = intensity / (double)AppearanceSettings.MaxGlow;
        var glow = new DropShadowEffect
        {
            Color = Color.FromRgb(accent.R, accent.G, accent.B),
            ShadowDepth = 0,
            // A thin halo: a wide blur made edges and nearby text look out of focus.
            BlurRadius = 2 + (8 * t),
            Opacity = 0.12 + (0.30 * t),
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
