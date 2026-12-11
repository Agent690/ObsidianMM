using ObsidianMM.Core.Classification;
using ObsidianMM.Core.Games;
using ObsidianMM.Core.Installation;
using ObsidianMM.Core.Lifecycle;
using ObsidianMM.Core.Storage;
using ObsidianMM.Desktop.Navigation;
using ObsidianMM.Desktop.Platform;
using ObsidianMM.Desktop.ViewModels;
using ObsidianMM.Games;
using ObsidianMM.Games.Classification;

namespace ObsidianMM.Desktop.Tests;

public class FrameworksViewModelTests
{
    private const string Win64 = @"b1\Binaries\Win64";
    private static readonly KnownInstallation Game = new(7, GameProfiles.BlackMythWukong.AdapterId, @"C:\Games\Fixture", DetectionSource.Manual, "b1");

    private static (FrameworksViewModel Vm, FakeMods Mods) Create(KnownInstallation? game = null, Func<string, GameProfile?>? find = null)
    {
        var mods = new FakeMods();
        var active = new TestActiveGame(game);
        var myMods = new MyModsViewModel(new FakeStager(), new FakeFilePicker(), new UnrealPackageClassifier(), active);
        return (new FrameworksViewModel(active, mods, myMods, find ?? GameProfiles.Find), mods);
    }

    [Fact]
    public void Lists_the_frameworks_of_the_active_game_and_explains_the_folder_check()
    {
        var (vm, _) = Create(Game);

        Assert.Equal(new[] { "UE4SS", "CSharpLoader" }, vm.Frameworks.Select(f => f.Name));
        Assert.All(vm.Frameworks, f => Assert.Equal("Not installed.", f.StatusText));
        Assert.All(vm.Frameworks, f => Assert.Contains("Not verified", f.VerifiedText, StringComparison.Ordinal));
        Assert.False(vm.FrameworksAllowed);
        Assert.Contains("verification check", vm.FolderCheckText, StringComparison.Ordinal);
        Assert.Equal(@"b1\Binaries\Win64\dwmapi.dll and b1\Binaries\Win64\ue4ss\", vm.Frameworks[0].Layout);
    }

    [Fact]
    public void Shows_what_is_installed_and_which_mods_need_it()
    {
        var (vm, mods) = Create(Game);
        mods.Add(1, "UE4SS-3.0", enabled: true, $@"{Win64}\dwmapi.dll", $@"{Win64}\ue4ss\UE4SS.dll");
        mods.Add(2, "CoolLua", enabled: true, $@"{Win64}\ue4ss\Mods\CoolLua\Scripts\main.lua");
        mods.Add(3, "Cool", enabled: true, @"b1\Content\Paks\~mods\Cool_P.pak");

        vm.Refresh();

        Assert.StartsWith("Installed and enabled: UE4SS-3.0", vm.Frameworks[0].StatusText, StringComparison.Ordinal);
        Assert.Contains("1 installed mod(s) need it (1 enabled): CoolLua", vm.Frameworks[0].DependentsText, StringComparison.Ordinal);
        Assert.True(vm.Frameworks[0].IsInstalled);
        Assert.False(vm.Frameworks[1].IsInstalled);
        Assert.Equal("No installed mods need it.", vm.Frameworks[1].DependentsText);
    }

    [Fact]
    public void The_release_list_says_a_download_never_replaces_the_installed_copy()
    {
        // Owner's build 14 screenshot: WukongUE4SS 1.3 installed, and the list offered the official UE4SS v4.0.0.
        var (vm, mods) = Create(Game);
        mods.Add(1, "WukongUE4SS 1.3", enabled: true, $@"{Win64}\dwmapi.dll", $@"{Win64}\ue4ss\UE4SS.dll");
        vm.Refresh();

        Assert.Equal("You already have WukongUE4SS 1.3. A download is only checked and added to your library; your installed copy stays until you review and approve a change in My Mods.",
            vm.Frameworks[0].ReleasesNote);
        Assert.Equal("A download is only checked and added to your library. Nothing is installed until you review and approve it in My Mods.",
            vm.Frameworks[1].ReleasesNote);
    }

    [Fact]
    public void A_game_without_known_frameworks_offers_none()
    {
        var (vm, _) = Create(Game, _ => GameProfiles.BlackMythWukong with { Frameworks = [] });

        Assert.False(vm.HasFrameworks);
        Assert.False(vm.InstallFromArchiveCommand.CanExecute(null));
        Assert.Contains("does not know any framework", vm.FolderCheckText, StringComparison.Ordinal);
    }

    [Fact]
    public void Without_a_game_it_asks_for_one()
    {
        var (vm, _) = Create();

        Assert.False(vm.HasFrameworks);
        Assert.False(vm.InstallFromArchiveCommand.CanExecute(null));
    }

    [Fact]
    public void The_desktop_browser_allows_all_shipped_framework_homepages()
    {
        var homepages = GameProfiles.All.SelectMany(profile => profile.Frameworks)
            .Select(framework => framework.Homepage).OfType<string>().ToList();

        Assert.NotEmpty(homepages);
        Assert.All(homepages, homepage => Assert.True(ShellUrlOpener.IsAllowed(new Uri(homepage))));
    }

    [Theory]
    [InlineData("https://github.com/another/project", false)]
    [InlineData("https://github.com/UE4SS-RE/RE-UE4SS?other=1", false)]
    [InlineData("http://github.com/UE4SS-RE/RE-UE4SS", false)]
    [InlineData("https://www.nexusmods.com:444/blackmythwukong/mods/1", false)]
    [InlineData("https://www.nexusmods.com/blackmythwukong/mods/1?tab=files", true)]
    public void Browser_destinations_stay_within_the_explicit_allowlist(string url, bool allowed) =>
        Assert.Equal(allowed, ShellUrlOpener.IsAllowed(new Uri(url)));

    [Fact]
    public void The_shell_shows_the_frameworks_page_and_sends_installs_to_my_mods()
    {
        var active = new TestActiveGame(Game);
        var myMods = new MyModsViewModel(new FakeStager(), new FakeFilePicker(), new UnrealPackageClassifier(), active);
        var frameworks = new FrameworksViewModel(active, new FakeMods(), myMods, GameProfiles.Find);
        var shell = new ShellViewModel(new TaskCenterViewModel(), new AppearanceViewModel(new FakeSettingsStore(), new FakeThemeApplier()),
            TestShell.CreateGames(), myMods, null, null, frameworks);

        shell.NavigateTo(PageKey.Frameworks);
        Assert.Same(frameworks, shell.CurrentPage.Body);

        frameworks.OpenMyModsCommand.Execute(null);
        Assert.Equal(PageKey.MyMods, shell.CurrentPage.Key);
    }

    private sealed class FakeMods : IModRepository
    {
        private readonly List<(InstalledMod Mod, List<ModFileRecord> Files)> _mods = [];

        public void Add(long id, string name, bool enabled, params string[] targets) =>
            _mods.Add((new InstalledMod(id, id, name, new string('a', 64), name + ".zip", enabled, targets.Length),
                targets.Select((t, i) => new ModFileRecord(i + 1, t, new string('b', 64), 1)).ToList()));

        public IReadOnlyList<InstalledMod> ListInstalled(long installationId) => _mods.Select(m => m.Mod).ToList();

        public IReadOnlyList<ModFileRecord> GetFiles(long modVersionId) => _mods.Single(m => m.Mod.ModVersionId == modVersionId).Files;

        public RegisteredVersion RegisterPending(long installationId, string modName, StoredArchive archive, string originalFileName, IReadOnlyList<TargetFile> files, long? existingModId = null) =>
            throw new NotSupportedException();

        public void MarkInstalled(long installationId, long modVersionId) => throw new NotSupportedException();

        public void DiscardPending(long modVersionId) => throw new NotSupportedException();

        public int CleanupOrphans() => 0;

        public StoredArchive GetArchive(long modVersionId) => throw new NotSupportedException();

        public void SetEnabled(long installationId, long modVersionId, bool enabled) => throw new NotSupportedException();

        public UninstalledSnapshot RemoveInstalled(long installationId, long modVersionId) => throw new NotSupportedException();
    }
}
