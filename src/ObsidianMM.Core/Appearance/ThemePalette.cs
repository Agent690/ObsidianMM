namespace ObsidianMM.Core.Appearance;

/// <summary>
/// The four identity colours of a theme from docs/DESIGN_SYSTEM.md (canvas, panel, primary accent, secondary accent).
/// Every other token is derived by <see cref="Derive"/> so text contrast never depends on the accent choice.
/// </summary>
public sealed record ThemePalette(
    string Id,
    string Name,
    string Description,
    ColorRgb Canvas,
    ColorRgb Panel,
    ColorRgb Accent,
    ColorRgb SecondaryAccent)
{
    /// <summary>WCAG 2.2 AA for normal text.</summary>
    public const double MinimumTextContrast = 4.5;

    /// <summary>WCAG 2.2 AA for focus indicators and other UI components.</summary>
    public const double MinimumUiContrast = 3.0;

    private static readonly ColorRgb NeutralPrimary = ColorRgb.Parse("#F4F6F8");
    private static readonly ColorRgb NeutralSecondary = ColorRgb.Parse("#B4BEC8");
    private static readonly ColorRgb NeutralMuted = ColorRgb.Parse("#9AA4AE");

    /// <summary>Overrides the accent fill for primary buttons only.</summary>
    public ColorRgb? PrimaryActionOverride { get; init; }

    public ThemeTokens Derive()
    {
        var secondary = Canvas.Mix(Panel, 0.5);
        var elevated = Panel.Mix(ColorRgb.White, 0.07);
        ColorRgb[] surfaces = [Canvas, secondary, Panel, elevated];

        // Text is neutral with only a faint accent tint, so every palette keeps the same readable contrast.
        var textPrimary = NeutralPrimary.Mix(Accent, 0.06);
        var textSecondary = NeutralSecondary.Mix(Accent, 0.06);
        var textMuted = NeutralMuted.Mix(Accent, 0.06);

        return new ThemeTokens(
            Canvas: Canvas,
            Secondary: secondary,
            Panel: Panel,
            Elevated: elevated,
            Accent: Accent,
            AccentHover: Accent.Mix(ColorRgb.White, 0.2),
            AccentText: LightenUntil(Accent, surfaces, MinimumTextContrast),
            Focus: LightenUntil(Accent, surfaces, MinimumUiContrast),
            OnAccent: ColorRgb.ContrastRatio(Accent, ColorRgb.Black) >= ColorRgb.ContrastRatio(Accent, ColorRgb.White)
                ? ColorRgb.Black
                : ColorRgb.White,
            SecondaryAccent: SecondaryAccent,
            TextPrimary: textPrimary,
            TextSecondary: textSecondary,
            TextMuted: textMuted,
            Success: ColorRgb.Parse("#3DDC97"),
            Warning: ColorRgb.Parse("#F5C451"),
            Error: ColorRgb.Parse("#FF6B6B"))
        {
            PrimaryActionOverride = PrimaryActionOverride,
        };
    }

    /// <summary>Mixes towards white in small steps until the colour reaches <paramref name="minimum"/> on every surface.</summary>
    internal static ColorRgb LightenUntil(ColorRgb color, IReadOnlyList<ColorRgb> surfaces, double minimum)
    {
        for (var step = 0; step <= 20; step++)
        {
            var candidate = color.Mix(ColorRgb.White, step * 0.05);
            if (surfaces.All(s => ColorRgb.ContrastRatio(candidate, s) >= minimum))
            {
                return candidate;
            }
        }

        return ColorRgb.White;
    }
}

/// <summary>Complete set of semantic colours applied to the UI for one theme.</summary>
public sealed record ThemeTokens(
    ColorRgb Canvas,
    ColorRgb Secondary,
    ColorRgb Panel,
    ColorRgb Elevated,
    ColorRgb Accent,
    ColorRgb AccentHover,
    ColorRgb AccentText,
    ColorRgb Focus,
    ColorRgb OnAccent,
    ColorRgb SecondaryAccent,
    ColorRgb TextPrimary,
    ColorRgb TextSecondary,
    ColorRgb TextMuted,
    ColorRgb Success,
    ColorRgb Warning,
    ColorRgb Error)
{
    internal ColorRgb? PrimaryActionOverride { get; init; }

    public ColorRgb PrimaryAction => PrimaryActionOverride ?? Accent;

    public ColorRgb PrimaryActionHover
    {
        get
        {
            // Move away from the label colour so hover strengthens its contrast.
            var label = OnPrimaryAction;
            var toward = ColorRgb.ContrastRatio(label, ColorRgb.White) >= ColorRgb.ContrastRatio(label, ColorRgb.Black)
                ? ColorRgb.White
                : ColorRgb.Black;
            return PrimaryAction.Mix(toward, 0.2);
        }
    }

    public ColorRgb OnPrimaryAction => PrimaryActionOverride is null ? OnAccent : Canvas;

    public IReadOnlyList<ColorRgb> Surfaces => [Canvas, Secondary, Panel, Elevated];

    /// <summary>
    /// Outline of text boxes, password boxes and list boxes: the elevated surface colour, lightened only as far as it
    /// takes to reach 3:1 on every surface (WCAG 2.2 SC 1.4.11), so a field's edge is visible without looking loud.
    /// </summary>
    public ColorRgb ControlBorder => ThemePalette.LightenUntil(Elevated, Surfaces, ThemePalette.MinimumUiContrast);

    /// <summary>Lowest contrast of a foreground colour against any surface the UI draws it on.</summary>
    public double MinimumContrast(ColorRgb foreground) =>
        Surfaces.Min(s => ColorRgb.ContrastRatio(foreground, s));
}
