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
