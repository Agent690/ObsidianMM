using System.Xml.Linq;

namespace ObsidianMM.Integration.Tests;

public sealed class NexusDownloadsXamlTests
{
    private static readonly XNamespace Wpf = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";

    [Fact]
    public void The_nexus_page_shows_the_key_state_and_a_browser_action()
    {
        var view = ReadView("NexusView.xaml");
        Assert.Contains(view.Descendants(), element => (string?)element.Attribute("Text") == "{Binding AccountStateText}");
        Assert.Contains(view.Descendants(Wpf + "Button"), element => (string?)element.Attribute("Command") == "{Binding BrowseNexusCommand}");
    }

    [Fact]
    public void A_download_shows_real_progress_and_its_recorded_issue()
    {
        var queue = ReadView("DownloadsView.xaml").Descendants(Wpf + "ItemsControl")
            .Single(element => (string?)element.Attribute("ItemsSource") == "{Binding Queue}");
        var progress = Assert.Single(queue.Descendants(Wpf + "ProgressBar"));
        Assert.Equal("{Binding ProgressPercent, Mode=OneWay}", (string?)progress.Attribute("Value"));
        Assert.Equal("{Binding IsProgressIndeterminate}", (string?)progress.Attribute("IsIndeterminate"));
        Assert.Contains(queue.Descendants(Wpf + "TextBlock"), element => (string?)element.Attribute("Text") == "{Binding IssueText}");
    }

    private static XDocument ReadView(string name)
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            var path = Path.Combine(folder.FullName, "src", "ObsidianMM.Desktop", "Views", name);
            if (File.Exists(path))
            {
                return XDocument.Load(path);
            }
        }

        throw new InvalidOperationException($"{name} was not found.");
    }
}
