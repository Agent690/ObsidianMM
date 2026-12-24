namespace ObsidianMM.Integration.Tests;

/// <summary>Appearance no longer offers per-game theme selection; saved overrides remain readable.</summary>
public class PerGameThemeXamlTests
{
    [Theory]
    [InlineData("IsChecked=\"{Binding UseThemeForGameOnly, Mode=TwoWay}\"")]
    [InlineData("Content=\"{Binding GameThemeText}\"")]
    [InlineData("Visibility=\"{Binding HasGame, Converter={StaticResource BoolToVisibility}}\"")]
    public void Settings_does_not_offer_a_theme_for_the_game_in_use(string markup) =>
        Assert.DoesNotContain(markup, File.ReadAllText(Path.Combine(FindRepositoryRoot(), "src", "ObsidianMM.Desktop", "Views", "SettingsView.xaml")),
            StringComparison.Ordinal);

    [Fact]
    public void The_game_theme_store_is_registered() =>
        Assert.Contains("IGameThemeStore", File.ReadAllText(Path.Combine(FindRepositoryRoot(), "src", "ObsidianMM.Desktop", "Composition", "GameServices.cs")),
            StringComparison.Ordinal);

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
