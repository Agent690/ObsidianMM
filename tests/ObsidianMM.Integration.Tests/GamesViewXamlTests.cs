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
