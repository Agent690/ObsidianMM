using System.Xml.Linq;

namespace ObsidianMM.Integration.Tests;

/// <summary>
/// Settings in the Original Glass look (14_Settings.png) under the combined rules: every settings group is a panel with
/// an icon beside its heading, and each required protection has its own icon. No new settings are invented. Layout only:
/// the owner chose on 2026-12-13 to keep every button's highlighting as it is, so the button styles are pinned here.
/// </summary>
public class SettingsGlassXamlTests
{
    private static readonly XNamespace Presentation = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";

    private static XDocument View() =>
        XDocument.Load(Path.Combine(FindRepositoryRoot(), "src", "ObsidianMM.Desktop", "Views", "SettingsView.xaml"));

    [Theory]
    [InlineData("Interface detail", "Level3")]
    [InlineData("Size", "Level3")]
    [InlineData("Effects", "Level3")]
    [InlineData("Required protections", "Level2")]
    public void Group_headings_have_an_icon_and_heading_level(string text, string level)
    {
        var heading = Assert.Single(View().Descendants(Presentation + "TextBlock"), t => (string?)t.Attribute("Text") == text);

        Assert.Equal("{StaticResource SectionTitleText}", (string?)heading.Attribute("Style"));
        Assert.Equal(level, (string?)heading.Attribute("AutomationProperties.HeadingLevel"));
        var icon = heading.ElementsBeforeSelf(Presentation + "TextBlock").LastOrDefault();
        Assert.NotNull(icon);
        Assert.Equal("{StaticResource IconFont}", (string?)icon.Attribute("FontFamily"));
    }

    [Fact]
    public void The_theme_picker_is_not_present_but_current_contrast_is_read_only()
    {
        var view = View();
        Assert.DoesNotContain(view.Descendants(), e => (string?)e.Attribute("ItemsSource") == "{Binding Themes}");
        Assert.DoesNotContain(view.Descendants(), e => (string?)e.Attribute("Text") == "Theme");
        Assert.DoesNotContain(view.Descendants(), e => (string?)e.Attribute("AutomationProperties.Name") == "Theme");
        var contrast = Assert.Single(view.Descendants(Presentation + "TextBlock"),
            e => (string?)e.Attribute("Text") == "{Binding SelectedTheme.ContrastText}");
        Assert.Contains("ShowThemeContrast", (string?)contrast.Attribute("Visibility") ?? "", StringComparison.Ordinal);
    }

    [Fact]
    public void Each_required_protection_has_an_icon()
    {
        var safety = Assert.Single(View().Descendants(), e => (string?)e.Attribute("AutomationProperties.Name") == "Required protections");

        // One icon beside the heading, and one for each of the four protections.
        Assert.Equal(5, safety.Descendants(Presentation + "TextBlock").Count(t => (string?)t.Attribute("FontFamily") == "{StaticResource IconFont}"));
    }

    [Fact]
    public void Every_button_keeps_its_style()
    {
        // Owner decision (2026-12-13): highlighted buttons stay where they were.
        var styles = View().Descendants(Presentation + "Button")
            .Select(b => $"{(string?)b.Attribute("Content")}={(string?)b.Attribute("Style")}").OrderBy(s => s, StringComparer.Ordinal).ToArray();

        Assert.Equal(new[]
        {
            "Apply={StaticResource PrimaryButton}",
            "Cancel={StaticResource SubtleButton}",
            "Reset to defaults={StaticResource SubtleButton}",
        }, styles);
    }

    private static string FindRepositoryRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "ObsidianMM.slnx")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        throw new InvalidOperationException("Repository root not found.");
    }
}
