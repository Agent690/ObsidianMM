using ObsidianMM.Desktop.ViewModels;

namespace ObsidianMM.Desktop.Tests;

public class CommandPaletteViewModelTests
{
    private static (CommandPaletteViewModel Palette, List<string> Ran) Create()
    {
        var ran = new List<string>();
        var palette = new CommandPaletteViewModel(
        [
            new PaletteCommand("Go to My Mods", "Navigate", "install enable", () => ran.Add("mods")),
            new PaletteCommand("Go to Settings", "Navigate", "themes security", () => ran.Add("settings")),
            new PaletteCommand("Show or hide right panel", "View", "rail tasks", () => ran.Add("rail")),
        ]);
        return (palette, ran);
    }

    [Fact]
    public void Empty_query_lists_everything_and_selects_the_first()
    {
        var (palette, _) = Create();

        Assert.Equal(3, palette.Results.Count);
        Assert.Equal("Go to My Mods", palette.SelectedCommand?.Title);
    }

    [Fact]
    public void Filters_on_every_word_case_insensitively_including_keywords()
    {
        var (palette, _) = Create();

        palette.Query = "GO themes";

        Assert.Single(palette.Results);
        Assert.Equal("Go to Settings", palette.Results[0].Title);
    }

    [Fact]
    public void No_match_reports_no_results_and_executes_nothing()
    {
        var (palette, ran) = Create();

        palette.Query = "nonexistent";

        Assert.False(palette.HasResults);
        Assert.False(palette.ExecuteSelected());
        Assert.Empty(ran);
    }

    [Fact]
    public void Selection_wraps_in_both_directions()
    {
        var (palette, _) = Create();

        palette.MoveSelection(-1);
        Assert.Equal("Show or hide right panel", palette.SelectedCommand?.Title);

        palette.MoveSelection(1);
        Assert.Equal("Go to My Mods", palette.SelectedCommand?.Title);
    }

    [Fact]
    public void Execute_runs_the_selected_command_and_closes()
    {
        var (palette, ran) = Create();
        palette.Open();
        palette.MoveSelection(1);

        palette.ExecuteSelectedCommand.Execute(null);

        Assert.Equal(new[] { "settings" }, ran);
        Assert.False(palette.IsOpen);
    }

    [Fact]
    public void Open_clears_the_previous_query()
    {
        var (palette, _) = Create();
        palette.Query = "settings";

        palette.Open();

        Assert.True(palette.IsOpen);
        Assert.Equal(string.Empty, palette.Query);
        Assert.Equal(3, palette.Results.Count);
    }
}
