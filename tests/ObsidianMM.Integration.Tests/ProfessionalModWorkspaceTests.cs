using System.Xml.Linq;

namespace ObsidianMM.Integration.Tests;

public class ProfessionalModWorkspaceTests
{
    private static readonly XNamespace Presentation = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly XNamespace Xaml = "http://schemas.microsoft.com/winfx/2006/xaml";

    private static XDocument View()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "ObsidianMM.slnx")))
        {
            dir = dir.Parent;
        }

        return XDocument.Load(Path.Combine(dir!.FullName, "src", "ObsidianMM.Desktop", "Views", "MyModsView.xaml"));
    }

    private static XElement Named(XDocument view, string name) =>
        Assert.Single(view.Descendants(), e => (string?)e.Attribute(Xaml + "Name") == name);

    [Fact]
    public void Primary_commands_and_search_are_in_a_pinned_toolbar_outside_the_page_scroll()
    {
        var view = View();
        var toolbar = Named(view, "MyModsCommandBar");
        Assert.Equal("Top", (string?)toolbar.Attribute("DockPanel.Dock"));
        Assert.DoesNotContain(toolbar.Ancestors(), e => e.Name == Presentation + "ScrollViewer");
        foreach (var command in new[] { "{Binding Check.CheckArchiveCommand}", "{Binding CheckFilesCommand}", "{Binding CheckCompatibilityCommand}", "{Binding CheckUpdatesCommand}" })
        {
            Assert.Contains(toolbar.Descendants(Presentation + "Button"), b => (string?)b.Attribute("Command") == command);
        }

        Assert.Contains(toolbar.Descendants(), e => e.Name.LocalName == "SearchBox");
        Assert.Contains(toolbar.Descendants(Presentation + "DataTrigger"), t => (string?)t.Attribute("Binding") == "{Binding Installed.HasPending}" && (string?)t.Attribute("Value") == "True");
    }

    [Fact]
    public void Desktop_rows_use_explicit_columns_with_a_narrow_reflow()
    {
        var view = View();
        var header = Named(view, "ModTableHeader");
        var row = Named(view, "ModRowColumns");
        Assert.Contains(header.Descendants(Presentation + "TextBlock"), t => (string?)t.Attribute("Text") == "Version");
        Assert.Contains(header.Descendants(Presentation + "TextBlock"), t => (string?)t.Attribute("Text") == "Files");
        Assert.Contains(header.Descendants(Presentation + "TextBlock"), t => (string?)t.Attribute("Text") == "Compatibility");
        Assert.Contains(row.Descendants(Presentation + "TextBlock"), t => (string?)t.Attribute("Text") == "{Binding VersionText}");
        Assert.Contains(row.Descendants(Presentation + "TextBlock"), t => (string?)t.Attribute("Text") == "{Binding Mod.FileCount}");
        Assert.Contains("WidthBelow", row.ToString(), StringComparison.Ordinal);
        Assert.Contains(row.Descendants(Presentation + "TextBlock"), t => (string?)t.Attribute("Text") == "{Binding Details}");
    }

    [Fact]
    public void Details_panel_uses_responsive_workspace_and_no_duplicate_mod_list()
    {
        var view = View();
        var workspace = Named(view, "ModWorkspace");
        Assert.Single(workspace.Descendants(Presentation + "ListBox"), e => (string?)e.Attribute(Xaml + "Name") == "ModList");
        var details = Assert.Single(workspace.Descendants(Presentation + "Border"), b => (string?)b.Attribute("AutomationProperties.Name") == "Mod details");
        Assert.Contains("WidthBelow", details.ToString(), StringComparison.Ordinal);
        Assert.Contains(details.Descendants(Presentation + "Setter"), s => (string?)s.Attribute("Property") == "Grid.Row" && (string?)s.Attribute("Value") == "1");
        Assert.Contains(details.Descendants(Presentation + "Button"), b => (string?)b.Attribute("AutomationProperties.Name") == "Close mod details");
    }
}
