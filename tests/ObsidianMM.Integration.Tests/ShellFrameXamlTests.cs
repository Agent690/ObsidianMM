namespace ObsidianMM.Integration.Tests;

/// <summary>Obsidian Glass V2, U02: the shell frame in MainWindow.xaml (logo, labelled drop-downs, collapsing sidebar, status bar).</summary>
public class ShellFrameXamlTests
{
    private static string MainWindow() =>
        File.ReadAllText(Path.Combine(FindRepositoryRoot(), "src", "ObsidianMM.Desktop", "MainWindow.xaml"));

    [Theory]
    [InlineData("AutomationProperties.Name=\"ObsidianMM logo\"")]
    [InlineData("Source=\"Assets/ObsidianMM.ico\"")]
    [InlineData("Text=\"Game\"")]
    [InlineData("Text=\"Profile\"")]
    [InlineData("Command=\"{Binding OpenProfileSwitcherCommand}\"")]
    [InlineData("Visibility=\"{Binding IsProfileSwitcherOpen, Converter={StaticResource BoolToVisibility}}\"")]
    [InlineData("Command=\"{Binding ManageProfilesCommand}\"")]
    [InlineData("AutomationProperties.Name=\"Status bar\"")]
    [InlineData("Text=\"{Binding StatusReadyText}\"")]
    [InlineData("Text=\"{Binding StatusGameText}\"")]
    [InlineData("Text=\"{Binding StatusProfileText}\"")]
    [InlineData("Text=\"{Binding StatusModsText}\"")]
    [InlineData("Text=\"{Binding StatusTasksText}\"")]
    [InlineData("Text=\"{Binding StatusDownloadsText}\"")]
    [InlineData("Text=\"{Binding StatusVerificationText}\"")]
    [InlineData("Width=\"{Binding SidebarWidth}\"")]
    [InlineData("Visibility=\"{Binding IsSidebarCollapsed, Converter={StaticResource InverseBoolToVisibility}}\"")]
    public void The_shell_frame_is_in_the_window(string markup) =>
        Assert.Contains(markup, MainWindow(), StringComparison.Ordinal);

    [Fact]
    public void Collapsed_sidebar_items_keep_their_name_as_a_tooltip() =>
        Assert.Contains("<Setter Property=\"ToolTip\" Value=\"{Binding Title}\" />",
            File.ReadAllText(Path.Combine(FindRepositoryRoot(), "src", "ObsidianMM.Desktop", "Themes", "Controls.xaml")), StringComparison.Ordinal);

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
