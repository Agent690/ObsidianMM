using System.Xml.Linq;

namespace ObsidianMM.Integration.Tests;

/// <summary>
/// Profiles in the Original Glass look under the combined rules: an icon beside each section heading, the real number
/// of profiles, and an icon tile on each profile. Layout only: the owner chose on 2026-12-13 to keep every button's
/// highlighting as it is, so the button styles, including the one the page's trigger switches to, are pinned here.
/// </summary>
public class ProfilesGlassXamlTests
{
    private static readonly XNamespace Presentation = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";

    private static XDocument View() =>
        XDocument.Load(Path.Combine(FindRepositoryRoot(), "src", "ObsidianMM.Desktop", "Views", "ProfilesView.xaml"));

    [Theory]
    [InlineData("{Binding ProfilesTitle}")]
    [InlineData("Last Known Good")]
    [InlineData("Mod relationships")]
    [InlineData("Share a profile")]
    public void Section_headings_have_an_icon_and_heading_level(string text)
    {
        var heading = Assert.Single(View().Descendants(Presentation + "TextBlock"), t => (string?)t.Attribute("Text") == text);

        Assert.Equal("{StaticResource SectionTitleText}", (string?)heading.Attribute("Style"));
        Assert.Equal("Level2", (string?)heading.Attribute("AutomationProperties.HeadingLevel"));
        var icon = heading.ElementsBeforeSelf(Presentation + "TextBlock").LastOrDefault();
        Assert.NotNull(icon);
        Assert.Equal("{StaticResource IconFont}", (string?)icon.Attribute("FontFamily"));
    }

    [Fact]
    public void Each_profile_has_an_icon_tile()
    {
        var row = View().Descendants(Presentation + "ItemsControl").Single(i => (string?)i.Attribute("ItemsSource") == "{Binding Profiles}")
            .Descendants(Presentation + "DataTemplate").Single();
        var tile = Assert.Single(row.Descendants(Presentation + "Border"), b => (string?)b.Attribute("AutomationProperties.Name") == "Profile icon");

        Assert.Contains(tile.Descendants(Presentation + "TextBlock"), t => (string?)t.Attribute("FontFamily") == "{StaticResource IconFont}");
    }

    [Fact]
    public void Every_button_keeps_its_style()
    {
        // Owner decision (2026-12-13): highlighted buttons stay where they were.
        var view = View();
        var styles = view.Descendants(Presentation + "Button")
            .Select(b => $"{(string?)b.Attribute("Content")}={(string?)b.Attribute("Style")}").OrderBy(s => s, StringComparer.Ordinal).ToArray();

        Assert.Equal(new[]
        {
            "Add={StaticResource SubtleButton}",
            "Delete={StaticResource DangerButton}",
            "Export={StaticResource SubtleButton}",
            "Import a profile…={StaticResource SubtleButton}",
            "It all works in game: mark as Last Known Good={StaticResource SubtleButton}",
            "New profile={StaticResource PrimaryButton}",
            "New test profile={StaticResource SubtleButton}",
            "Preview Last Known Good restore={StaticResource SubtleButton}",
            "Preview return={StaticResource PrimaryButton}",
            "Preview switch={StaticResource SubtleButton}",
            "Remove={StaticResource LinkButton}",
        }, styles);

        var switched = view.Descendants(Presentation + "Setter")
            .Where(s => (string?)s.Attribute("Property") == "Style")
            .Select(s => $"{(string?)s.Attribute("TargetName")}={(string?)s.Attribute("Value")}").ToArray();
        Assert.Equal(new[] { "CreateProfile={StaticResource SubtleButton}" }, switched);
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
