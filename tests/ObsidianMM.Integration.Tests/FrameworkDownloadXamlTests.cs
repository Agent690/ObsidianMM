using System.Xml.Linq;

namespace ObsidianMM.Integration.Tests;

/// <summary>Frameworks page: Download…, the release list and Download and check sit on each framework card.</summary>
public class FrameworkDownloadXamlTests
{
    private static readonly XNamespace Presentation = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";

    private static XDocument View() => XDocument.Parse(File.ReadAllText(Path.Combine(FindRepositoryRoot(), "src", "ObsidianMM.Desktop", "Views", "FrameworksView.xaml")));

    [Theory]
    [InlineData("{Binding ShowReleasesCommand}", "Download…")]
    [InlineData("{Binding DownloadCommand}", "Download and check")]
    public void Each_framework_card_has_its_download_buttons(string command, string label)
    {
        var button = Assert.Single(View().Descendants(Presentation + "Button"), b => (string?)b.Attribute("Command") == command);

        Assert.Equal(label, (string?)button.Attribute("Content"));
    }

    // Owner's build 14 screenshot: two purple buttons, and Download… still showing beside an open release list.

    [Fact]
    public void Check_a_framework_archive_is_the_one_primary_action()
    {
        var highlighted = View().Descendants(Presentation + "Button")
            .Where(b => (string?)b.Attribute("Style") is "{StaticResource PrimaryButton}" or "{StaticResource AccentButton}").ToList();

        var only = Assert.Single(highlighted);
        Assert.Equal("{Binding InstallFromArchiveCommand}", (string?)only.Attribute("Command"));
        Assert.Equal("{StaticResource SubtleButton}",
            (string?)View().Descendants(Presentation + "Button").Single(b => (string?)b.Attribute("Command") == "{Binding DownloadCommand}").Attribute("Style"));
    }

    [Fact]
    public void The_release_list_explains_what_a_download_does()
    {
        var note = Assert.Single(View().Descendants(Presentation + "TextBlock"), t => (string?)t.Attribute("Text") == "{Binding ReleasesNote}");

        Assert.Equal("{Binding HasReleases, Converter={StaticResource BoolToVisibility}}", (string?)note.Attribute("Visibility"));
    }

    [Fact]
    public void Download_hides_once_the_release_list_is_showing()
    {
        var download = View().Descendants(Presentation + "Button").Single(b => (string?)b.Attribute("Command") == "{Binding ShowReleasesCommand}");

        Assert.Equal("{Binding HasReleases, Converter={StaticResource InverseBoolToVisibility}}", (string?)download.Attribute("Visibility"));
    }

    [Fact]
    public void The_release_list_and_the_status_are_shown()
    {
        var doc = View();

        var list = Assert.Single(doc.Descendants(Presentation + "ComboBox"), c => (string?)c.Attribute("ItemsSource") == "{Binding Releases}");
        Assert.Equal("{Binding SelectedRelease, Mode=TwoWay}", (string?)list.Attribute("SelectedItem"));
        Assert.Single(doc.Descendants(Presentation + "TextBlock"), t => (string?)t.Attribute("Text") == "{Binding DownloadStatus}");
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
