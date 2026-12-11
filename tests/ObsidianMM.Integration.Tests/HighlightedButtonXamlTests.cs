using System.Xml.Linq;

namespace ObsidianMM.Integration.Tests;

/// <summary>
/// One main button per screen (combined design rules). AccentButton is filled with the primary colour too, so on screen
/// it counts as a main button. Found in a sweep after the owner's build 14 screenshot.
/// </summary>
public class HighlightedButtonXamlTests
{
    private static readonly XNamespace Presentation = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";

    private static XDocument View(string name) =>
        XDocument.Load(Path.Combine(FindRepositoryRoot(), "src", "ObsidianMM.Desktop", "Views", name));

    private static bool Highlighted(XElement button) =>
        (string?)button.Attribute("Style") is "{StaticResource PrimaryButton}" or "{StaticResource AccentButton}";

    [Fact]
    public void Download_rows_never_highlight_their_buttons()
    {
        // Every finished download and found archive had its own filled "Check in My Mods": ten rows, ten main buttons.
        var inRows = View("DownloadsView.xaml").Descendants(Presentation + "DataTemplate").SelectMany(t => t.Descendants(Presentation + "Button"));

        Assert.DoesNotContain(inRows, Highlighted);
    }

    [Fact]
    public void Back_up_saves_now_is_the_main_button_only_while_no_restore_waits()
    {
        var backups = View("BackupsView.xaml").Descendants(Presentation + "Button")
            .Where(b => (string?)b.Attribute("Command") == "{Binding BackUpCommand}").ToList();

        Assert.Equal(2, backups.Count);
        var main = Assert.Single(backups, Highlighted);
        Assert.Equal("{StaticResource PrimaryButton}", (string?)main.Attribute("Style"));
        Assert.Equal("{Binding HasPreview, Converter={StaticResource InverseBoolToVisibility}}", (string?)main.Attribute("Visibility"));
        var quiet = Assert.Single(backups, b => !Highlighted(b));
        Assert.Equal("{StaticResource SubtleButton}", (string?)quiet.Attribute("Style"));
        Assert.Equal("{Binding HasPreview, Converter={StaticResource BoolToVisibility}}", (string?)quiet.Attribute("Visibility"));
    }

    [Fact]
    public void The_right_panel_says_needs_you_like_the_overview()
    {
        var shell = XDocument.Load(Path.Combine(FindRepositoryRoot(), "src", "ObsidianMM.Desktop", "MainWindow.xaml"));
        var panel = Assert.Single(shell.Descendants(Presentation + "Border"), b => (string?)b.Attribute("AutomationProperties.Name") == "Needs you");

        Assert.Equal("{Binding NeedsYouTitle}", (string?)panel.Descendants(Presentation + "TextBlock").First().Attribute("Text"));
        Assert.DoesNotContain(shell.Descendants(Presentation + "TextBlock"), t => (string?)t.Attribute("Text") == "Quick actions");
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
