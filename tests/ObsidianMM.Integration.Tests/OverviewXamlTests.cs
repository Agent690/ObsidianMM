using System.Xml.Linq;

namespace ObsidianMM.Integration.Tests;

/// <summary>
/// Design V2 Overview (Violet Unified kit, screen 01): summary tiles in the shared stat-tile style, and "Needs you · N"
/// as a table of what to do, why, and the action.
/// </summary>
public class OverviewXamlTests
{
    private static readonly XNamespace Presentation = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";

    private static XDocument View() =>
        XDocument.Parse(File.ReadAllText(Path.Combine(FindRepositoryRoot(), "src", "ObsidianMM.Desktop", "Views", "OverviewView.xaml")));

    private static XElement NeedsYou(XDocument view) =>
        view.Descendants(Presentation + "Border").Single(b => (string?)b.Attribute("AutomationProperties.Name") == "Needs you");

    [Fact]
    public void Needs_you_has_a_heading_with_the_count()
    {
        var heading = NeedsYou(View()).Descendants(Presentation + "TextBlock").First();

        Assert.Equal("{Binding NeedsYouTitle}", (string?)heading.Attribute("Text"));
        Assert.Equal("Level2", (string?)heading.Attribute("AutomationProperties.HeadingLevel"));
    }

    [Fact]
    public void Needs_you_is_a_table_of_item_why_and_action()
    {
        var section = NeedsYou(View());
        var header = Assert.Single(section.Descendants(Presentation + "Border"), b => (string?)b.Attribute("Style") == "{StaticResource TableHeaderRow}");
        Assert.Equal(new[] { "Item", "Why" },
            header.Descendants(Presentation + "TextBlock").Select(t => (string?)t.Attribute("Text")).ToArray());
        Assert.Equal("{Binding HasSteps, Converter={StaticResource BoolToVisibility}}", (string?)header.Attribute("Visibility"));

        var template = section.Descendants(Presentation + "DataTemplate").Single(t => (string?)t.Attribute("DataType") == "{x:Type vm:OverviewStep}");
        var row = template.Elements().Single();
        Assert.Equal("{StaticResource TableRow}", (string?)row.Attribute("Style"));
        var button = Assert.Single(template.Descendants(Presentation + "Button"));
        Assert.Equal("{StaticResource SubtleButton}", (string?)button.Attribute("Style"));
        Assert.Equal("{Binding ActionName}", (string?)button.Attribute("AutomationProperties.Name"));
    }

    [Fact]
    public void Summary_tiles_use_the_shared_stat_tile_style()
    {
        var template = View().Descendants(Presentation + "DataTemplate").Single(t => (string?)t.Attribute("DataType") == "{x:Type vm:OverviewTile}");

        Assert.Equal("{StaticResource StatTile}", (string?)template.Elements().Single().Attribute("Style"));
        var valueStyle = template.Descendants(Presentation + "Style").Single();
        Assert.Equal("{StaticResource StatNumberText}", (string?)valueStyle.Attribute("BasedOn"));
        Assert.Contains(valueStyle.Descendants(Presentation + "DataTrigger"), t => (string?)t.Attribute("Value") == "Warning");
    }

    // Original Glass kit, mixed with the Violet Unified rules.

    private static XElement GameHeader(XDocument view) =>
        view.Descendants(Presentation + "Border").Single(b => (string?)b.Attribute("AutomationProperties.Name") == "Active game");

    [Fact]
    public void The_game_header_has_a_cover_tile_with_the_initials()
    {
        var cover = Assert.Single(GameHeader(View()).Descendants(Presentation + "Border"), b => (string?)b.Attribute("AutomationProperties.Name") == "Game cover");

        Assert.Contains(cover.Descendants(Presentation + "TextBlock"), t => (string?)t.Attribute("Text") == "{Binding GameInitials}");
        Assert.DoesNotContain(cover.Descendants(), e => e.Name.LocalName == "Image"); // no game art is shipped
    }

    [Fact]
    public void The_game_header_shows_the_status_in_a_strip_and_has_one_primary_button()
    {
        var header = GameHeader(View());
        var strip = Assert.Single(header.Descendants(Presentation + "Border"), b => (string?)b.Attribute("Style") == "{StaticResource StatusStrip}");
        Assert.Contains(strip.Descendants(Presentation + "TextBlock"), t => (string?)t.Attribute("Text") == "{Binding StatusText}");
        Assert.Contains(header.Descendants(Presentation + "TextBlock"), t => (string?)t.Attribute("Text") == "CURRENT GAME");

        var primary = View().Descendants(Presentation + "Button").Where(b => (string?)b.Attribute("Style") == "{StaticResource PrimaryButton}");
        Assert.Equal("{Binding Diagnostics.LaunchCommand}", (string?)Assert.Single(primary).Attribute("Command"));
    }

    [Fact]
    public void Summary_tiles_show_their_icon()
    {
        var template = View().Descendants(Presentation + "DataTemplate").Single(t => (string?)t.Attribute("DataType") == "{x:Type vm:OverviewTile}");

        var icon = Assert.Single(template.Descendants(Presentation + "TextBlock"), t => (string?)t.Attribute("Text") == "{Binding Icon}");
        Assert.Equal("{StaticResource IconFont}", (string?)icon.Attribute("FontFamily"));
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

        throw new InvalidOperationException("Could not locate ObsidianMM.slnx above the test output directory.");
    }
}
