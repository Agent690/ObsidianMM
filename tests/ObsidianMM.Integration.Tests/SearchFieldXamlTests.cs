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
        var box = Assert.Single(Load("Views", "MyModsView.xaml").Descendants(), e => e.Name.LocalName == "SearchBox");

        Assert.Equal("Search installed mods…", (string?)box.Attribute("Placeholder"));
        Assert.Equal("Ctrl+F", (string?)box.Attribute("Shortcut"));
        Assert.Equal("{Binding SearchText, UpdateSourceTrigger=PropertyChanged}", (string?)box.Attribute("Text"));
    }

    [Fact]
    public void Every_static_resource_in_the_control_library_is_defined_above_its_use()
    {
        // WPF resolves StaticResource while loading, top to bottom: a key defined further down fails at runtime, which
        // XAML-reading tests do not see. The packaged app's measurement run caught one (run 50027678128).
        var path = Path.Combine(FindRepositoryRoot(), "src", "ObsidianMM.Desktop", "Themes", "Controls.xaml");
        var lines = File.ReadAllLines(path);
        var defined = new HashSet<string>(StringComparer.Ordinal);
        var problems = new List<string>();
        for (var i = 0; i < lines.Length; i++)
        {
            foreach (System.Text.RegularExpressions.Match use in System.Text.RegularExpressions.Regex.Matches(lines[i], @"\{StaticResource ([A-Za-z0-9_]+)\}"))
            {
                if (!defined.Contains(use.Groups[1].Value) && Array.FindIndex(lines, l => l.Contains($"x:Key=\"{use.Groups[1].Value}\"", StringComparison.Ordinal)) > i)
                {
                    problems.Add($"line {i + 1}: {use.Groups[1].Value} is defined below its use");
                }
            }

            foreach (System.Text.RegularExpressions.Match key in System.Text.RegularExpressions.Regex.Matches(lines[i], @"x:Key=""([A-Za-z0-9_]+)"""))
            {
                defined.Add(key.Groups[1].Value);
            }
        }

        Assert.Empty(problems);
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
