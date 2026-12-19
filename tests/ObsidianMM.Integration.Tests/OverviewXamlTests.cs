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

    // BUG-051: on a 1280- or 1000-wide window the page is about 850-880 wide. Two columns left "Not checked" on two lines
    // and the "Why" text one or two words per line (CI screenshots overview-1-game.png, cyan-overview-1000x700-narrow.png).

    private const string Narrow =
        "{Binding ViewportWidth, RelativeSource={RelativeSource AncestorType=ScrollViewer}, Converter={StaticResource WidthBelow}, ConverterParameter=1040}";

    private static XElement PageGrid(XDocument view) => view.Descendants(Presentation + "ScrollViewer").First().Element(Presentation + "Grid")!;

    private static IEnumerable<XElement> NarrowSetters(XElement element) =>
        element.Descendants(Presentation + "DataTrigger").Where(t => (string?)t.Attribute("Binding") == Narrow).Elements(Presentation + "Setter");

    private static string? SetterValue(IEnumerable<XElement> setters, string property) =>
        (string?)setters.SingleOrDefault(s => (string?)s.Attribute("Property") == property)?.Attribute("Value");

    [Fact]
    public void Below_1040_wide_the_page_is_one_column_with_needs_you_under_the_game()
    {
        var grid = PageGrid(View());
        var game = grid.Elements(Presentation + "StackPanel").Single();
        Assert.Null(game.Attribute("Margin")); // set by the style, so the narrow layout can drop the gap between the columns
        Assert.Equal("2", SetterValue(NarrowSetters(game), "Grid.ColumnSpan"));

        var needsYou = NarrowSetters(NeedsYou(View())).ToList();
        Assert.Equal("1", SetterValue(needsYou, "Grid.Row"));
        Assert.Equal("0", SetterValue(needsYou, "Grid.Column"));
        Assert.Equal("2", SetterValue(needsYou, "Grid.ColumnSpan"));
    }

    [Fact]
    public void In_one_column_needs_you_comes_before_the_summary_tiles()
    {
        // After the first fix (run 50475063932) the one-column page put Needs you under the four tiles, below the fold at 1000x700.
        var grid = PageGrid(View());
        var summary = grid.Elements(Presentation + "ItemsControl").Single(e => (string?)e.Attribute("AutomationProperties.Name") == "Summary");
        var narrow = NarrowSetters(summary).ToList();

        Assert.Equal("2", SetterValue(narrow, "Grid.Row"));
        Assert.Equal("2", SetterValue(narrow, "Grid.ColumnSpan"));
        Assert.Equal(3, grid.Element(Presentation + "Grid.RowDefinitions")?.Elements().Count());
        Assert.Equal("{Binding HasGame, Converter={StaticResource BoolToVisibility}}", (string?)summary.Attribute("Visibility"));
    }

    [Fact]
    public void Wide_enough_for_two_columns_needs_you_gets_half_the_page()
    {
        var columns = PageGrid(View()).Element(Presentation + "Grid.ColumnDefinitions")!.Elements().Select(c => (string?)c.Attribute("Width"));

        Assert.Equal(new[] { "*", "*" }, columns);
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
