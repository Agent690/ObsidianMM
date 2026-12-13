using System.Xml.Linq;

namespace ObsidianMM.Integration.Tests;

/// <summary>
/// Downloads in the Original Glass look (10_Downloads.png) under the combined rules: section headings with an icon and a
/// count, found archives as a table, and paths in monospace. Layout only: the owner reverted #177 on 2026-12-12 and chose
/// to keep every button's highlighting as it is, so the button styles are pinned here.
/// </summary>
public class DownloadsGlassXamlTests
{
    private static readonly XNamespace Presentation = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";

    private static XDocument View() =>
        XDocument.Load(Path.Combine(FindRepositoryRoot(), "src", "ObsidianMM.Desktop", "Views", "DownloadsView.xaml"));

    [Theory]
    [InlineData("{Binding QueueTitle}")]
    [InlineData("{Binding FoundTitle}")]
    [InlineData("Watched folders")]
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
    public void Found_archives_are_a_table_with_a_header_row()
    {
        var view = View();
        var header = Assert.Single(view.Descendants(Presentation + "Border"), b => (string?)b.Attribute("Style") == "{StaticResource TableHeaderRow}");
        Assert.Equal(new[] { "Archive", "Details" }, header.Descendants(Presentation + "TextBlock").Select(t => (string?)t.Attribute("Text")).ToArray());
        Assert.Equal("{Binding HasFound, Converter={StaticResource BoolToVisibility}}", (string?)header.Attribute("Visibility"));

        var template = view.Descendants(Presentation + "DataTemplate").Single(t => (string?)t.Attribute("DataType") == "{x:Type vm:FoundArchiveRow}");
        Assert.Equal("{StaticResource TableRow}", (string?)template.Elements().Single().Attribute("Style"));
    }

    [Fact]
    public void Watched_folder_paths_use_the_monospace_style() =>
        Assert.Equal("{StaticResource MonoText}",
            (string?)View().Descendants(Presentation + "TextBlock").Single(t => (string?)t.Attribute("Text") == "{Binding Path}").Attribute("Style"));

    [Fact]
    public void Every_button_keeps_its_style()
    {
        // Owner decision (2026-12-12): highlighted buttons stay where they were.
        var styles = View().Descendants(Presentation + "Button")
            .Select(b => $"{(string?)b.Attribute("Content")}={(string?)b.Attribute("Style")}").OrderBy(s => s, StringComparer.Ordinal).ToArray();

        Assert.Equal(new[]
        {
            "Add folder…={StaticResource SubtleButton}",
            "Cancel={StaticResource SubtleButton}",
            "Check in My Mods={StaticResource AccentButton}",
            "Check in My Mods={StaticResource PrimaryButton}",
            "Dismiss={StaticResource SubtleButton}",
            "Retry={StaticResource SubtleButton}",
            "Scan now={StaticResource SubtleButton}",
            "Stop watching…={StaticResource SubtleButton}",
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
