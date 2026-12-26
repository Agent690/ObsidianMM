using ObsidianMM.Application.Mods;
using ObsidianMM.Core.Games;
using ObsidianMM.Core.Installation;
using ObsidianMM.Core.Lifecycle;
using ObsidianMM.Desktop.ViewModels;
using ObsidianMM.Games;
using ObsidianMM.Games.Classification;

namespace ObsidianMM.Desktop.Tests;

/// <summary>Filter chips on My Mods: All, Enabled, Disabled, and Updates or Pinned when there are any.</summary>
public class MyModsFilterTests
{
    private static readonly KnownInstallation Game = new(3, GameProfiles.BlackMythWukong.AdapterId, @"C:\Games\Fixture", DetectionSource.Manual, "b1");
    private static readonly KnownInstallation Other = new(4, GameProfiles.BlackMythWukong.AdapterId, @"C:\Games\Other", DetectionSource.Manual, "b1");

    private static InstalledMod Mod(long id, bool enabled = true, bool pinned = false) =>
        new(id, id, $"Mod {id}", new string('a', 64), $"Mod{id}.zip", enabled, 1) { Pinned = pinned };

    private static (MyModsViewModel Vm, LifecycleFlowTests.FakeLifecycle Lifecycle, TestActiveGame Active) Create(params InstalledMod[] mods)
    {
        var lifecycle = new LifecycleFlowTests.FakeLifecycle(mods);
        var active = new TestActiveGame(Game);
        var vm = new MyModsViewModel(new FakeStager(), new FakeFilePicker(), new ArchiveClassificationQuery(new UnrealPackageClassifier(), GameProfiles.All), active, null, null, null, lifecycle);
        return (vm, lifecycle, active);
    }

    private static InstalledModFilterOption Option(MyModsViewModel vm, InstalledModFilter filter) =>
        vm.Installed.FilterOptions.Single(o => o.Filter == filter);

    [Fact]
    public void The_filters_show_how_many_mods_each_holds()
    {
        var (vm, _, _) = Create(Mod(1), Mod(2, enabled: false), Mod(3, pinned: true));

        Assert.True(vm.Installed.CanFilter);
        Assert.Equal(
            new[] { InstalledModFilter.All, InstalledModFilter.Enabled, InstalledModFilter.Disabled, InstalledModFilter.Pinned },
            vm.Installed.FilterOptions.Select(o => o.Filter).ToArray());
        Assert.Equal(3, Option(vm, InstalledModFilter.All).Count);
        Assert.Equal(2, Option(vm, InstalledModFilter.Enabled).Count);
        Assert.Equal(1, Option(vm, InstalledModFilter.Disabled).Count);
        Assert.Equal(1, Option(vm, InstalledModFilter.Pinned).Count);
        Assert.True(Option(vm, InstalledModFilter.All).IsSelected);
    }

    [Fact]
    public void Choosing_a_filter_shows_only_those_mods_and_says_so()
    {
        var (vm, _, _) = Create(Mod(1), Mod(2, enabled: false), Mod(3, enabled: false));

        Option(vm, InstalledModFilter.Disabled).SelectCommand.Execute(null);

        Assert.Equal(InstalledModFilter.Disabled, vm.Installed.Filter);
        Assert.True(Option(vm, InstalledModFilter.Disabled).IsSelected);
        Assert.False(Option(vm, InstalledModFilter.All).IsSelected);
        Assert.Equal(new[] { 2L, 3L }, vm.Installed.ShownMods.Select(r => r.Mod.ModVersionId).ToArray());
        Assert.Equal("Showing 2 of 3 installed mods: disabled.", vm.Installed.ShownSummary);
    }

    [Fact]
    public void A_filter_and_the_search_work_together()
    {
        var mods = Enumerable.Range(1, 12).Select(i => Mod(i, enabled: i % 2 == 0)).ToArray();
        var (vm, _, _) = Create(mods);

        Option(vm, InstalledModFilter.Enabled).SelectCommand.Execute(null);
        vm.Installed.SearchText = "Mod 1";

        // "Mod 1" matches Mod 1, 10, 11 and 12; of those only 10 and 12 are enabled.
        Assert.Equal(new[] { 10L, 12L }, vm.Installed.ShownMods.Select(r => r.Mod.ModVersionId).ToArray());
    }

    [Fact]
    public async Task Bulk_actions_use_only_the_mods_the_filter_shows()
    {
        var (vm, lifecycle, _) = Create(Mod(1), Mod(2, enabled: false));
        foreach (var row in vm.Installed.InstalledMods)
        {
            row.IsSelected = true;
        }

        Option(vm, InstalledModFilter.Disabled).SelectCommand.Execute(null);
        await vm.Installed.EnableSelectedCommand.ExecuteAsync(null);

        Assert.Equal(2L, Assert.Single(lifecycle.LastIds));
    }

    [Fact]
    public void Each_game_keeps_its_own_filter_while_ObsidianMM_runs()
    {
        var (vm, _, active) = Create(Mod(1), Mod(2, enabled: false));
        Option(vm, InstalledModFilter.Disabled).SelectCommand.Execute(null);

        active.Switch(Other);
        Assert.Equal(InstalledModFilter.All, vm.Installed.Filter);

        active.Switch(Game);
        Assert.Equal(InstalledModFilter.Disabled, vm.Installed.Filter);
        Assert.True(Option(vm, InstalledModFilter.Disabled).IsSelected);
    }

    [Fact]
    public void With_one_mod_there_is_nothing_to_filter()
    {
        var (vm, _, _) = Create(Mod(1));

        Assert.False(vm.Installed.CanFilter);
    }
}
