namespace ObsidianMM.Integration.Tests;

/// <summary>The density setting reaches the markup: shared styles and list rows read their spacing from resources.</summary>
public class DensityXamlTests
{
    private static string Read(params string[] parts) =>
        File.ReadAllText(Path.Combine([FindRepositoryRoot(), "src", "ObsidianMM.Desktop", .. parts]));

    [Theory]
    [InlineData("PanelPadding")]
    [InlineData("ButtonPadding")]
    [InlineData("NavItemPadding")]
    public void Shared_styles_take_their_padding_from_the_density(string resource) =>
        Assert.Contains($"Property=\"Padding\" Value=\"{{DynamicResource {resource}}}\"", Read("Themes", "Controls.xaml"), StringComparison.Ordinal);

    [Theory]
    [InlineData("MyModsView.xaml")]
    [InlineData("DownloadsView.xaml")]
    public void List_rows_take_their_spacing_from_the_density(string view)
    {
        var xaml = Read("Views", view);

        Assert.Contains("Margin=\"{DynamicResource RowMargin}\" Padding=\"{DynamicResource RowPadding}\"", xaml, StringComparison.Ordinal);
        Assert.DoesNotContain("Margin=\"0,3\" Padding=\"10,8\"", xaml, StringComparison.Ordinal);
    }

    [Fact]
    public void Settings_offers_compact_spacing() =>
        Assert.Contains("IsChecked=\"{Binding Compact, Mode=TwoWay}\"", Read("Views", "SettingsView.xaml"), StringComparison.Ordinal);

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
