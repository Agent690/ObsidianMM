using System.Xml.Linq;

namespace ObsidianMM.Integration.Tests;

/// <summary>
/// Original Glass kit #22 (notification): the result of an action shows in a small panel with an info icon, read out
/// politely by screen readers, and hidden when there is nothing to say. Reads Themes/Controls.xaml and the views.
/// </summary>
public class NoticeXamlTests
{
    private static readonly XNamespace Presentation = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly XNamespace Xaml = "http://schemas.microsoft.com/winfx/2006/xaml";

    private static XDocument Load(params string[] parts) =>
        XDocument.Load(Path.Combine([FindRepositoryRoot(), "src", "ObsidianMM.Desktop", .. parts]));

    [Fact]
    public void A_notice_has_an_icon_polite_wrapping_text_and_hides_when_empty()
    {
        var style = Load("Themes", "Controls.xaml").Descendants(Presentation + "Style")
            .SingleOrDefault(s => (string?)s.Attribute("TargetType") == "ctl:Notice" && s.Attribute(Xaml + "Key") is null)
            ?? throw new Xunit.Sdk.XunitException("No implicit style for ctl:Notice in Controls.xaml");
        var texts = style.Descendants(Presentation + "TextBlock").ToList();

        Assert.Contains(texts, t => (string?)t.Attribute("Text") == "\uE946");
        var message = Assert.Single(texts, t => (string?)t.Attribute("Text") == "{TemplateBinding Text}");
        Assert.Equal("Wrap", (string?)message.Attribute("TextWrapping"));
        Assert.Equal("Polite", (string?)message.Attribute("AutomationProperties.LiveSetting"));

        var hides = style.Descendants(Presentation + "Trigger").Where(t => (string?)t.Attribute("Property") == "Text").ToList();
        Assert.Contains(hides, t => (string?)t.Attribute("Value") == string.Empty);
        Assert.Contains(hides, t => (string?)t.Attribute("Value") == "{x:Null}");
    }

    [Theory]
    [InlineData("ProfilesView.xaml", "{Binding StatusText}")]
    [InlineData("NexusView.xaml", "{Binding StatusText}")]
    [InlineData("DownloadsView.xaml", "{Binding StatusText}")]
    [InlineData("BackupsView.xaml", "{Binding StatusText}")]
    [InlineData("GamesView.xaml", "{Binding StatusMessage}")]
    [InlineData("SettingsView.xaml", "{Binding StatusMessage}")]
    public void Action_results_use_the_notice(string view, string binding)
    {
        var doc = Load("Views", view);

        Assert.Single(doc.Descendants(), e => e.Name.LocalName == "Notice" && (string?)e.Attribute("Text") == binding);
        Assert.DoesNotContain(doc.Descendants(Presentation + "TextBlock"), t => (string?)t.Attribute("Text") == binding);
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
