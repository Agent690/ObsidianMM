using System.Globalization;
using System.Xml.Linq;

namespace ObsidianMM.Integration.Tests;

/// <summary>
/// UI audit of 2026-12-03: type sizes that keep headings above captions, a sidebar that never squeezes its items, the
/// mod details card that holds its own file list, dark drop-down lists and a log that wraps. Reads the XAML sources.
/// </summary>
public class UiAuditXamlTests
{
    private static readonly XNamespace Presentation = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly XNamespace Xaml = "http://schemas.microsoft.com/winfx/2006/xaml";

    private static string Read(params string[] parts) =>
        File.ReadAllText(Path.Combine([FindRepositoryRoot(), "src", "ObsidianMM.Desktop", .. parts]));

    private static double StyleFontSize(XDocument controls, string key) =>
        double.Parse(controls.Descendants(Presentation + "Style")
            .Single(s => (string?)s.Attribute(Xaml + "Key") == key)
            .Elements(Presentation + "Setter")
            .Single(s => (string?)s.Attribute("Property") == "FontSize")
            .Attribute("Value")!.Value, CultureInfo.InvariantCulture);

    [Fact]
    public void Text_sizes_keep_titles_above_body_and_body_above_captions()
    {
        var controls = XDocument.Parse(Read("Themes", "Controls.xaml"));

        var caption = StyleFontSize(controls, "CaptionText");
        var body = StyleFontSize(controls, "BodyText");
        var section = StyleFontSize(controls, "SectionTitleText");
        var page = StyleFontSize(controls, "PageTitleText");

        Assert.True(caption >= 14, $"Captions are {caption}");
        Assert.True(body > caption, $"Body {body} is not larger than captions {caption}");
        Assert.True(section > caption, $"Section titles {section} are not larger than captions {caption}");
        Assert.True(page >= 26, $"Page titles are {page}");
    }

    [Fact]
    public void The_window_text_matches_the_body_text()
    {
        var controls = XDocument.Parse(Read("Themes", "Controls.xaml"));
        var window = XDocument.Parse(Read("MainWindow.xaml")).Root!;

        Assert.Equal(StyleFontSize(controls, "BodyText"), double.Parse(window.Attribute("FontSize")!.Value, CultureInfo.InvariantCulture));
    }

    [Theory]
    [InlineData("ScrollViewer.CanContentScroll", "False")]
    [InlineData("VirtualizingPanel.IsVirtualizing", "False")]
    public void The_sidebar_scrolls_smoothly_and_never_squeezes_its_items(string property, string value) =>
        Assert.Contains(XDocument.Parse(Read("Themes", "Controls.xaml")).Descendants(Presentation + "Style")
                .Single(s => (string?)s.Attribute(Xaml + "Key") == "NavList")
                .Elements(Presentation + "Setter"),
            s => (string?)s.Attribute("Property") == property && (string?)s.Attribute("Value") == value);

    [Fact]
    public void The_mod_details_card_holds_its_file_list()
    {
        var view = XDocument.Parse(Read("Views", "MyModsView.xaml"));
        var card = view.Descendants().Single(e => (string?)e.Attribute("AutomationProperties.Name") == "Mod details");

        Assert.Contains(card.Descendants(Presentation + "TextBlock"), t => (string?)t.Attribute("Text") == "Files in the game folder");
        Assert.Contains(card.Descendants(Presentation + "ItemsControl"), i => (string?)i.Attribute("ItemsSource") == "{Binding DetailsFiles}");
    }

    [Theory]
    [InlineData("ComboBox")]
    [InlineData("ComboBoxItem")]
    public void Drop_down_lists_have_a_dark_style(string type) =>
        Assert.Contains(XDocument.Parse(Read("Themes", "Controls.xaml")).Descendants(Presentation + "Style"),
            s => (string?)s.Attribute("TargetType") == type && s.Attribute(Xaml + "Key") is null);

    [Fact]
    public void The_log_wraps_long_lines()
    {
        var view = XDocument.Parse(Read("Views", "DiagnosticsView.xaml"));
        var log = view.Descendants(Presentation + "TextBox").Single(t => (string?)t.Attribute("Text") == "{Binding LogText, Mode=OneWay}");

        Assert.Equal("Wrap", (string?)log.Attribute("TextWrapping"));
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
