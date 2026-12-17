using System.Xml.Linq;

namespace ObsidianMM.Integration.Tests;

/// <summary>
/// Original Glass kit #06: the search field has a placeholder, a search icon, a clear button and its shortcut, and
/// My Mods uses it. Reads Themes/Controls.xaml and Views/MyModsView.xaml.
/// </summary>
public class SearchFieldXamlTests
{
    private static readonly XNamespace Presentation = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly XNamespace Xaml = "http://schemas.microsoft.com/winfx/2006/xaml";

    private static XDocument Load(params string[] parts) =>
        XDocument.Load(Path.Combine([FindRepositoryRoot(), "src", "ObsidianMM.Desktop", .. parts]));

    private static XElement SearchBoxStyle() =>
        Load("Themes", "Controls.xaml").Descendants(Presentation + "Style")
            .SingleOrDefault(s => (string?)s.Attribute("TargetType") == "ctl:SearchBox" && s.Attribute(Xaml + "Key") is null)
        ?? throw new Xunit.Sdk.XunitException("No implicit style for ctl:SearchBox in Controls.xaml");

    [Fact]
    public void The_search_box_shows_an_icon_a_placeholder_a_clear_button_and_its_shortcut()
    {
        var style = SearchBoxStyle();
        var texts = style.Descendants(Presentation + "TextBlock").ToList();

        Assert.Contains(texts, t => (string?)t.Attribute("Text") == "&#xE721;" || (string?)t.Attribute("Text") == "\uE721");
        Assert.Contains(texts, t => ((string?)t.Attribute("Text") ?? string.Empty).Contains("Placeholder", StringComparison.Ordinal));
        Assert.Contains(texts, t => ((string?)t.Attribute("Text") ?? string.Empty).Contains("Shortcut", StringComparison.Ordinal));

        var clear = Assert.Single(style.Descendants(Presentation + "Button"));
        Assert.Equal("{x:Static ctl:SearchBox.ClearCommand}", (string?)clear.Attribute("Command"));
        Assert.Equal("Clear search", (string?)clear.Attribute("AutomationProperties.Name"));

        // The placeholder and the shortcut hide once there is text; the clear button shows instead.
        Assert.Contains(style.Descendants(Presentation + "Trigger"), t => (string?)t.Attribute("Property") == "Text");
        Assert.Contains(style.Descendants(Presentation + "Trigger"), t => (string?)t.Attribute("Property") == "IsKeyboardFocused");
    }

    [Fact]
    public void My_mods_uses_the_search_box_with_ctrl_f()
    {
        var box = Assert.Single(Load("Views", "MyModsView.xaml").Descendants().Where(e => e.Name.LocalName == "SearchBox"));

        Assert.Equal("Search installed mods…", (string?)box.Attribute("Placeholder"));
        Assert.Equal("Ctrl+F", (string?)box.Attribute("Shortcut"));
        Assert.Equal("{Binding SearchText, UpdateSourceTrigger=PropertyChanged}", (string?)box.Attribute("Text"));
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
