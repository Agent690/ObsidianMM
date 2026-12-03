using System.Windows.Media;
using ObsidianMM.Core.Appearance;
using ObsidianMM.Desktop.Themes;

namespace ObsidianMM.Desktop.Tests;

/// <summary>
/// Obsidian Glass V2: the one main action per view uses PrimaryActionBrush. Until an eighth theme with its own primary
/// colour is approved, it is the accent in every theme, so nothing changes on screen.
/// </summary>
public class PrimaryActionBrushTests
{
    public static TheoryData<string> ThemeIds => new(ThemeCatalog.All.Select(t => t.Id));

    [Theory]
    [MemberData(nameof(ThemeIds))]
    public void The_primary_action_colour_is_the_accent_in_every_theme(string themeId)
    {
        var dict = ThemeService.BuildDictionary(ThemeCatalog.Find(themeId)!.Derive(), AppearanceSettings.Default with { ThemeId = themeId });

        var primary = Assert.IsType<SolidColorBrush>(dict["PrimaryActionBrush"]);
        var accent = Assert.IsType<SolidColorBrush>(dict["AccentBrush"]);
        Assert.Equal(accent.Color, primary.Color);
        Assert.True(primary.IsFrozen);
    }
}
