using System.Xml.Linq;

namespace ObsidianMM.Integration.Tests;

/// <summary>
/// Frameworks in the Original Glass look under the combined rules: an icon beside the page heading, an icon tile on each
/// framework card, and the file layout in monospace. Layout only: the owner chose on 2026-12-13 to keep every button's
/// highlighting as it is, so the button styles are pinned here.
/// </summary>
public class FrameworksGlassXamlTests
{
    private static readonly XNamespace Presentation = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";

    private static XDocument View() =>
        XDocument.Load(Path.Combine(FindRepositoryRoot(), "src", "ObsidianMM.Desktop", "Views", "FrameworksView.xaml"));

    private static XElement Card() =>
        View().Descendants(Presentation + "ItemsControl").Single(i => (string?)i.Attribute("ItemsSource") == "{Binding Frameworks}")
            .Descendants(Presentation + "DataTemplate").First();

    [Fact]
    public void The_compatibility_heading_has_an_icon_and_heading_level()
    {
        var heading = Assert.Single(View().Descendants(Presentation + "TextBlock"), t => (string?)t.Attribute("Text") == "Framework compatibility");

        Assert.Equal("{StaticResource SectionTitleText}", (string?)heading.Attribute("Style"));
        Assert.Equal("Level2", (string?)heading.Attribute("AutomationProperties.HeadingLevel"));
        var icon = heading.ElementsBeforeSelf(Presentation + "TextBlock").LastOrDefault();
        Assert.NotNull(icon);
        Assert.Equal("{StaticResource IconFont}", (string?)icon.Attribute("FontFamily"));
    }

    [Fact]
    public void Each_framework_card_has_an_icon_tile()
    {
        var tile = Assert.Single(Card().Descendants(Presentation + "Border"), b => (string?)b.Attribute("AutomationProperties.Name") == "Framework icon");

        Assert.Contains(tile.Descendants(Presentation + "TextBlock"), t => (string?)t.Attribute("FontFamily") == "{StaticResource IconFont}");
    }

    [Fact]
    public void The_file_layout_is_shown_in_monospace()
    {
        var layout = Assert.Single(Card().Descendants(Presentation + "TextBlock"), t => (string?)t.Attribute("Text") == "{Binding Layout}");

        Assert.Equal("{StaticResource MonoText}", (string?)layout.Attribute("Style"));
    }

    [Fact]
    public void Every_button_keeps_its_style()
    {
        // Owner decision (2026-12-13): highlighted buttons stay where they were.
        var styles = View().Descendants(Presentation + "Button")
            .Select(b => $"{(string?)b.Attribute("Content")}={(string?)b.Attribute("Style")}").OrderBy(s => s, StringComparer.Ordinal).ToArray();

        Assert.Equal(new[]
        {
            "Check a framework archive…={StaticResource PrimaryButton}",
            "Download and check={StaticResource SubtleButton}",
            "Download…={StaticResource SubtleButton}",
            "Official page={StaticResource SubtleButton}",
            "Open My Mods={StaticResource SubtleButton}",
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
