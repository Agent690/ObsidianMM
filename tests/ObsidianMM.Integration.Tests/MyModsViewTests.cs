namespace ObsidianMM.Integration.Tests;

/// <summary>Guards the My Mods list markup: every row has a right-click menu with the row's actions and its details.</summary>
public class MyModsViewTests
{
    private static readonly string View = File.ReadAllText(Path.Combine(FindRepositoryRoot(), "src", "ObsidianMM.Desktop", "Views", "MyModsView.xaml"));

    [Theory]
    [InlineData("ShowDetailsCommand")]
    [InlineData("ToggleCommand")]
    [InlineData("RepairCommand")]
    [InlineData("ReinstallCommand")]
    [InlineData("UninstallCommand")]
    [InlineData("PinCommand")]
    [InlineData("OpenPageCommand")]
    public void Each_installed_row_has_a_right_click_menu_with(string command)
    {
        var start = View.IndexOf("<ContextMenu", StringComparison.Ordinal);
        Assert.True(start >= 0, "MyModsView.xaml has no ContextMenu.");
        var end = View.IndexOf("</ContextMenu>", start, StringComparison.Ordinal);
        var menu = View[start..end];

        Assert.Contains($"Command=\"{{Binding {command}}}\"", menu, StringComparison.Ordinal);
    }

    [Fact]
    public void The_details_pane_is_on_the_page()
    {
        Assert.Contains("HasDetails", View, StringComparison.Ordinal);
        Assert.Contains("DetailsFiles", View, StringComparison.Ordinal);
    }

    private static string FindRepositoryRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (System.IO.File.Exists(Path.Combine(dir.FullName, "ObsidianMM.slnx")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        throw new InvalidOperationException("Could not locate ObsidianMM.slnx above the test output directory.");
    }
}
