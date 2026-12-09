using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace ObsidianMM.Integration.Tests;

/// <summary>
/// Obsidian Glass V2, U01: the shared control library in Themes/Controls.xaml. Every control the blueprint lists exists
/// with its states (hover, pressed, focus, disabled, selected, error where they apply), the views use the named styles,
/// and the screenshot harness draws a gallery of them. Reads the XAML sources.
/// </summary>
public partial class ControlLibraryXamlTests
{
    private static readonly XNamespace Presentation = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly XNamespace Xaml = "http://schemas.microsoft.com/winfx/2006/xaml";

    private static string Read(params string[] parts) =>
        File.ReadAllText(Path.Combine([FindRepositoryRoot(), "src", "ObsidianMM.Desktop", .. parts]));

    private static XDocument Controls() => XDocument.Parse(Read("Themes", "Controls.xaml"));

    private static XElement KeyedStyle(string key) =>
        Controls().Descendants(Presentation + "Style").SingleOrDefault(s => (string?)s.Attribute(Xaml + "Key") == key)
        ?? throw new Xunit.Sdk.XunitException($"No style with x:Key=\"{key}\" in Controls.xaml");

    private static XElement ImplicitStyle(string targetType) =>
        Controls().Descendants(Presentation + "Style")
            .SingleOrDefault(s => (string?)s.Attribute("TargetType") == targetType && s.Attribute(Xaml + "Key") is null)
        ?? throw new Xunit.Sdk.XunitException($"No implicit style for {targetType} in Controls.xaml");

    private static IEnumerable<string> TriggerProperties(XElement style) =>
        style.Descendants(Presentation + "Trigger").Select(t => (string?)t.Attribute("Property") ?? string.Empty);

    private static bool HasFocusState(XElement style) =>
        style.Elements(Presentation + "Setter").Any(s => (string?)s.Attribute("Property") == "FocusVisualStyle")
        || TriggerProperties(style).Any(p => p is "IsKeyboardFocused" or "IsKeyboardFocusWithin")
        || (string?)style.Attribute("BasedOn") is { } basedOn && basedOn.Contains("SubtleButton", StringComparison.Ordinal);

    [Theory]
    [InlineData("PrimaryButton", "Button")]
    [InlineData("DangerButton", "Button")]
    [InlineData("IconButton", "Button")]
    [InlineData("RequiredBadge", "ContentControl")]
    [InlineData("SegmentedControl", "ListBox")]
    [InlineData("SegmentedItem", "ListBoxItem")]
    [InlineData("StatusStrip", "Border")] // Design V2 shared patterns (Violet Unified kit, Themes/Patterns.xaml)
    [InlineData("ActionBar", "Border")]
    [InlineData("StatTile", "Border")]
    [InlineData("StatNumberText", "TextBlock")]
    [InlineData("TableHeaderRow", "Border")]
    [InlineData("TableRow", "Border")]
    [InlineData("TableHeaderText", "TextBlock")]
    [InlineData("MonoText", "TextBlock")]
    [InlineData("KeyCap", "Border")]
    [InlineData("StepDot", "Border")]
    [InlineData("StepDotDone", "Border")]
    [InlineData("StepDotCurrent", "Border")]
    [InlineData("StepDotFailed", "Border")]
    [InlineData("GroupLabelText", "TextBlock")]
    public void Each_named_control_exists(string key, string targetType) =>
        Assert.Equal(targetType, (string?)KeyedStyle(key).Attribute("TargetType"));

    [Theory]
    [InlineData("InputTextBox")]
    [InlineData("InputPasswordBox")]
    public void Input_fields_are_outlined_with_the_control_border(string key) =>
        Assert.Equal("{DynamicResource ControlBorderBrush}", BorderBrushSetter(KeyedStyle(key)));

    [Fact]
    public void Combo_boxes_are_outlined_with_the_control_border() =>
        Assert.Equal("{DynamicResource ControlBorderBrush}", BorderBrushSetter(ImplicitStyle("ComboBox")));

    [Fact]
    public void The_action_bar_and_current_step_use_the_forward_action_colours()
    {
        // One forward action per screen: the action bar is outlined like a control, and the current step of a stepper
        // is filled like the primary button, so both read as "the way forward" in every theme.
        Assert.Equal("{DynamicResource ControlBorderBrush}", BorderBrushSetter(KeyedStyle("ActionBar")));
        Assert.Equal("{DynamicResource PrimaryActionBrush}", Setter(KeyedStyle("StepDotCurrent"), "Background"));
        Assert.Equal("{DynamicResource ErrorBrush}", BorderBrushSetter(KeyedStyle("StepDotFailed")));
    }

    [Fact]
    public void Every_brush_the_control_library_uses_exists_in_every_theme()
    {
        // A misspelt DynamicResource fails silently at run time (the control just draws nothing), so check the names.
        var service = File.ReadAllText(Path.Combine(FindRepositoryRoot(), "src", "ObsidianMM.Desktop", "Themes", "ThemeService.cs"));
        var built = new HashSet<string>(StringComparer.Ordinal);
        foreach (Match m in ThemeAddCalls().Matches(service))
        {
            built.Add(m.Groups["n"].Value + "Brush");
        }

        foreach (Match m in ThemeDictionaryBrushes().Matches(service))
        {
            built.Add(m.Groups["n"].Value);
        }

        var used = DynamicBrushes().Matches(Read("Themes", "Controls.xaml"))
            .Select(m => m.Groups["n"].Value).Distinct().ToList();
        var missing = used.Where(n => !built.Contains(n)).ToList();

        Assert.NotEmpty(used);
        Assert.True(missing.Count == 0, "Not defined by ThemeService: " + string.Join(", ", missing));
    }

    [GeneratedRegex("Add\\(\"(?<n>[A-Za-z]+)\"")]
    private static partial Regex ThemeAddCalls();

    [GeneratedRegex("dict\\[\"(?<n>[A-Za-z]+Brush)\"\\]")]
    private static partial Regex ThemeDictionaryBrushes();

    [GeneratedRegex("\\{DynamicResource (?<n>[A-Za-z]+Brush)\\}")]
    private static partial Regex DynamicBrushes();

    private static string? Setter(XElement style, string property) =>
        (string?)style.Elements(Presentation + "Setter").SingleOrDefault(s => (string?)s.Attribute("Property") == property)?.Attribute("Value");

    private static string? BorderBrushSetter(XElement style) =>
        (string?)style.Elements(Presentation + "Setter").SingleOrDefault(s => (string?)s.Attribute("Property") == "BorderBrush")?.Attribute("Value");

    [Theory]
    [InlineData("CheckBox")]
    [InlineData("ProgressBar")]
    [InlineData("ctl:SplitButton")]
    [InlineData("ctl:StatusPill")]
    [InlineData("ctl:Banner")]
    public void Each_control_has_a_default_theme_style(string targetType) =>
        Assert.NotNull(ImplicitStyle(targetType).Element(Presentation + "Setter"));

    [Theory]
    [InlineData("SubtleButton")]
    [InlineData("AccentButton")]
    [InlineData("DangerButton")]
    [InlineData("IconButton")]
    public void Buttons_show_hover_pressed_focus_and_disabled(string key)
    {
        var style = KeyedStyle(key);
        var triggers = TriggerProperties(style).ToList();

        Assert.Contains("IsMouseOver", triggers);
        Assert.Contains("IsPressed", triggers);
        Assert.Contains("IsEnabled", triggers);
        Assert.True(HasFocusState(style), $"{key} has no visible focus state");
    }

    [Fact]
    public void Check_boxes_show_checked_indeterminate_hover_focus_and_disabled()
    {
        var style = ImplicitStyle("CheckBox");
        var triggers = TriggerProperties(style).ToList();

        Assert.Contains("IsChecked", triggers);
        Assert.Contains("IsMouseOver", triggers);
        Assert.Contains("IsEnabled", triggers);
        Assert.True(HasFocusState(style));
        Assert.Contains(style.Descendants(Presentation + "Trigger"),
            t => (string?)t.Attribute("Property") == "IsChecked" && (string?)t.Attribute("Value") == "{x:Null}");
    }

    [Fact]
    public void Segments_show_selected_hover_and_focus()
    {
        var style = KeyedStyle("SegmentedItem");
        var triggers = TriggerProperties(style).ToList();

        Assert.Contains("IsSelected", triggers);
        Assert.Contains("IsMouseOver", triggers);
        Assert.True(HasFocusState(style));
    }

    [Fact]
    public void Text_inputs_show_hover_focus_disabled_and_error()
    {
        var style = KeyedStyle("InputTextBox");
        var triggers = TriggerProperties(style).ToList();

        Assert.Contains("IsMouseOver", triggers);
        Assert.Contains("IsKeyboardFocused", triggers);
        Assert.Contains("IsEnabled", triggers);
        Assert.Contains("Validation.HasError", triggers);
    }

    [Fact]
    public void Danger_is_red_and_primary_uses_the_primary_action_colour()
    {
        Assert.Contains("{DynamicResource ErrorBrush}", KeyedStyle("DangerButton").ToString(), StringComparison.Ordinal);
        var primary = KeyedStyle("AccentButton").ToString();
        Assert.Contains("{DynamicResource PrimaryActionBrush}", primary, StringComparison.Ordinal);
        Assert.Contains("{DynamicResource PrimaryActionHoverBrush}", primary, StringComparison.Ordinal);
        Assert.Contains("{DynamicResource OnPrimaryActionBrush}", primary, StringComparison.Ordinal);
        Assert.Equal("{StaticResource AccentButton}", (string?)KeyedStyle("PrimaryButton").Attribute("BasedOn"));
    }

    [Fact]
    public void Interactive_text_and_progress_use_contrast_checked_brushes()
    {
        var link = KeyedStyle("LinkButton").ToString();
        Assert.Contains("{DynamicResource AccentTextBrush}", link, StringComparison.Ordinal);
        Assert.DoesNotContain("{DynamicResource AccentBrush}", link, StringComparison.Ordinal);

        var progress = ImplicitStyle("ProgressBar").ToString();
        Assert.Contains("{DynamicResource FocusBrush}", progress, StringComparison.Ordinal);
        Assert.DoesNotContain("{DynamicResource AccentBrush}", progress, StringComparison.Ordinal);

        var updates = XDocument.Parse(Read("Views", "MyModsView.xaml")).Descendants(Presentation + "TextBlock")
            .Where(element => (string?)element.Attribute("Text") == "{Binding UpdateText}").ToList();
        Assert.NotEmpty(updates);
        Assert.All(updates, element => Assert.Equal("{DynamicResource AccentTextBrush}", (string?)element.Attribute("Foreground")));
    }

    [Fact]
    public void Indeterminate_progress_is_striped_so_it_never_looks_finished()
    {
        var style = ImplicitStyle("ProgressBar");
        var indeterminate = style.Descendants(Presentation + "Border").Single(b => (string?)b.Attribute(Xaml + "Name") == "Indeterminate");

        var stripes = indeterminate.Descendants(Presentation + "DrawingBrush").SingleOrDefault();
        Assert.NotNull(stripes);
        Assert.Equal("Tile", (string?)stripes!.Attribute("TileMode"));
        Assert.Empty(style.Descendants(Presentation + "Storyboard"));
    }

    [Fact]
    public void The_required_badge_always_says_required_and_cannot_be_switched_off()
    {
        var badge = KeyedStyle("RequiredBadge").ToString();

        Assert.Contains("Text=\"Required\"", badge, StringComparison.Ordinal);
        Assert.DoesNotContain("ToggleButton", badge, StringComparison.Ordinal);
        Assert.DoesNotContain("CheckBox", badge, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Views/MyModsView.xaml", "Uninstall")]
    [InlineData("Views/MyModsView.xaml", "Uninstall selected")]
    [InlineData("Views/ProfilesView.xaml", "Delete")]
    [InlineData("Views/ProfilesView.xaml", "Delete profile")]
    [InlineData("Views/BackupsView.xaml", "Delete…")]
    [InlineData("Views/BackupsView.xaml", "Delete snapshot")]
    public void Destructive_buttons_use_the_danger_style(string view, string content)
    {
        var document = XDocument.Parse(Read(view.Split('/')));
        var buttons = document.Descendants(Presentation + "Button")
            .Where(button => (string?)button.Attribute("Content") == content).ToList();
        if (buttons.Count == 0)
        {
            XNamespace controls = "clr-namespace:ObsidianMM.Desktop.Controls";
            var confirmation = Assert.Single(document.Descendants(controls + "ConfirmButton"),
                control => (string?)control.Attribute("ConfirmText") == content);
            Assert.False(string.IsNullOrWhiteSpace((string?)confirmation.Attribute("ConfirmCommand")));

            buttons.Add(Assert.Single(ImplicitStyle("ctl:ConfirmButton").Descendants(Presentation + "Button"),
                button => (string?)button.Attribute("Content") == "{TemplateBinding ConfirmText}" &&
                    (string?)button.Attribute("Command") == "{TemplateBinding ConfirmCommand}"));
        }

        Assert.All(buttons, button => Assert.Equal("{StaticResource DangerButton}", (string?)button.Attribute("Style")));
    }

    [Fact]
    public void Discarding_a_preview_is_not_shown_as_destructive() =>
        Assert.All(XDocument.Parse(Read("Views", "MyModsView.xaml")).Descendants(Presentation + "Button")
                .Where(b => (string?)b.Attribute("Content") == "Discard preview"),
            b => Assert.NotEqual("{StaticResource DangerButton}", (string?)b.Attribute("Style")));

    [Fact]
    public void Icon_only_buttons_use_the_icon_style_with_a_name_and_a_tooltip()
    {
        var iconOnly = new[] { "MainWindow.xaml" }.Concat(Directory.EnumerateFiles(
                Path.Combine(FindRepositoryRoot(), "src", "ObsidianMM.Desktop", "Views"), "*.xaml").Select(f => Path.Combine("Views", Path.GetFileName(f))))
            .SelectMany(f => XDocument.Parse(Read(f.Split(Path.DirectorySeparatorChar, '/'))).Descendants(Presentation + "Button"))
            .Where(b => b.Attribute("Content") is null
                        && b.Elements().Count() == 1
                        && b.Elements().Single() is { } only && only.Name == Presentation + "TextBlock"
                        && ((string?)only.Attribute("Style"))?.Contains("IconText", StringComparison.Ordinal) == true)
            .ToList();

        Assert.NotEmpty(iconOnly);
        Assert.All(iconOnly, b =>
        {
            Assert.Equal("{StaticResource IconButton}", (string?)b.Attribute("Style"));
            Assert.False(string.IsNullOrWhiteSpace((string?)b.Attribute("AutomationProperties.Name")));
            Assert.False(string.IsNullOrWhiteSpace((string?)b.Attribute("ToolTip")));
        });
    }

    [Fact]
    public void Every_button_in_the_views_uses_a_named_style()
    {
        var files = new[] { "MainWindow.xaml" }.Concat(Directory.EnumerateFiles(
            Path.Combine(FindRepositoryRoot(), "src", "ObsidianMM.Desktop", "Views"), "*.xaml").Select(f => "Views/" + Path.GetFileName(f)));
        var unnamed = files.SelectMany(f => XDocument.Parse(Read(f.Split('/'))).Descendants(Presentation + "Button")
                .Where(b => b.Attribute("Style") is null && b.Element(Presentation + "Button.Style") is null)
                .Select(b => $"{f}: {(string?)b.Attribute("Content") ?? b.Attribute("AutomationProperties.Name")?.Value ?? "?"}"))
            .ToList();

        Assert.True(unnamed.Count == 0, "Buttons without a named style: " + string.Join(", ", unnamed));
    }

    [Theory]
    [InlineData("PrimaryButton")]
    [InlineData("DangerButton")]
    [InlineData("IconButton")]
    [InlineData("RequiredBadge")]
    [InlineData("SegmentedControl")]
    [InlineData("ctl:SplitButton")]
    [InlineData("ctl:StatusPill")]
    [InlineData("ctl:Banner")]
    [InlineData("ProgressBar")]
    [InlineData("CheckBox")]
    [InlineData("InputTextBox")]
    [InlineData("StatusStrip")]
    [InlineData("ActionBar")]
    [InlineData("StatTile")]
    [InlineData("TableHeaderRow")]
    [InlineData("KeyCap")]
    [InlineData("StepDotCurrent")]
    public void The_screenshot_gallery_shows_every_control(string control) =>
        Assert.Contains(control.StartsWith("ctl:", StringComparison.Ordinal) ? "<" + control : control,
            Read("Harness", "ControlGallery.xaml"), StringComparison.Ordinal);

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
