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

    [Theory]
    [InlineData("DownloadLinkCommand", false)]
    [InlineData("ConfirmExternalLinkCommand", true)]
    public void A_download_action_is_primary_only_in_its_connected_state(string command, bool hasExternalLink)
    {
        var view = ReadView("NexusView.xaml");
        var button = Assert.Single(view.Descendants(Wpf + "Button"), b => (string?)b.Attribute("Command") == $"{{Binding {command}}}");
        Assert.Equal("{StaticResource SubtleButton}", (string?)button.Attribute("Style"));

        var xaml = (XNamespace)"http://schemas.microsoft.com/winfx/2006/xaml";
        var name = (string?)button.Attribute(xaml + "Name");
        Assert.NotNull(name);
        var setter = Assert.Single(view.Descendants(Wpf + "Setter"), e =>
            (string?)e.Attribute("TargetName") == name && (string?)e.Attribute("Property") == "Style");
        Assert.Equal("{StaticResource PrimaryButton}", (string?)setter.Attribute("Value"));
        var conditions = setter.Parent!.Element(Wpf + "MultiDataTrigger.Conditions")!.Elements().ToArray();
        Assert.Equal(2, conditions.Length);
        Assert.Contains(conditions, e => (string?)e.Attribute("Binding") == "{Binding IsConnected}" && (string?)e.Attribute("Value") == "True");
        Assert.Contains(conditions, e => (string?)e.Attribute("Binding") == "{Binding HasExternalLink}"
            && (string?)e.Attribute("Value") == (hasExternalLink ? "True" : "False"));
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
