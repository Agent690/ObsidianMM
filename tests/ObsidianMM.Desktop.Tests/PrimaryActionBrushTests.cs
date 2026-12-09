using System.Windows.Media;
using ObsidianMM.Core.Appearance;
using ObsidianMM.Desktop.Themes;

namespace ObsidianMM.Desktop.Tests;

/// <summary>
/// The original themes use their accent; Obsidian Pro and Violet Unified use a separate primary action colour.
/// </summary>
public class PrimaryActionBrushTests
{
    public static TheoryData<string> OriginalThemeIds => new(ThemeCatalog.All.Where(t => t.PrimaryActionOverride is null).Select(t => t.Id));

    [Theory]
    [MemberData(nameof(OriginalThemeIds))]
    public void Original_themes_keep_their_primary_action_colour_and_use_the_expected_hover_colour(string themeId)
    {
        var dict = ThemeService.BuildDictionary(ThemeCatalog.Find(themeId)!.Derive(), AppearanceSettings.Default with { ThemeId = themeId });

        var primary = Assert.IsType<SolidColorBrush>(dict["PrimaryActionBrush"]);
        var accent = Assert.IsType<SolidColorBrush>(dict["AccentBrush"]);
        Assert.Equal(accent.Color, primary.Color);
        Assert.True(primary.IsFrozen);
        // Crimson Shadow has a white label and uses a darker hover fill to keep that label legible.
        var expectedHover = themeId == "crimson"
            ? Color.FromRgb(0xAB, 0x20, 0x2E)
            : Assert.IsType<SolidColorBrush>(dict["AccentHoverBrush"]).Color;
        Assert.Equal(expectedHover, Assert.IsType<SolidColorBrush>(dict["PrimaryActionHoverBrush"]).Color);
        Assert.Equal(Assert.IsType<SolidColorBrush>(dict["OnAccentBrush"]).Color,
            Assert.IsType<SolidColorBrush>(dict["OnPrimaryActionBrush"]).Color);
    }

    [Fact]
    public void Obsidian_Pro_keeps_cyan_focus_and_uses_a_contrasting_gold_primary_button()
    {
        var theme = Assert.IsType<ThemePalette>(ThemeCatalog.Find("obsidian-pro"));
        var tokens = theme.Derive();
        var dict = ThemeService.BuildDictionary(tokens, AppearanceSettings.Default with { ThemeId = theme.Id });
        var primary = Assert.IsType<SolidColorBrush>(dict["PrimaryActionBrush"]);
        var hover = Assert.IsType<SolidColorBrush>(dict["PrimaryActionHoverBrush"]);
        var foreground = Assert.IsType<SolidColorBrush>(dict["OnPrimaryActionBrush"]);

        Assert.Equal(Color.FromRgb(0xF5, 0xB8, 0x2E), primary.Color);
        Assert.Equal(Color.FromRgb(0x0B, 0x11, 0x17), foreground.Color);
        Assert.NotEqual(primary.Color, hover.Color);
        Assert.Equal(Color.FromRgb(0x1C, 0xE8, 0xEA), Assert.IsType<SolidColorBrush>(dict["FocusBrush"]).Color);
    }

    [Fact]
    public void Violet_Unified_uses_a_solid_violet_primary_button_with_dark_text_and_a_lighter_focus()
    {
        var theme = Assert.IsType<ThemePalette>(ThemeCatalog.Find("violet"));
        var dict = ThemeService.BuildDictionary(theme.Derive(), AppearanceSettings.Default with { ThemeId = theme.Id });
        var primary = Assert.IsType<SolidColorBrush>(dict["PrimaryActionBrush"]);
        var focus = Assert.IsType<SolidColorBrush>(dict["FocusBrush"]);

        Assert.Equal(Color.FromRgb(0x93, 0x70, 0xF5), primary.Color);
        Assert.Equal(Color.FromRgb(0x0C, 0x0D, 0x15), Assert.IsType<SolidColorBrush>(dict["OnPrimaryActionBrush"]).Color);
        Assert.NotEqual(primary.Color, Assert.IsType<SolidColorBrush>(dict["PrimaryActionHoverBrush"]).Color);
        Assert.NotEqual(primary.Color, focus.Color); // the focus ring stays visible around a focused primary button
    }

    [Theory]
    [MemberData(nameof(AllThemeIds))]
    public void Every_theme_dictionary_has_the_field_outline_brush(string themeId)
    {
        var tokens = ThemeCatalog.Find(themeId)!.Derive();
        var dict = ThemeService.BuildDictionary(tokens, AppearanceSettings.Default with { ThemeId = themeId });

        var brush = Assert.IsType<SolidColorBrush>(dict["ControlBorderBrush"]);
        Assert.Equal(Color.FromRgb(tokens.ControlBorder.R, tokens.ControlBorder.G, tokens.ControlBorder.B), brush.Color);
        Assert.True(brush.IsFrozen);
    }

    public static TheoryData<string> AllThemeIds => new(ThemeCatalog.All.Select(t => t.Id));
}
