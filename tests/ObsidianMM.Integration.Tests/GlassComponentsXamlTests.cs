using System.Xml.Linq;

namespace ObsidianMM.Integration.Tests;

/// <summary>
/// Original Glass kit components (05_Component_References) that the app uses but had left on the Windows defaults:
/// tooltips (#21) and sliders (#05). Both must follow the theme brushes, keep text at 14 or more (Violet rule), and
/// show hover, focus and disabled states. Reads Themes/Controls.xaml.
/// </summary>
public class GlassComponentsXamlTests
{
    private static readonly XNamespace Presentation = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly XNamespace Xaml = "http://schemas.microsoft.com/winfx/2006/xaml";

    private static XElement ImplicitStyle(string targetType)
    {
        var path = Path.Combine(FindRepositoryRoot(), "src", "ObsidianMM.Desktop", "Themes", "Controls.xaml");
        return XDocument.Load(path).Descendants(Presentation + "Style")
            .SingleOrDefault(s => (string?)s.Attribute("TargetType") == targetType && s.Attribute(Xaml + "Key") is null)
            ?? throw new Xunit.Sdk.XunitException($"No implicit style for {targetType} in Controls.xaml");
    }

    private static string? Setter(XElement style, string property) =>
        (string?)style.Elements(Presentation + "Setter").SingleOrDefault(s => (string?)s.Attribute("Property") == property)?.Attribute("Value");

    private static List<string> TriggerProperties(XElement style) =>
        style.Descendants(Presentation + "Trigger").Select(t => (string?)t.Attribute("Property") ?? string.Empty).ToList();

    [Fact]
    public void Tooltips_follow_the_theme()
    {
        var style = ImplicitStyle("ToolTip");

        Assert.Equal("{DynamicResource ElevatedBrush}", Setter(style, "Background"));
        Assert.Equal("{DynamicResource TextPrimaryBrush}", Setter(style, "Foreground"));
        Assert.Equal("{DynamicResource ControlBorderBrush}", Setter(style, "BorderBrush"));
        Assert.True(double.Parse(Setter(style, "FontSize")!, System.Globalization.CultureInfo.InvariantCulture) >= 14);
        Assert.NotNull(Setter(style, "MaxWidth"));

        // Our own template, so no Windows chrome is drawn, and long text wraps instead of running off screen.
        var template = style.Descendants(Presentation + "ControlTemplate").Single();
        Assert.Contains(template.Descendants(Presentation + "ContentPresenter"), _ => true);
        Assert.Contains(style.Descendants(Presentation + "Style"), s => (string?)s.Attribute("TargetType") == "TextBlock"
            && Setter(s, "TextWrapping") == "Wrap");
    }

    [Fact]
    public void Sliders_follow_the_theme_and_show_their_states()
    {
        var style = ImplicitStyle("Slider");
        var template = style.Descendants(Presentation + "ControlTemplate").First(t => (string?)t.Attribute("TargetType") == "Slider");

        // The parts WPF needs to drag, click and use arrow keys.
        Assert.Contains(template.Descendants(Presentation + "Track"), t => (string?)t.Attribute(Xaml + "Name") == "PART_Track");
        Assert.Contains(template.Descendants(Presentation + "Thumb"), _ => true);

        // The filled part uses the forward-action colour; the rest of the rail is the quiet elevated surface.
        var xaml = style.ToString();
        Assert.Contains("{DynamicResource PrimaryActionBrush}", xaml, StringComparison.Ordinal);
        Assert.Contains("{DynamicResource ElevatedBrush}", xaml, StringComparison.Ordinal);

        var triggers = TriggerProperties(style);
        Assert.Contains("IsMouseOver", triggers);
        Assert.Contains("IsKeyboardFocused", triggers);
        Assert.Contains("IsEnabled", triggers);
        Assert.Contains("IsDragging", triggers);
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
