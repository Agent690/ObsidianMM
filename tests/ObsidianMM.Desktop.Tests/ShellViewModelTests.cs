using ObsidianMM.Core.Tasks;
using ObsidianMM.Desktop.Navigation;
using ObsidianMM.Desktop.ViewModels;

namespace ObsidianMM.Desktop.Tests;

public class ShellViewModelTests
{
    private static ShellViewModel CreateShell() => TestShell.Create();

    [Fact]
    public void Starts_on_overview_with_all_ten_pages()
    {
        var shell = CreateShell();

        Assert.Equal(10, shell.Pages.Count);
        Assert.Equal(PageKey.Overview, shell.CurrentPage.Key);
    }

    [Theory]
    [InlineData(PageKey.MyMods)]
    [InlineData(PageKey.Settings)]
    [InlineData(PageKey.Diagnostics)]
    public void Navigate_changes_the_current_page(PageKey key)
    {
        var shell = CreateShell();

        shell.NavigateCommand.Execute(key);

        Assert.Equal(key, shell.CurrentPage.Key);
    }

    [Fact]
    public void Null_selection_from_the_list_keeps_the_current_page()
    {
        var shell = CreateShell();
        shell.NavigateTo(PageKey.Games);

        shell.CurrentPage = null!;

        Assert.Equal(PageKey.Games, shell.CurrentPage.Key);
    }

    [Fact]
    public void Game_context_is_honest_before_detection_exists()
    {
        var shell = CreateShell();

        Assert.Equal("No game selected", shell.GameContextText);
        Assert.Contains("unknown", shell.GameStatusText, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Right_rail_toggles_and_collapses_in_narrow_windows()
    {
        var shell = CreateShell();
        Assert.True(shell.IsRightRailVisible);

        shell.ToggleRightRailCommand.Execute(null);
        Assert.False(shell.IsRightRailVisible);
        shell.ToggleRightRailCommand.Execute(null);
        Assert.True(shell.IsRightRailVisible);

        shell.UpdateWindowWidth(1000);
        Assert.False(shell.IsRightRailVisible);
        Assert.True(shell.IsRightRailOpen);

        shell.UpdateWindowWidth(1600);
        Assert.True(shell.IsRightRailVisible);
    }

    [Fact]
    public void Right_rail_collapses_by_the_room_left_after_the_interface_size_is_applied()
    {
        var shell = CreateShell();
        shell.Appearance.UiScale = 100;
        shell.UpdateWindowWidth(1400);
        Assert.True(shell.IsRightRailVisible);

        // 1400 / 1.25 = 1120 units of room, less than the 1200 the rail needs.
        shell.Appearance.UiScale = 125;
        Assert.False(shell.IsRightRailVisible);

        shell.UpdateWindowWidth(1600);
        Assert.True(shell.IsRightRailVisible);
    }

    [Fact]
    public void Header_condenses_when_display_and_app_size_leave_little_layout_space()
    {
        var shell = CreateShell();
        shell.Appearance.UiScale = 100;
        shell.UpdateWindowWidth(800);
        Assert.False(shell.IsHeaderCondensed);

        shell.Appearance.UiScale = 150;
        Assert.True(shell.IsHeaderCondensed);

        shell.UpdateWindowWidth(1100);
        Assert.False(shell.IsHeaderCondensed);
    }

    [Fact]
    public void Toggling_while_auto_collapsed_does_not_change_the_preference()
    {
        var shell = CreateShell();
        shell.UpdateWindowWidth(1000);

        shell.ToggleRightRail();

        Assert.True(shell.IsRightRailOpen);
    }

    [Fact]
    public void Palette_navigates_to_a_page()
    {
        var shell = CreateShell();

        shell.Palette.Open();
        shell.Palette.Query = "go back";
        Assert.True(shell.Palette.ExecuteSelected());

        Assert.Equal(PageKey.Backups, shell.CurrentPage.Key);
        Assert.False(shell.Palette.IsOpen);
    }

    [Fact]
    public void Task_center_is_empty_and_says_so()
    {
        var shell = CreateShell();

        Assert.False(shell.Tasks.HasTasks);
        Assert.Empty(shell.Tasks.Tasks);
        Assert.False(string.IsNullOrWhiteSpace(shell.Tasks.EmptyMessage));
    }

    [Fact]
    public void Task_center_reports_when_tasks_are_added()
    {
        var tasks = new TaskCenterViewModel();
        var changed = new List<string?>();
        tasks.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        tasks.Tasks.Add(new TaskItemViewModel("Fixture task", TaskState.Pending));

        Assert.True(tasks.HasTasks);
        Assert.Contains(nameof(TaskCenterViewModel.HasTasks), changed);
    }
}
