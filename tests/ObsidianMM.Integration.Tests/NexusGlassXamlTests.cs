using System.Xml.Linq;

namespace ObsidianMM.Integration.Tests;

/// <summary>
/// Nexus in the Original Glass look under the combined rules: an icon beside each section heading. Layout only: the
/// owner chose on 2026-12-13 to keep every button's highlighting as it is, so the button styles, including the ones the
/// page's triggers switch to, are pinned here.
/// </summary>
public class NexusGlassXamlTests
{
    private static readonly XNamespace Presentation = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";

    private static XDocument View() =>
        XDocument.Load(Path.Combine(FindRepositoryRoot(), "src", "ObsidianMM.Desktop", "Views", "NexusView.xaml"));

    [Theory]
    [InlineData("Account")]
    [InlineData("Download")]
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
    public void Every_button_keeps_its_style()
    {
        // Owner decision (2026-12-13): highlighted buttons stay where they were.
        var view = View();
        var styles = view.Descendants(Presentation + "Button")
            .Select(b => $"{(string?)b.Attribute("Content")}={(string?)b.Attribute("Style")}").OrderBy(s => s, StringComparer.Ordinal).ToArray();

        Assert.Equal(new[]
        {
            "Add to queue={StaticResource SubtleButton}",
            "Browse Nexus Mods={StaticResource SubtleButton}",
            "Check and save key={StaticResource PrimaryButton}",
            "Check it in My Mods={StaticResource AccentButton}",
            "Check saved key={StaticResource SubtleButton}",
            "Confirm external download={StaticResource SubtleButton}",
            "Dismiss={StaticResource SubtleButton}",
            "Open Downloads={StaticResource SubtleButton}",
            "Open the mod page in your browser={StaticResource SubtleButton}",
            "Remove saved key={StaticResource SubtleButton}",
        }, styles);

        var switched = view.Descendants(Presentation + "Setter")
            .Where(s => (string?)s.Attribute("Property") == "Style")
            .Select(s => $"{(string?)s.Attribute("TargetName")}={(string?)s.Attribute("Value")}").OrderBy(s => s, StringComparer.Ordinal).ToArray();
        Assert.Equal(new[] { "ConfirmExternalDownload={StaticResource PrimaryButton}", "QueueDownload={StaticResource PrimaryButton}" }, switched);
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
