using ObsidianMM.Application.Mods;
using ObsidianMM.Core.Games;
using ObsidianMM.Core.Installation;
using ObsidianMM.Core.Lifecycle;
using ObsidianMM.Desktop.ViewModels;
using ObsidianMM.Games;
using ObsidianMM.Games.Classification;

namespace ObsidianMM.Desktop.Tests;

/// <summary>The details pane on My Mods: one mod's facts and the files it put in the game folder.</summary>
public class MyModsDetailsTests
{
    private static readonly KnownInstallation Game = new(3, GameProfiles.BlackMythWukong.AdapterId, @"C:\Games\Fixture", DetectionSource.Manual, "b1");

    private static InstalledMod Mod(long id, bool enabled = true) =>
        new(id, id, $"Mod {id}", new string('a', 64), $"Mod{id}.zip", enabled, 1) { VersionLabel = "1.2" };

    private static ModFileRecord Rec(long id, string path, long size = 2048) => new(id, path, new string('b', 64), size);

    private static (MyModsViewModel Vm, LifecycleFlowTests.FakeLifecycle Lifecycle, TestActiveGame Active) Create(params InstalledMod[] mods)
    {
        var lifecycle = new LifecycleFlowTests.FakeLifecycle(mods);
        var active = new TestActiveGame(Game);
        var vm = new MyModsViewModel(new FakeStager(), new FakeFilePicker(), new ArchiveClassificationQuery(new UnrealPackageClassifier(), GameProfiles.All), active, null, null, null, lifecycle);
        return (vm, lifecycle, active);
    }

    [Fact]
    public void Details_show_the_mod_and_the_files_it_put_in_the_game_folder()
    {
        var (vm, lifecycle, _) = Create(Mod(1), Mod(2));
        lifecycle.Files[1] = [Rec(1, @"b1\Content\Paks\~mods\Mod1_P.pak"), Rec(2, @"b1\Content\Paks\~mods\Mod1_P.utoc", 512)];
        var row = vm.Installed.InstalledMods[0];

        row.ShowDetailsCommand.Execute(null);

        Assert.True(vm.Installed.HasDetails);
        Assert.Same(row, vm.Installed.DetailsRow);
        Assert.Equal(2, vm.Installed.DetailsFiles.Count);
        Assert.StartsWith(@"b1\Content\Paks\~mods\Mod1_P.pak", vm.Installed.DetailsFiles[0], StringComparison.Ordinal);
        Assert.Contains("2 file(s)", vm.Installed.DetailsFilesSummary, StringComparison.Ordinal);
    }

    [Fact]
    public void Close_hides_the_details()
    {
        var (vm, _, _) = Create(Mod(1));
        vm.Installed.InstalledMods[0].ShowDetailsCommand.Execute(null);

        vm.Installed.CloseDetailsCommand.Execute(null);

        Assert.False(vm.Installed.HasDetails);
        Assert.Null(vm.Installed.DetailsRow);
        Assert.Empty(vm.Installed.DetailsFiles);
    }

    [Fact]
    public void Details_follow_the_same_mod_when_the_list_is_reloaded()
    {
        var (vm, _, _) = Create(Mod(1), Mod(2));
        vm.Installed.InstalledMods[1].ShowDetailsCommand.Execute(null);

        vm.Installed.RefreshInstalled();

        Assert.True(vm.Installed.HasDetails);
        Assert.Equal(2, vm.Installed.DetailsRow!.Mod.ModVersionId);
        Assert.Same(vm.Installed.InstalledMods[1], vm.Installed.DetailsRow);
    }

    [Fact]
    public void Details_close_when_another_game_is_chosen()
    {
        var (vm, _, active) = Create(Mod(1));
        vm.Installed.InstalledMods[0].ShowDetailsCommand.Execute(null);

        active.Switch(null);

        Assert.False(vm.Installed.HasDetails);
    }

    [Fact]
    public void A_long_file_list_shows_the_first_200_and_says_how_many_more()
    {
        var (vm, lifecycle, _) = Create(Mod(1));
        lifecycle.Files[1] = Enumerable.Range(1, 250).Select(i => Rec(i, $@"b1\Content\Paks\~mods\File{i:000}.pak")).ToList();

        vm.Installed.InstalledMods[0].ShowDetailsCommand.Execute(null);

        Assert.Equal(201, vm.Installed.DetailsFiles.Count);
        Assert.Equal("…and 50 more", vm.Installed.DetailsFiles[^1]);
        Assert.Contains("250 file(s)", vm.Installed.DetailsFilesSummary, StringComparison.Ordinal);
    }
}
