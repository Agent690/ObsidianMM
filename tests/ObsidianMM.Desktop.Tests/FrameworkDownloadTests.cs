using ObsidianMM.Application.Mods;
using ObsidianMM.Core.Classification;
using ObsidianMM.Core.Games;
using ObsidianMM.Core.Installation;
using ObsidianMM.Core.Lifecycle;
using ObsidianMM.Core.Storage;
using ObsidianMM.Desktop.ViewModels;
using ObsidianMM.Games;
using ObsidianMM.Games.Classification;
using ObsidianMM.Providers.Downloads;
using ObsidianMM.Providers.GitHub;

namespace ObsidianMM.Desktop.Tests;

/// <summary>Frameworks page: download a stable release from the official GitHub repository, verified against GitHub's
/// SHA-256, then hand the file to My Mods' check. Nothing is installed from here.</summary>
public class FrameworkDownloadTests
{
    private static readonly KnownInstallation Game = new(7, GameProfiles.BlackMythWukong.AdapterId, @"C:\Games\Fixture", DetectionSource.Manual, "b1");

    private static FrameworkRelease V4 => new("v4.0.0", "v4.0.0", new DateTimeOffset(2025, 11, 12, 0, 0, 0, TimeSpan.Zero), "UE4SS_v4.0.0.zip", 7_340_032,
        new Uri("https://github.com/UE4SS-RE/RE-UE4SS/releases/download/v4.0.0/UE4SS_v4.0.0.zip"), new string('a', 64));

    private static FrameworkRelease V3 => new("v3.0.1", "v3.0.1", new DateTimeOffset(2024, 2, 14, 0, 0, 0, TimeSpan.Zero), "UE4SS_v3.0.1.zip", 5_000_000,
        new Uri("https://github.com/UE4SS-RE/RE-UE4SS/releases/download/v3.0.1/UE4SS_v3.0.1.zip"), null);

    private static (FrameworksViewModel Vm, FakeReleases Releases, FakeMods Mods) Create(FakeReleases? releases = null)
    {
        releases ??= new FakeReleases([V4, V3]);
        var mods = new FakeMods();
        var active = new TestActiveGame(Game);
        var myMods = new MyModsViewModel(new FakeStager(), new FakeFilePicker(), new ArchiveClassificationQuery(new UnrealPackageClassifier(), GameProfiles.All), active);
        return (new FrameworksViewModel(active, mods, myMods, GameProfiles.Find, null, releases), releases, mods);
    }

    [Fact]
    public async Task Listing_shows_stable_releases_and_picks_the_newest_one_with_a_checksum()
    {
        var (vm, _, _) = Create();
        var ue4ss = vm.Frameworks[0];

        Assert.True(ue4ss.ShowReleasesCommand.CanExecute(null));
        await ue4ss.ShowReleasesCommand.ExecuteAsync(null);

        Assert.Equal(2, ue4ss.Releases.Count);
        Assert.Equal("v4.0.0 · 12 Nov 2025 · UE4SS_v4.0.0.zip · 7 MB", ue4ss.Releases[0].Text);
        Assert.True(ue4ss.Releases[0].CanDownload);
        Assert.False(ue4ss.Releases[1].CanDownload);
        Assert.Equal("GitHub publishes no SHA-256 for this file, so it can't be downloaded here.", ue4ss.Releases[1].Note);
        Assert.Same(ue4ss.Releases[0], ue4ss.SelectedRelease);
        Assert.True(ue4ss.HasReleases);
    }

    [Fact]
    public async Task Download_and_check_hands_the_verified_file_to_my_mods()
    {
        var (vm, releases, _) = Create();
        string? checkedPath = null;
        vm.CheckRequested += (_, path) => checkedPath = path;
        var ue4ss = vm.Frameworks[0];
        await ue4ss.ShowReleasesCommand.ExecuteAsync(null);

        await ue4ss.DownloadCommand.ExecuteAsync(null);

        Assert.Equal("v4.0.0", releases.Downloaded?.Tag);
        Assert.Equal(@"C:\Library\tmp\downloads\UE4SS_v4.0.0.zip", checkedPath);
        Assert.Equal("Downloaded UE4SS_v4.0.0.zip and checked its SHA-256. My Mods checks it next; nothing is installed until you approve.", ue4ss.DownloadStatus);
    }

    [Fact]
    public async Task A_release_without_a_checksum_cannot_be_downloaded()
    {
        var (vm, _, _) = Create(new FakeReleases([V3]));
        var ue4ss = vm.Frameworks[0];
        await ue4ss.ShowReleasesCommand.ExecuteAsync(null);

        Assert.Null(ue4ss.SelectedRelease);
        Assert.False(ue4ss.DownloadCommand.CanExecute(null));
    }

    [Fact]
    public async Task A_release_list_that_times_out_says_so_instead_of_closing_the_app()
    {
        // BUG-030: a time-out escaped the command and WPF closed the app.
        var (vm, _, _) = Create(new FakeReleases([V4]) { ListFailure = new TaskCanceledException("The request timed out.", new TimeoutException()) });
        var ue4ss = vm.Frameworks[0];

        await ue4ss.ShowReleasesCommand.ExecuteAsync(null);

        Assert.Contains("didn't respond in time", ue4ss.DownloadStatus, StringComparison.Ordinal);
        Assert.False(ue4ss.HasReleases);
    }

    [Fact]
    public async Task A_download_that_times_out_says_so_and_nothing_is_checked()
    {
        var (vm, _, _) = Create(new FakeReleases([V4]) { Failure = new TaskCanceledException("The request timed out.", new TimeoutException()) });
        var raised = false;
        vm.CheckRequested += (_, _) => raised = true;
        var ue4ss = vm.Frameworks[0];
        await ue4ss.ShowReleasesCommand.ExecuteAsync(null);

        await ue4ss.DownloadCommand.ExecuteAsync(null);

        Assert.Contains("didn't respond in time", ue4ss.DownloadStatus, StringComparison.Ordinal);
        Assert.False(raised);
    }

    [Fact]
    public async Task A_failed_download_says_why_and_nothing_is_checked()
    {
        var failing = new FakeReleases([V4]) { Failure = new DownloadVerificationException("The downloaded file doesn't match the SHA-256 that GitHub publishes for it, so it was deleted. Nothing was installed.") };
        var (vm, _, _) = Create(failing);
        var raised = false;
        vm.CheckRequested += (_, _) => raised = true;
        var ue4ss = vm.Frameworks[0];
        await ue4ss.ShowReleasesCommand.ExecuteAsync(null);

        await ue4ss.DownloadCommand.ExecuteAsync(null);

        Assert.False(raised);
        Assert.Equal("The downloaded file doesn't match the SHA-256 that GitHub publishes for it, so it was deleted. Nothing was installed.", ue4ss.DownloadStatus);
    }

    [Fact]
    public async Task A_release_list_that_cannot_be_read_says_so()
    {
        var (vm, _, _) = Create(new FakeReleases([]) { ListFailure = new FrameworkReleaseException("GitHub didn't answer the release list (403). Try again later, or use the Official page.") });
        var ue4ss = vm.Frameworks[0];

        await ue4ss.ShowReleasesCommand.ExecuteAsync(null);

        Assert.False(ue4ss.HasReleases);
        Assert.Equal("GitHub didn't answer the release list (403). Try again later, or use the Official page.", ue4ss.DownloadStatus);
    }

    [Fact]
    public async Task The_installed_version_is_marked()
    {
        var (vm, _, mods) = Create();
        mods.Add(1, "UE4SS_v4.0.0", enabled: true, @"b1\Binaries\Win64\dwmapi.dll");
        vm.Refresh();
        var ue4ss = vm.Frameworks[0];

        await ue4ss.ShowReleasesCommand.ExecuteAsync(null);

        Assert.Equal("Installed.", ue4ss.Releases[0].Note);
    }

    [Fact]
    public void Without_the_download_service_the_page_offers_only_the_official_page()
    {
        var mods = new FakeMods();
        var active = new TestActiveGame(Game);
        var vm = new FrameworksViewModel(active, mods, new MyModsViewModel(new FakeStager(), new FakeFilePicker(), new ArchiveClassificationQuery(new UnrealPackageClassifier(), GameProfiles.All), active), GameProfiles.Find);

        Assert.False(vm.Frameworks[0].ShowReleasesCommand.CanExecute(null));
    }

    internal sealed class FakeReleases(IReadOnlyList<FrameworkRelease> list) : IFrameworkReleases
    {
        public FrameworkRelease? Downloaded { get; private set; }

        public Exception? Failure { get; init; }

        public Exception? ListFailure { get; init; }

        public Task<IReadOnlyList<FrameworkRelease>> ListAsync(FrameworkProfile framework, CancellationToken cancellationToken) =>
            ListFailure is not null ? Task.FromException<IReadOnlyList<FrameworkRelease>>(ListFailure) : Task.FromResult(list);

        public Task<string> DownloadAsync(FrameworkProfile framework, FrameworkRelease release, IProgress<long>? progress, CancellationToken cancellationToken)
        {
            if (Failure is not null)
            {
                return Task.FromException<string>(Failure);
            }

            Downloaded = release;
            return Task.FromResult(@"C:\Library\tmp\downloads\" + release.AssetName);
        }
    }

    internal sealed class FakeMods : IModRepository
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
