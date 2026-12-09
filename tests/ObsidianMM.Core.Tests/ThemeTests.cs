using System.Globalization;
using ObsidianMM.Core.Appearance;
using Xunit.Abstractions;

namespace ObsidianMM.Core.Tests;

public class ColorRgbTests
{
    [Theory]
    [InlineData("#0B1117", 0x0B, 0x11, 0x17)]
    [InlineData("1CE8EA", 0x1C, 0xE8, 0xEA)]
    [InlineData("#ffffff", 255, 255, 255)]
    public void Parses_hex(string hex, int r, int g, int b)
    {
        var color = ColorRgb.Parse(hex);
        Assert.Equal(new ColorRgb((byte)r, (byte)g, (byte)b), color);
    }

    [Theory]
    [InlineData("")]
    [InlineData("#12345")]
    [InlineData("#GGGGGG")]
    [InlineData("#1234567")]
    public void Rejects_malformed_hex(string hex) =>
        Assert.Throws<FormatException>(() => ColorRgb.Parse(hex));

    [Fact]
    public void Round_trips_to_upper_case_hex() =>
        Assert.Equal("#1CE8EA", ColorRgb.Parse("#1ce8ea").ToHex());

    [Fact]
    public void Contrast_matches_wcag_reference_values()
    {
        Assert.Equal(21.0, ColorRgb.ContrastRatio(ColorRgb.Black, ColorRgb.White), 3);
        Assert.Equal(1.0, ColorRgb.ContrastRatio(ColorRgb.White, ColorRgb.White), 3);
        // #767676 on white is the well-known 4.54:1 AA threshold grey.
        Assert.Equal(4.54, ColorRgb.ContrastRatio(ColorRgb.Parse("#767676"), ColorRgb.White), 2);
    }

    [Fact]
    public void Mix_interpolates_and_clamps()
    {
        Assert.Equal(ColorRgb.Black, ColorRgb.Black.Mix(ColorRgb.White, -1));
        Assert.Equal(ColorRgb.White, ColorRgb.Black.Mix(ColorRgb.White, 2));
        Assert.Equal(new ColorRgb(128, 128, 128), ColorRgb.Black.Mix(ColorRgb.White, 0.5));
    }
}

public class ThemeCatalogTests(ITestOutputHelper output)
{
    public static TheoryData<string> ThemeIds => new(ThemeCatalog.All.Select(t => t.Id));

    [Fact]
    public void Contains_nine_themes_with_cyan_as_default()
    {
        Assert.Equal(
            new[] { "cyan", "neon", "crimson", "phantom", "imperial", "titanium", "celestial", "obsidian-pro", "violet" },
            ThemeCatalog.All.Select(t => t.Id));
        Assert.Equal("cyan", ThemeCatalog.Default.Id);
    }

    [Fact]
    public void Identity_colours_match_the_design_system_table()
    {
        var phantom = ThemeCatalog.Find("phantom")!;
        Assert.Equal("#080608", phantom.Canvas.ToHex());
        Assert.Equal("#1A1014", phantom.Panel.ToHex());
        Assert.Equal("#FF2438", phantom.Accent.ToHex());
        Assert.Equal("#870D20", phantom.SecondaryAccent.ToHex());
    }

    [Fact]
    public void Obsidian_Pro_primary_action_text_remains_readable_on_hover()
    {
        var tokens = Assert.IsType<ThemePalette>(ThemeCatalog.Find("obsidian-pro")).Derive();
        Assert.Equal("#F5B82E", tokens.PrimaryAction.ToHex());
        Assert.Equal("#0B1117", tokens.OnPrimaryAction.ToHex());
        Assert.True(ColorRgb.ContrastRatio(tokens.OnPrimaryAction, tokens.PrimaryAction) >= ThemePalette.MinimumTextContrast);
        Assert.True(ColorRgb.ContrastRatio(tokens.OnPrimaryAction, tokens.PrimaryActionHover) >= ThemePalette.MinimumTextContrast);
    }

    [Fact]
    public void Violet_Unified_uses_the_design_kit_colours_with_a_readable_primary_action()
    {
        // ObsidianMM V2 Violet Unified design kit, 06_Design_Tokens/tokens.json: Window, Surface, Violet and Primary.
        var theme = Assert.IsType<ThemePalette>(ThemeCatalog.Find("violet"));
        Assert.Equal("Violet Unified", theme.Name);
        Assert.Equal("#0C0D15", theme.Canvas.ToHex());
        Assert.Equal("#171925", theme.Panel.ToHex());
        Assert.Equal("#B9A1FF", theme.Accent.ToHex());

        var tokens = theme.Derive();
        Assert.Equal("#9370F5", tokens.PrimaryAction.ToHex());
        Assert.Equal("#0C0D15", tokens.OnPrimaryAction.ToHex());
        var normal = ColorRgb.ContrastRatio(tokens.OnPrimaryAction, tokens.PrimaryAction);
        var hover = ColorRgb.ContrastRatio(tokens.OnPrimaryAction, tokens.PrimaryActionHover);
        output.WriteLine(string.Create(CultureInfo.InvariantCulture, $"PRIMARY CONTRAST violet normal={normal:0.00}:1 hover={hover:0.00}:1"));
        Assert.True(normal >= ThemePalette.MinimumTextContrast);
        Assert.True(hover >= normal, "Hover must not make the label harder to read.");
    }

    [Theory]
    [InlineData("CYAN")]
    [InlineData("Celestial")]
    public void Find_is_case_insensitive(string id) => Assert.NotNull(ThemeCatalog.Find(id));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("unknown")]
    public void Find_returns_null_for_unknown_ids(string? id) => Assert.Null(ThemeCatalog.Find(id));

    [Theory]
    [MemberData(nameof(ThemeIds))]
    public void Enabled_primary_button_text_meets_aa_on_normal_and_hover_fills(string id)
    {
        var tokens = ThemeCatalog.Find(id)!.Derive();

        var normal = ColorRgb.ContrastRatio(tokens.OnPrimaryAction, tokens.PrimaryAction);
        var hover = ColorRgb.ContrastRatio(tokens.OnPrimaryAction, tokens.PrimaryActionHover);
        output.WriteLine(string.Create(CultureInfo.InvariantCulture, $"PRIMARY CONTRAST {id} normal={normal:0.00}:1 hover={hover:0.00}:1"));
        Assert.NotEqual(tokens.PrimaryAction, tokens.PrimaryActionHover);
        Assert.True(normal >= ThemePalette.MinimumTextContrast, $"{id} primary normal is {normal:0.00}:1");
        Assert.True(hover >= ThemePalette.MinimumTextContrast, $"{id} primary hover is {hover:0.00}:1");
    }

    [Theory]
    [MemberData(nameof(ThemeIds))]
    public void Every_theme_outlines_input_fields_with_ui_contrast_on_every_surface(string id)
    {
        // WCAG 2.2 SC 1.4.11: the edge that shows where a text box or list box is needs 3:1 against what is next to it.
        var tokens = ThemeCatalog.Find(id)!.Derive();

        var actual = tokens.MinimumContrast(tokens.ControlBorder);
        output.WriteLine(string.Create(CultureInfo.InvariantCulture, $"CONTRAST {id} ControlBorder {tokens.ControlBorder} min {actual:0.00}:1 (required 3.0)"));
        Assert.True(actual >= ThemePalette.MinimumUiContrast, $"{id} field outline {tokens.ControlBorder} is {actual:0.00}:1, needs 3:1");
    }

    [Theory]
    [MemberData(nameof(ThemeIds))]
    public void Every_theme_meets_wcag_aa_on_every_surface(string id)
    {
        var tokens = ThemeCatalog.Find(id)!.Derive();

        var report = new (string Name, ColorRgb Color, double Minimum)[]
        {
            ("TextPrimary", tokens.TextPrimary, 7.0),
            ("TextSecondary", tokens.TextSecondary, ThemePalette.MinimumTextContrast),
            ("TextMuted", tokens.TextMuted, ThemePalette.MinimumTextContrast),
            ("AccentText", tokens.AccentText, ThemePalette.MinimumTextContrast),
            ("Success", tokens.Success, ThemePalette.MinimumTextContrast),
            ("Warning", tokens.Warning, ThemePalette.MinimumTextContrast),
            ("Error", tokens.Error, ThemePalette.MinimumTextContrast),
            ("Focus", tokens.Focus, ThemePalette.MinimumUiContrast),
        };

        foreach (var (name, color, minimum) in report)
        {
            var actual = tokens.MinimumContrast(color);
            // Printed so CI logs carry the measured evidence for docs/history/PROGRESS.md.
            output.WriteLine(string.Create(CultureInfo.InvariantCulture, $"CONTRAST {id} {name} {color} min {actual:0.00}:1 (required {minimum:0.0})"));
            Assert.True(actual >= minimum, $"{id}.{name} {color} is {actual:0.00}:1, needs {minimum}:1");
        }

        var onAccent = ColorRgb.ContrastRatio(tokens.OnAccent, tokens.Accent);
        output.WriteLine(string.Create(CultureInfo.InvariantCulture, $"CONTRAST {id} OnAccent {tokens.OnAccent} on {tokens.Accent} {onAccent:0.00}:1"));
        Assert.True(onAccent >= ThemePalette.MinimumTextContrast);
    }
}

public class AppearanceSettingsTests
{
    [Fact]
    public void Default_is_cyan_with_effects_on() =>
        Assert.Equal(new AppearanceSettings("cyan", AppearanceSettings.DefaultGlow, false), AppearanceSettings.Default);

    [Fact]
    public void Normalize_repairs_unknown_theme_and_out_of_range_glow()
    {
        var fixedUp = new AppearanceSettings("deleted-theme", 500, true).Normalize();

        Assert.Equal("cyan", fixedUp.ThemeId);
        Assert.Equal(100, fixedUp.GlowIntensity);
        Assert.True(fixedUp.ReducedEffects);
        Assert.Equal(0, (fixedUp with { GlowIntensity = -3 }).Normalize().GlowIntensity);
    }

    [Fact]
    public void Normalize_canonicalises_theme_id_case() =>
        Assert.Equal("imperial", new AppearanceSettings("IMPERIAL", 40, false).Normalize().ThemeId);

    [Theory]
    [InlineData(40, false, true)]
    [InlineData(0, false, false)]
    [InlineData(40, true, false)]
    public void Effects_are_off_when_reduced_or_glow_is_zero(int glow, bool reduced, bool expected) =>
        Assert.Equal(expected, new AppearanceSettings("cyan", glow, reduced).EffectsEnabled);

    [Fact]
    public void Comfortable_spacing_is_the_default_and_compact_survives_normalize()
    {
        Assert.False(AppearanceSettings.Default.Compact);
        Assert.True((AppearanceSettings.Default with { Compact = true }).Normalize().Compact);
    }

    [Fact]
    public void The_interface_is_larger_than_the_original_design_by_default()
    {
        Assert.Equal(115, AppearanceSettings.DefaultUiScale);
        Assert.Equal(115, AppearanceSettings.Default.UiScale);
    }

    [Theory]
    [InlineData(40, 100)]
    [InlineData(100, 100)]
    [InlineData(125, 125)]
    [InlineData(127, 125)]
    [InlineData(128, 130)]
    [InlineData(400, 150)]
    public void Normalize_keeps_the_interface_size_between_100_and_150_in_steps_of_5(int saved, int expected) =>
        Assert.Equal(expected, new AppearanceSettings("cyan", 40, false, saved).Normalize().UiScale);
}
