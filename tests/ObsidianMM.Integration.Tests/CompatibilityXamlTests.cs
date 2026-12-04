using System.Xml.Linq;

namespace ObsidianMM.Integration.Tests;

/// <summary>The compatibility check in My Mods: the button, the level on each row, the checks in the details, this PC, and
/// "Doesn't work in game"; and the compatibility line in the Safety confirmation.</summary>
public class CompatibilityXamlTests
{
    private static readonly XNamespace Presentation = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";

    private static string Read(params string[] parts) =>
        File.ReadAllText(Path.Combine([FindRepositoryRoot(), "src", "ObsidianMM.Desktop", .. parts]));

    private static XDocument MyMods() => XDocument.Parse(Read("Views", "MyModsView.xaml"));

    [Fact]
    public void My_mods_has_a_check_compatibility_button_with_its_summary()
    {
        var doc = MyMods();

        var button = Assert.Single(doc.Descendants(Presentation + "Button"), b => (string?)b.Attribute("Command") == "{Binding CheckCompatibilityCommand}");
        Assert.Equal("Check compatibility", (string?)button.Attribute("Content"));
        Assert.Single(doc.Descendants(Presentation + "TextBlock"), t => (string?)t.Attribute("Text") == "{Binding CompatibilitySummary}");
        Assert.Single(doc.Descendants(Presentation + "ItemsControl"), i => (string?)i.Attribute("ItemsSource") == "{Binding SystemChecks}");
    }

    [Fact]
    public void Each_row_shows_its_compatibility_level_as_a_status_pill()
    {
        var pills = MyMods().Descendants().Where(e => e.Name.LocalName == "StatusPill"
            && (string?)e.Attribute("Kind") == "{Binding CompatibilityKind}" && (string?)e.Attribute("Text") == "{Binding CompatibilityLabel}").ToList();

        Assert.NotEmpty(pills);
    }

    [Fact]
    public void The_details_list_every_compatibility_check()
    {
        Assert.Single(MyMods().Descendants(Presentation + "ItemsControl"), i => (string?)i.Attribute("ItemsSource") == "{Binding DetailsCompatibility}");
    }

    [Theory]
    [InlineData("Button")]
    [InlineData("MenuItem")]
    public void Doesnt_work_in_game_is_offered_next_to_it_works(string element)
    {
        var item = Assert.Single(MyMods().Descendants(Presentation + element), e => (string?)e.Attribute("Command") == "{Binding BrokenCommand}");
        var label = (string?)item.Attribute(element == "Button" ? "Content" : "Header");

        Assert.Equal("Doesn't work in game", label);
    }

    [Fact]
    public void The_safety_confirmation_shows_the_compatibility_line()
    {
        var template = XDocument.Parse(Read("Themes", "Controls.xaml")).Descendants(Presentation + "DataTemplate")
            .Single(t => (string?)t.Attribute("DataType") == "{x:Type vm:SafetyConfirmation}").ToString(SaveOptions.DisableFormatting);

        Assert.Contains("Text=\"{Binding Compatibility}\"", template, StringComparison.Ordinal);
        Assert.Contains("Text=\"Compatibility\"", template, StringComparison.Ordinal);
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
