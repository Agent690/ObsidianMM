using ObsidianMM.Application.Mods;
using ObsidianMM.Core.Games;
using ObsidianMM.Core.Installation;
using ObsidianMM.Desktop.ViewModels;
using ObsidianMM.Games;
using ObsidianMM.Games.Classification;

namespace ObsidianMM.Desktop.Tests;

/// <summary>Sorting the My Mods list: display order only, never the load order.</summary>
public class MyModsSortTests
{
    private static readonly KnownInstallation Game = new(3, GameProfiles.BlackMythWukong.AdapterId, @"C:\Games\Fixture", DetectionSource.Manual, "b1");

    private static InstalledMod Mod(long id, string name, bool enabled = true) =>
        new(id, id, name, new string('a', 64), $"Mod{id}.zip", enabled, 1);

    private static MyModsViewModel Create(params InstalledMod[] mods) =>
        new(new FakeStager(), new FakeFilePicker(), new ArchiveClassificationQuery(new UnrealPackageClassifier(), GameProfiles.All), new TestActiveGame(Game), null, null, null,
            new LifecycleFlowTests.FakeLifecycle(mods));

    private static long[] Shown(MyModsViewModel vm) => vm.Installed.ShownMods.Select(r => r.Mod.ModVersionId).ToArray();

    private static void Choose(MyModsViewModel vm, InstalledModSort sort) =>
        vm.Installed.SortOptions.Single(o => o.Sort == sort).SelectCommand.Execute(null);

    [Fact]
    public void Load_order_is_the_default_and_the_choices_are_offered()
    {
        var vm = Create(Mod(1, "Zeta"), Mod(2, "alpha"), Mod(3, "Beta"));

        Assert.Equal(InstalledModSort.LoadOrder, vm.Installed.Sort);
        Assert.Equal(new[] { InstalledModSort.LoadOrder, InstalledModSort.Name, InstalledModSort.EnabledFirst },
            vm.Installed.SortOptions.Select(o => o.Sort).ToArray());
        Assert.True(vm.Installed.SortOptions[0].IsSelected);
        Assert.Equal(new[] { 1L, 2L, 3L }, Shown(vm));
        Assert.False(vm.Installed.HasSortNote);
    }

    [Fact]
    public void Name_sorts_a_to_z_ignoring_case_and_says_the_load_order_is_unchanged()
    {
        var vm = Create(Mod(1, "Zeta"), Mod(2, "alpha"), Mod(3, "Beta"));

        Choose(vm, InstalledModSort.Name);

        Assert.Equal(new[] { 2L, 3L, 1L }, Shown(vm));
        Assert.True(vm.Installed.SortOptions.Single(o => o.Sort == InstalledModSort.Name).IsSelected);
        Assert.True(vm.Installed.HasSortNote);

        // The list the load order comes from is untouched.
        Assert.Equal(new[] { 1L, 2L, 3L }, vm.Installed.InstalledMods.Select(r => r.Mod.ModVersionId).ToArray());
    }

    [Fact]
    public void Enabled_first_keeps_the_load_order_within_each_group()
    {
        var vm = Create(Mod(1, "A", enabled: false), Mod(2, "B"), Mod(3, "C", enabled: false), Mod(4, "D"));

        Choose(vm, InstalledModSort.EnabledFirst);

        Assert.Equal(new[] { 2L, 4L, 1L, 3L }, Shown(vm));
    }

    [Fact]
    public void Sorting_works_with_a_filter()
    {
        var vm = Create(Mod(1, "Zeta"), Mod(2, "alpha", enabled: false), Mod(3, "Beta"));

        vm.Installed.Filter = InstalledModFilter.Enabled;
        Choose(vm, InstalledModSort.Name);

        Assert.Equal(new[] { 3L, 1L }, Shown(vm));
    }

    [Fact]
    public void Updates_first_is_offered_only_when_a_mod_has_an_update()
    {
        var vm = Create(Mod(1, "A"), Mod(2, "B"));

        Assert.DoesNotContain(vm.Installed.SortOptions, o => o.Sort == InstalledModSort.UpdatesFirst);
    }

    [Fact]
    public void Going_back_to_load_order_restores_it()
    {
        var vm = Create(Mod(1, "Zeta"), Mod(2, "alpha"));
        Choose(vm, InstalledModSort.Name);

        Choose(vm, InstalledModSort.LoadOrder);

        Assert.Equal(new[] { 1L, 2L }, Shown(vm));
        Assert.False(vm.Installed.HasSortNote);
    }
}
