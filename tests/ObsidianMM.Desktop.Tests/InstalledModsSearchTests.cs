using ObsidianMM.Application.Mods;
using ObsidianMM.Core.Games;
using ObsidianMM.Core.Installation;
using ObsidianMM.Core.Lifecycle;
using ObsidianMM.Desktop.ViewModels;
using ObsidianMM.Games;
using ObsidianMM.Games.Classification;

namespace ObsidianMM.Desktop.Tests;

/// <summary>S09: search across installed mods, and a shown list that stays short however many mods there are.</summary>
public class InstalledModsSearchTests
{
    private static readonly KnownInstallation Game = new(3, GameProfiles.BlackMythWukong.AdapterId, @"C:\Games\Fixture", DetectionSource.Manual, "b1");

    private static (InstalledModsViewModel Vm, LifecycleFlowTests.FakeLifecycle Lifecycle) Create(IEnumerable<InstalledMod> mods)
    {
        var lifecycle = new LifecycleFlowTests.FakeLifecycle([.. mods]);
        var page = new MyModsViewModel(new FakeStager(), new FakeFilePicker(), new ArchiveClassificationQuery(new UnrealPackageClassifier(), GameProfiles.All), new TestActiveGame(Game), null, null, null, lifecycle);
        return (page.Installed, lifecycle);
    }

    private static InstalledMod Mod(long id, string name) => new(id, id, name, new string('a', 64), $"Mod{id}.zip", true, 1);

    private static IEnumerable<InstalledMod> Numbered(int count) => Enumerable.Range(1, count).Select(i => Mod(i, $"Mod {i}"));

    [Fact]
    public void A_short_list_can_be_searched()
    {
        var (vm, _) = Create(Numbered(5));

        Assert.True(vm.CanSearch);
        Assert.Equal(vm.InstalledMods, vm.ShownMods);
        Assert.False(vm.HasShownSummary);
        vm.SearchText = "Mod 3";
        Assert.Equal("Mod 3", Assert.Single(vm.ShownMods).Name);
    }

    [Fact]
    public void Empty_library_cannot_be_searched()
    {
        var (vm, _) = Create([]);
        Assert.False(vm.CanSearch);
        Assert.Empty(vm.ShownMods);
    }

    [Fact]
    public void Typing_filters_the_shown_list_and_keeps_every_installed_mod()
    {
        var (vm, _) = Create(Numbered(10).Append(Mod(11, "Better Armor")).Append(Mod(12, "Armor Dyes")));
        Assert.True(vm.CanSearch);

        vm.SearchText = "armor";

        Assert.Equal(new[] { "Better Armor", "Armor Dyes" }, vm.ShownMods.Select(r => r.Name));
        Assert.Equal(12, vm.InstalledMods.Count);
        Assert.Equal("Showing 2 of 12 installed mods.", vm.ShownSummary);

        vm.SearchText = string.Empty;
        Assert.Equal(12, vm.ShownMods.Count);
        Assert.False(vm.HasShownSummary);
    }

    [Fact]
    public void A_search_without_matches_says_so()
    {
        var (vm, _) = Create(Numbered(12));

        vm.SearchText = "  cloak ";

        Assert.Empty(vm.ShownMods);
        Assert.Equal("No installed mod matches \"cloak\".", vm.ShownSummary);
    }

    [Fact]
    public void A_long_list_shows_the_first_rows_and_says_how_to_find_the_others()
    {
        var (vm, _) = Create(Numbered(250));

        Assert.Equal(InstalledModsViewModel.MaxShown, vm.ShownMods.Count);
        Assert.Equal("Mod 1", vm.ShownMods[0].Name);
        Assert.Equal("Showing the first 200 of 250 installed mods. Search to find the others.", vm.ShownSummary);

        vm.SearchText = "mod";
        Assert.Equal("Showing the first 200 of 250 matching mods. Refine the search to see the others.", vm.ShownSummary);

        vm.SearchText = "mod 249";
        Assert.Equal("Mod 249", Assert.Single(vm.ShownMods).Name);
    }

    [Fact]
    public async Task Bulk_actions_use_only_selected_mods_that_are_shown()
    {
        var (vm, lifecycle) = Create(Numbered(10).Append(Mod(11, "Better Armor")));
        vm.InstalledMods[0].IsSelected = true;   // Mod 1
        vm.InstalledMods[10].IsSelected = true;  // Better Armor

        vm.SearchText = "armor";
        await vm.DisableSelectedCommand.ExecuteAsync(null);

        Assert.Equal(new long[] { 11 }, lifecycle.LastIds);
    }

    [Fact]
    public void The_search_is_kept_when_the_list_is_reloaded()
    {
        var (vm, _) = Create(Numbered(10).Append(Mod(11, "Better Armor")));
        vm.SearchText = "armor";

        vm.RefreshInstalled();

        Assert.Equal("Better Armor", Assert.Single(vm.ShownMods).Name);
    }
}
