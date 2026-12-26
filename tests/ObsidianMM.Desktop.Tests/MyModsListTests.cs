using ObsidianMM.Application.Mods;
using ObsidianMM.Core.Games;
using ObsidianMM.Core.Installation;
using ObsidianMM.Core.Lifecycle;
using ObsidianMM.Desktop.ViewModels;
using ObsidianMM.Games;
using ObsidianMM.Games.Classification;

namespace ObsidianMM.Desktop.Tests;

/// <summary>
/// Obsidian Glass V2, U04: the My Mods list. A focused row for the keyboard (Enter, Space, Delete), a selection count with
/// a bulk bar, and select all for the rows shown. Delete only prepares the uninstall plan; nothing changes until Apply.
/// </summary>
public class MyModsListTests
{
    private static readonly KnownInstallation Game = new(3, GameProfiles.BlackMythWukong.AdapterId, @"C:\Games\Fixture", DetectionSource.Manual, "b1");

    private static InstalledMod Mod(long id, bool enabled = true) =>
        new(id, id, $"Mod {id}", new string('a', 64), $"Mod{id}.zip", enabled, 1);

    private static (InstalledModsViewModel List, LifecycleFlowTests.FakeLifecycle Lifecycle) Create(params InstalledMod[] mods)
    {
        var lifecycle = new LifecycleFlowTests.FakeLifecycle(mods);
        var vm = new MyModsViewModel(new FakeStager(), new FakeFilePicker(), new ArchiveClassificationQuery(new UnrealPackageClassifier(), GameProfiles.All), new TestActiveGame(Game), null, null, null, lifecycle);
        return (vm.Installed, lifecycle);
    }

    [Fact]
    public void Selecting_rows_counts_them_for_the_bulk_bar_and_clear_unselects_them()
    {
        var (list, _) = Create(Mod(1), Mod(2), Mod(3));
        Assert.False(list.HasSelection);
        Assert.Equal(false, list.AllShownSelected);

        list.ShownMods[0].IsSelected = true;
        list.ShownMods[2].IsSelected = true;

        Assert.True(list.HasSelection);
        Assert.Equal(2, list.SelectedCount);
        Assert.Equal("2 selected", list.SelectionText);
        Assert.Null(list.AllShownSelected);

        list.ClearSelectionCommand.Execute(null);
        Assert.False(list.HasSelection);
        Assert.All(list.ShownMods, r => Assert.False(r.IsSelected));
    }

    [Fact]
    public void Select_all_selects_only_the_rows_shown()
    {
        var (list, _) = Create(Mod(1), Mod(2, enabled: false), Mod(3, enabled: false));
        list.FilterOptions.Single(o => o.Filter == InstalledModFilter.Disabled).SelectCommand.Execute(null);

        list.AllShownSelected = true;

        Assert.Equal(2, list.SelectedCount);
        Assert.True(list.AllShownSelected);
        Assert.False(list.InstalledMods.Single(r => r.Mod.ModVersionId == 1).IsSelected);
        Assert.Equal("2 selected", list.SelectionText);

        list.AllShownSelected = false;
        Assert.Equal(0, list.SelectedCount);
    }

    [Fact]
    public void Enter_opens_details_and_space_selects_the_focused_row()
    {
        var (list, _) = Create(Mod(1), Mod(2));
        var row = list.ShownMods[1];
        list.FocusedRow = row;

        list.OpenDetailsCommand.Execute(row);
        Assert.True(list.HasDetails);
        Assert.Same(row, list.DetailsRow);

        list.ToggleSelectionCommand.Execute(row);
        Assert.True(row.IsSelected);
        list.ToggleSelectionCommand.Execute(row);
        Assert.False(row.IsSelected);
    }

    [Fact]
    public async Task Delete_prepares_the_uninstall_plan_and_removes_nothing()
    {
        var (list, lifecycle) = Create(Mod(1), Mod(2));
        var row = list.ShownMods[0];

        Assert.True(list.UninstallRowCommand.CanExecute(row));
        await list.UninstallRowCommand.ExecuteAsync(row);

        Assert.True(list.HasPending);
        Assert.Equal(LifecycleAction.Uninstall, lifecycle.LastAction);
        Assert.Empty(lifecycle.Applied);
        Assert.Equal(2, list.InstalledMods.Count);
    }

    [Fact]
    public void Keyboard_commands_need_a_row()
    {
        var (list, _) = Create(Mod(1));

        Assert.False(list.OpenDetailsCommand.CanExecute(null));
        Assert.False(list.ToggleSelectionCommand.CanExecute(null));
        Assert.False(list.UninstallRowCommand.CanExecute(null));
    }
}
