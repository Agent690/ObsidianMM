using System.Xml.Linq;

namespace ObsidianMM.Integration.Tests;

/// <summary>
/// Diagnostics in the Original Glass look (13_Diagnostics.png) under the combined rules: section headings with an icon,
/// the real number of findings, and storage as a table. No health score, no "Clean" claims. Layout only: the owner chose
/// on 2026-12-13 to keep every button's highlighting as it is, so the button styles are pinned here.
/// </summary>
public class DiagnosticsGlassXamlTests
{
    private static readonly XNamespace Presentation = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";

    private static XDocument View() =>
        XDocument.Load(Path.Combine(FindRepositoryRoot(), "src", "ObsidianMM.Desktop", "Views", "DiagnosticsView.xaml"));

    [Theory]
    [InlineData("Check and launch")]
    [InlineData("{Binding DoctorTitle}")]
    [InlineData("Mod recovery")]
    [InlineData("Storage")]
    [InlineData("Log")]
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
    public void Storage_is_a_table_with_a_header_row()
    {
        var view = View();
        var header = Assert.Single(view.Descendants(Presentation + "Border"), b => (string?)b.Attribute("Style") == "{StaticResource TableHeaderRow}");
        Assert.Equal(new[] { "Location", "Size" }, header.Descendants(Presentation + "TextBlock").Select(t => (string?)t.Attribute("Text")).ToArray());
        Assert.Equal("{Binding HasStorage, Converter={StaticResource BoolToVisibility}}", (string?)header.Attribute("Visibility"));

        var list = view.Descendants(Presentation + "ItemsControl").Single(i => (string?)i.Attribute("ItemsSource") == "{Binding StorageRows}");
        var row = list.Descendants(Presentation + "DataTemplate").Single().Elements().Single();
        Assert.Equal("{StaticResource TableRow}", (string?)row.Attribute("Style"));
        Assert.Contains(row.Descendants(Presentation + "TextBlock"), t => (string?)t.Attribute("Text") == "{Binding Size}");
        Assert.Contains(row.Descendants(Presentation + "TextBlock"), t => (string?)t.Attribute("Text") == "{Binding Explanation}");
    }

    [Fact]
    public void Every_button_keeps_its_style()
    {
        // Owner decision (2026-12-13): highlighted buttons stay where they were.
        var styles = View().Descendants(Presentation + "Button")
            .Select(b => $"{(string?)b.Attribute("Content")}={(string?)b.Attribute("Style")}").OrderBy(s => s, StringComparer.Ordinal).ToArray();

        Assert.Equal(new[]
        {
            "Cancel={StaticResource SubtleButton}",
            "Check and launch the game={StaticResource AccentButton}",
            "Measure={StaticResource SubtleButton}",
            "Open log folder={StaticResource SubtleButton}",
            "Refresh={StaticResource SubtleButton}",
            "Retry mod recovery={StaticResource SubtleButton}",
            "Review unused archives…={StaticResource SubtleButton}",
            "Run checks={StaticResource SubtleButton}",
            "Save a report…={StaticResource SubtleButton}",
            "{Binding ActLabel}={StaticResource SubtleButton}",
            "{Binding RemoveText}={StaticResource DangerButton}",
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
