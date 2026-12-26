using ObsidianMM.Application.Mods;
using ObsidianMM.Core.Games;
using ObsidianMM.Core.Installation;
using ObsidianMM.Desktop.ViewModels;
using ObsidianMM.Games;
using ObsidianMM.Games.Classification;

namespace ObsidianMM.Desktop.Tests;

/// <summary>My Mods remembers each game's filter and sort between runs.</summary>
public class MyModsViewMemoryTests
{
    private static readonly KnownInstallation Game = new(3, GameProfiles.BlackMythWukong.AdapterId, @"C:\Games\Fixture", DetectionSource.Manual, "b1");
    private static readonly KnownInstallation Other = new(4, GameProfiles.BlackMythWukong.AdapterId, @"C:\Games\Other", DetectionSource.Manual, "b1");

    private static readonly InstalledMod[] Mods =
    [
        new(1, 1, "Zeta", new string('a', 64), "Mod1.zip", true, 1),
        new(2, 2, "alpha", new string('a', 64), "Mod2.zip", false, 1),
        new(3, 3, "Beta", new string('a', 64), "Mod3.zip", true, 1),
    ];

    private static MyModsViewModel Create(TestActiveGame active, IModListViewStore store) =>
        new(new FakeStager(), new FakeFilePicker(), new ArchiveClassificationQuery(new UnrealPackageClassifier(), GameProfiles.All), active, null, null, null,
            new LifecycleFlowTests.FakeLifecycle(Mods), listViews: store);

    [Fact]
    public void Choosing_a_filter_and_sort_saves_them_for_that_game()
    {
        var store = new FakeListViewStore();
        var vm = Create(new TestActiveGame(Game), store);

        vm.Installed.Filter = InstalledModFilter.Enabled;
        vm.Installed.Sort = InstalledModSort.Name;

        Assert.Equal(new ModListView("Enabled", "Name"), store.Views[Game.Id]);
    }

    [Fact]
    public void The_next_run_opens_with_the_saved_filter_and_sort()
    {
        var store = new FakeListViewStore();
        store.Views[Game.Id] = new ModListView("Enabled", "Name");

        var vm = Create(new TestActiveGame(Game), store);

        Assert.Equal(InstalledModFilter.Enabled, vm.Installed.Filter);
        Assert.Equal(InstalledModSort.Name, vm.Installed.Sort);
        Assert.Equal(new[] { 3L, 1L }, vm.Installed.ShownMods.Select(r => r.Mod.ModVersionId).ToArray());
        Assert.True(vm.Installed.FilterOptions.Single(o => o.Filter == InstalledModFilter.Enabled).IsSelected);
        Assert.True(vm.Installed.SortOptions.Single(o => o.Sort == InstalledModSort.Name).IsSelected);
    }

    [Fact]
    public void Each_game_opens_with_its_own_saved_view()
    {
        var store = new FakeListViewStore();
        store.Views[Game.Id] = new ModListView("Disabled", "Name");
        var active = new TestActiveGame(Other);
        var vm = Create(active, store);
        Assert.Equal(InstalledModFilter.All, vm.Installed.Filter);

        active.Switch(Game);

        Assert.Equal(InstalledModFilter.Disabled, vm.Installed.Filter);
        Assert.Equal(InstalledModSort.Name, vm.Installed.Sort);
    }

    [Theory]
    [InlineData("Nonsense", "AlsoNonsense")]
    [InlineData("", "")]
    [InlineData("99", "7")]
    public void A_saved_view_that_isnt_understood_falls_back_to_all_and_load_order(string filter, string sort)
    {
        var store = new FakeListViewStore();
        store.Views[Game.Id] = new ModListView(filter, sort);

        var vm = Create(new TestActiveGame(Game), store);

        Assert.Equal(InstalledModFilter.All, vm.Installed.Filter);
        Assert.Equal(InstalledModSort.LoadOrder, vm.Installed.Sort);
        Assert.Equal(new[] { 1L, 2L, 3L }, vm.Installed.ShownMods.Select(r => r.Mod.ModVersionId).ToArray());
    }

    private sealed class FakeListViewStore : IModListViewStore
    {
        public Dictionary<long, ModListView> Views { get; } = [];

        public ModListView? Load(long installationId) => Views.GetValueOrDefault(installationId);

        public void Save(long installationId, ModListView view) => Views[installationId] = view;
    }
}
