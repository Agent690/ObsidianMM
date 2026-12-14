using System.Xml.Linq;

namespace ObsidianMM.Integration.Tests;

/// <summary>
/// My Mods in the Original Glass look under the combined rules: an icon beside each section heading. Layout only: the
/// owner chose on 2026-12-13 to keep every button's highlighting as it is, so the button styles are pinned here.
/// </summary>
public class MyModsGlassXamlTests
{
    private static readonly XNamespace Presentation = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";

    private static XDocument View() =>
        XDocument.Load(Path.Combine(FindRepositoryRoot(), "src", "ObsidianMM.Desktop", "Views", "MyModsView.xaml"));

    [Theory]
    [InlineData("Game verification")]
    [InlineData("Installed mods")]
    [InlineData("{Binding ReportTitle}")]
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
            "A mod I installed worked in game={StaticResource SubtleButton}",
            "Apply={StaticResource AccentButton}",
            "Cancel={StaticResource SubtleButton}",
            "Cancel={StaticResource SubtleButton}",
            "Check a mod archive…={StaticResource AccentButton}",
            "Check compatibility={StaticResource SubtleButton}",
            "Check files={StaticResource SubtleButton}",
            "Check for updates={StaticResource SubtleButton}",
            "Clear selection={StaticResource LinkButton}",
            "Close={StaticResource SubtleButton}",
            "Disable selected={StaticResource SubtleButton}",
            "Discard preview={StaticResource SubtleButton}",
            "Doesn't work in game={StaticResource SubtleButton}",
            "Enable selected={StaticResource SubtleButton}",
            "It works in game={StaticResource SubtleButton}",
            "Preview install={StaticResource AccentButton}",
            "Preview the verification check={StaticResource AccentButton}",
            "Remove verification={StaticResource SubtleButton}",
            "Repair all={StaticResource SubtleButton}",
            "Run the check={StaticResource AccentButton}",
            "Uninstall selected={StaticResource DangerButton}",
            "Uninstall={StaticResource DangerButton}",
            "{Binding InstallButtonText}={StaticResource AccentButton}",
            "{Binding RowActionText}={StaticResource SubtleButton}",
            "{Binding UndoText}={StaticResource SubtleButton}",
            "{Binding VanillaButtonText}={StaticResource SubtleButton}",
        }, styles);
        Assert.DoesNotContain(view.Descendants(Presentation + "Setter"), s => (string?)s.Attribute("Property") == "Style");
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
