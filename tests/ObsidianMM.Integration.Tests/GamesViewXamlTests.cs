using System.Xml.Linq;

namespace ObsidianMM.Integration.Tests;

public sealed class GamesViewXamlTests
{
    private static readonly XNamespace Wpf = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";

    [Theory]
    [InlineData("{Binding Installed}")]
    [InlineData("{Binding Found}")]
    [InlineData("{Binding Rejected}")]
    public void Game_cards_truncate_paths_and_keep_the_full_path_available(string source)
    {
        var card = ReadView().Descendants(Wpf + "ItemsControl").Single(element => (string?)element.Attribute("ItemsSource") == source);
        var path = card.Descendants(Wpf + "TextBlock").Single(element => (string?)element.Attribute("Text") == "{Binding RootPath}");

        Assert.Equal("CharacterEllipsis", (string?)path.Attribute("TextTrimming"));
        Assert.Equal("{Binding RootPath}", (string?)path.Attribute("ToolTip"));
        Assert.Contains(card.Descendants(Wpf + "Button"), button => (string?)button.Attribute("Content") == "Copy path");
        Assert.Equal(source != "{Binding Rejected}", card.Descendants(Wpf + "Button").Any(button =>
            (string?)button.Attribute("Content") == "Open folder"));
    }

    // Design V2 Games (kit screen 02).

    [Fact]
    public void Scan_for_games_is_the_one_primary_button()
    {
        var primary = ReadView().Descendants(Wpf + "Button").Where(b => (string?)b.Attribute("Style") == "{StaticResource PrimaryButton}").ToList();

        Assert.Equal("Scan for games", (string?)Assert.Single(primary).Attribute("Content"));
    }

    [Fact]
    public void The_last_scan_sits_in_a_status_strip()
    {
        var strip = Assert.Single(ReadView().Descendants(Wpf + "Border"), b => (string?)b.Attribute("Style") == "{StaticResource StatusStrip}");

        Assert.Contains(strip.Descendants(Wpf + "TextBlock"), t => (string?)t.Attribute("Text") == "{Binding LastScanText}");
    }

    [Theory]
    [InlineData("{Binding YourGamesTitle}")]
    [InlineData("{Binding FoundTitle}")]
    [InlineData("{Binding RejectedTitle}")]
    public void Section_headings_show_their_counts(string binding)
    {
        var heading = Assert.Single(ReadView().Descendants(Wpf + "TextBlock"), t => (string?)t.Attribute("Text") == binding);

        Assert.Equal("Level2", (string?)heading.Attribute("AutomationProperties.HeadingLevel"));
        Assert.Equal("{StaticResource SectionTitleText}", (string?)heading.Attribute("Style"));
    }

    [Fact]
    public void Folder_paths_use_the_monospace_style()
    {
        var paths = ReadView().Descendants(Wpf + "TextBlock")
            .Where(t => (string?)t.Attribute("Text") is "{Binding RootPath}" or "{Binding NewRootPath}").ToList();

        Assert.Equal(4, paths.Count);
        Assert.All(paths, t => Assert.Equal("{StaticResource MonoText}", (string?)t.Attribute("Style")));
    }

    [Fact]
    public void Indeterminate_scan_progress_is_visible_only_while_scanning()
    {
        var progress = Assert.Single(ReadView().Descendants(Wpf + "ProgressBar"));
        Assert.Equal("True", (string?)progress.Attribute("IsIndeterminate"));
        Assert.Equal("{Binding IsScanning, Converter={StaticResource BoolToVisibility}}", (string?)progress.Attribute("Visibility"));
    }

    private static XDocument ReadView()
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            var path = Path.Combine(folder.FullName, "src", "ObsidianMM.Desktop", "Views", "GamesView.xaml");
            if (File.Exists(path))
            {
                return XDocument.Load(path);
            }
        }

        throw new InvalidOperationException("GamesView.xaml was not found.");
    }
}
