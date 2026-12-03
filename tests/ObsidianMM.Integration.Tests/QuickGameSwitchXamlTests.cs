namespace ObsidianMM.Integration.Tests;

/// <summary>The top bar's game chip opens a list of the added games (quick game switch).</summary>
public class QuickGameSwitchXamlTests
{
    private static string MainWindow() =>
        File.ReadAllText(Path.Combine(FindRepositoryRoot(), "src", "ObsidianMM.Desktop", "MainWindow.xaml"));

    [Theory]
    [InlineData("Command=\"{Binding OpenGameSwitcherCommand}\"")]
    [InlineData("Visibility=\"{Binding IsGameSwitcherOpen, Converter={StaticResource BoolToVisibility}}\"")]
    [InlineData("ItemsSource=\"{Binding Games.Installed}\"")]
    [InlineData("Command=\"{Binding ManageGamesCommand}\"")]
    [InlineData("AutomationProperties.Name=\"Switch game\"")]
    public void The_game_chip_opens_the_game_switcher(string markup) =>
        Assert.Contains(markup, MainWindow(), StringComparison.Ordinal);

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
