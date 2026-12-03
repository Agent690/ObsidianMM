using System.Xml.Linq;

namespace ObsidianMM.Integration.Tests;

/// <summary>Obsidian Glass V2, U04: the My Mods list in MyModsView.xaml and its styles.</summary>
public class MyModsListXamlTests
{
    private static readonly XNamespace Presentation = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly XNamespace Xaml = "http://schemas.microsoft.com/winfx/2006/xaml";

    private static string Read(params string[] parts) =>
        File.ReadAllText(Path.Combine([FindRepositoryRoot(), "src", "ObsidianMM.Desktop", .. parts]));

    private static XDocument View() => XDocument.Parse(Read("Views", "MyModsView.xaml"));

    private static XElement ModList() =>
        View().Descendants(Presentation + "ListBox").Single(l => (string?)l.Attribute(Xaml + "Name") == "ModList");

    [Theory]
    [InlineData("ItemsSource", "{Binding ShownMods}")]
    [InlineData("SelectedItem", "{Binding FocusedRow, Mode=TwoWay}")]
    [InlineData("VirtualizingPanel.IsVirtualizing", "True")]
    [InlineData("VirtualizingPanel.VirtualizationMode", "Recycling")]
    [InlineData("AutomationProperties.Name", "Installed mod list")]
    public void The_list_is_a_virtualized_list_box_with_a_focused_row(string attribute, string value) =>
        Assert.Equal(value, (string?)ModList().Attribute(attribute));

    [Theory]
    [InlineData("Enter", "{Binding OpenDetailsCommand}")]
    [InlineData("Space", "{Binding ToggleSelectionCommand}")]
    [InlineData("Delete", "{Binding UninstallRowCommand}")]
    public void Keys_act_on_the_focused_row(string key, string command)
    {
        var binding = ModList().Descendants(Presentation + "KeyBinding").Single(k => (string?)k.Attribute("Key") == key);

        Assert.Equal(command, (string?)binding.Attribute("Command"));
        Assert.Equal("{Binding SelectedItem, ElementName=ModList}", (string?)binding.Attribute("CommandParameter"));
    }

    [Theory]
    [InlineData("Column headers", "IsChecked=\"{Binding AllShownSelected, Mode=TwoWay}\"")]
    [InlineData("Selected mods", "Text=\"{Binding SelectionText}\"")]
    [InlineData("Selected mods", "Command=\"{Binding ClearSelectionCommand}\"")]
    [InlineData("Selected mods", "Command=\"{Binding UninstallSelectedCommand}\"")]
    public void The_headers_and_the_bulk_bar_are_above_the_list(string region, string markup)
    {
        var element = View().Descendants().Single(e => (string?)e.Attribute("AutomationProperties.Name") == region);

        Assert.Contains(markup, element.ToString(SaveOptions.DisableFormatting), StringComparison.Ordinal);
    }

    [Fact]
    public void The_bulk_bar_shows_only_while_mods_are_selected() =>
        Assert.Equal("{Binding HasSelection, Converter={StaticResource BoolToVisibility}}",
            (string?)View().Descendants().Single(e => (string?)e.Attribute("AutomationProperties.Name") == "Selected mods").Attribute("Visibility"));

    [Fact]
    public void Uninstall_in_the_right_click_menu_is_the_danger_item()
    {
        var uninstall = ModList().Descendants(Presentation + "MenuItem").Single(m => (string?)m.Attribute("Header") == "Uninstall");

        Assert.Equal("{StaticResource DangerMenuItem}", (string?)uninstall.Attribute("Style"));
        var style = XDocument.Parse(Read("Themes", "Controls.xaml")).Descendants(Presentation + "Style")
            .Single(s => (string?)s.Attribute(Xaml + "Key") == "DangerMenuItem");
        Assert.Contains("{DynamicResource ErrorBrush}", style.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void The_plan_bar_is_pinned_at_the_bottom_outside_the_scrolling_page()
    {
        var plan = View().Descendants().Single(e => (string?)e.Attribute("AutomationProperties.Name") == "Planned change");

        Assert.Equal("Bottom", (string?)(plan.Attribute("DockPanel.Dock") ?? plan.Parent!.Attribute("DockPanel.Dock")));
        Assert.DoesNotContain(plan.Ancestors(), a => a.Name == Presentation + "ScrollViewer");
        Assert.Contains("Command=\"{Binding ApplyPendingCommand}\"", plan.ToString(SaveOptions.DisableFormatting), StringComparison.Ordinal);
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
