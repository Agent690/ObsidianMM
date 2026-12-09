using System.Xml.Linq;

namespace ObsidianMM.Integration.Tests;

/// <summary>
/// Design V2 My Mods rows (Violet Unified kit, screen 03): each row has an on/off switch that only prepares a plan, the
/// status in words, at most one action button, and a ⋯ button that opens the same menu as a right-click. Uninstall
/// lives in that menu and in the details panel.
/// </summary>
public class MyModsRowXamlTests
{
    private static readonly XNamespace Presentation = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly XNamespace Xaml = "http://schemas.microsoft.com/winfx/2006/xaml";
    private static readonly XNamespace Controls = "clr-namespace:ObsidianMM.Desktop.Controls";

    private static string Read(params string[] parts) =>
        File.ReadAllText(Path.Combine([FindRepositoryRoot(), "src", "ObsidianMM.Desktop", .. parts]));

    private static XElement RowTemplate() =>
        XDocument.Parse(Read("Views", "MyModsView.xaml")).Descendants(Presentation + "DataTemplate")
            .Single(t => (string?)t.Attribute("DataType") == "{x:Type vm:InstalledModRow}");

    /// <summary>The row's visible content, without its right-click menu.</summary>
    private static List<XElement> RowContent() =>
        RowTemplate().Descendants().Where(e => !e.Ancestors().Any(a => a.Name == Presentation + "ContextMenu")).ToList();

    [Fact]
    public void Each_row_has_one_switch_that_prepares_the_enable_or_disable_plan()
    {
        var toggle = Assert.Single(RowContent(), e => e.Name == Controls + "PlanSwitch");

        Assert.Equal("{Binding ToggleCommand}", (string?)toggle.Attribute("Command"));
        Assert.Equal("{Binding IsEnabled}", (string?)toggle.Attribute("IsOn"));
        Assert.Equal("{Binding SwitchName}", (string?)toggle.Attribute("AutomationProperties.Name"));
    }

    [Fact]
    public void Each_row_shows_at_most_one_action_button()
    {
        var buttons = RowContent().Where(e => e.Name == Presentation + "Button").ToList();

        var action = Assert.Single(buttons);
        Assert.Equal("{Binding RowActionText}", (string?)action.Attribute("Content"));
        Assert.Equal("{Binding RowActionCommand}", (string?)action.Attribute("Command"));
        Assert.Equal("{Binding RowActionName}", (string?)action.Attribute("AutomationProperties.Name"));
        Assert.Equal("{Binding HasRowAction, Converter={StaticResource BoolToVisibility}}", (string?)action.Attribute("Visibility"));
        Assert.Equal("{StaticResource SubtleButton}", (string?)action.Attribute("Style"));
    }

    [Fact]
    public void The_more_button_opens_the_rows_right_click_menu()
    {
        var card = RowContent().Single(e => (string?)e.Attribute(Xaml + "Name") == "RowCard");
        Assert.NotNull(card.Element(card.Name + ".ContextMenu"));

        var more = Assert.Single(RowContent(), e => e.Name == Controls + "MenuButton");
        Assert.Equal("{Binding ContextMenu, ElementName=RowCard}", (string?)more.Attribute("Menu"));
        Assert.Equal("{Binding MoreActionsName}", (string?)more.Attribute("AutomationProperties.Name"));
    }

    [Fact]
    public void The_details_panel_offers_uninstall_as_the_danger_button()
    {
        var view = XDocument.Parse(Read("Views", "MyModsView.xaml"));
        var details = view.Descendants(Presentation + "Border").Single(b => (string?)b.Attribute("AutomationProperties.Name") == "Mod details");

        var uninstall = Assert.Single(details.Descendants(Presentation + "Button"), b => (string?)b.Attribute("Content") == "Uninstall");
        Assert.Equal("{StaticResource DangerButton}", (string?)uninstall.Attribute("Style"));
        Assert.Equal("{Binding DetailsRow.UninstallCommand}", (string?)uninstall.Attribute("Command"));
    }

    [Fact]
    public void The_status_strip_sits_above_the_list_and_is_read_out_when_it_changes()
    {
        var view = XDocument.Parse(Read("Views", "MyModsView.xaml"));
        var strip = Assert.Single(view.Descendants(Presentation + "Border"), b => (string?)b.Attribute("Style") == "{StaticResource StatusStrip}");
        var text = Assert.Single(strip.Descendants(Presentation + "TextBlock"));

        Assert.Equal("{Binding HasStatusStrip, Converter={StaticResource BoolToVisibility}}", (string?)strip.Attribute("Visibility"));
        Assert.Equal("{Binding StatusStripText}", (string?)text.Attribute("Text"));
        Assert.Equal("Polite", (string?)text.Attribute("AutomationProperties.LiveSetting"));
        Assert.True(strip.IsBefore(view.Descendants(Presentation + "ListBox").Single(l => (string?)l.Attribute(Xaml + "Name") == "ModList")));
    }

    [Theory]
    [InlineData("ctl:PlanSwitch")]
    [InlineData("ctl:MenuButton")]
    public void The_new_controls_have_a_theme_style_with_a_focus_state(string targetType)
    {
        var style = XDocument.Parse(Read("Themes", "Controls.xaml")).Descendants(Presentation + "Style")
            .Single(s => (string?)s.Attribute("TargetType") == targetType && s.Attribute(Xaml + "Key") is null);

        Assert.Contains(style.Descendants(Presentation + "Trigger"), t => (string?)t.Attribute("Property") == "IsKeyboardFocused");
        Assert.Contains(style.Descendants(Presentation + "Trigger"), t => (string?)t.Attribute("Property") == "IsEnabled");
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

        throw new InvalidOperationException("Could not locate ObsidianMM.slnx above the test output directory.");
    }
}
