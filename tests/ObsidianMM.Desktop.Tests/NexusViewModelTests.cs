using ObsidianMM.Core.Downloads;
using ObsidianMM.Core.Storage;
using ObsidianMM.Desktop.Navigation;
using ObsidianMM.Desktop.Nexus;
using ObsidianMM.Desktop.ViewModels;
using ObsidianMM.Providers.Nexus;

namespace ObsidianMM.Desktop.Tests;

public class NexusViewModelTests
{
    private const string Link = "nxm://blackmythwukong/mods/123/files/456?key=abc&expires=4102444800";

    [Fact]
    public void Starts_disconnected_and_sends_nothing()
    {
        var nexus = new FakeNexus();
        var vm = new NexusViewModel(nexus, new FakeJobs());

        Assert.False(vm.IsConnected);
        Assert.Contains("Nothing is sent", vm.AccountText, StringComparison.Ordinal);
        Assert.False(vm.ConnectCommand.CanExecute(null));
        Assert.Equal(0, nexus.Calls);
    }

    [Fact]
    public async Task Connect_uses_the_key_once_and_then_forgets_it()
    {
        var nexus = new FakeNexus();
        var vm = new NexusViewModel(nexus, new FakeJobs()) { ApiKey = "secret-key-1234567890" };

        await vm.ConnectCommand.ExecuteAsync(null);

        Assert.Equal("secret-key-1234567890", nexus.ConnectedWith);
        Assert.Equal(string.Empty, vm.ApiKey);
        Assert.True(vm.IsConnected);
        Assert.StartsWith("Connected as Tester", vm.StatusText, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Invalid_link_is_rejected_without_contacting_nexus()
    {
        var nexus = new FakeNexus { Connected = true };
        var vm = new NexusViewModel(nexus, new FakeJobs());

        await vm.HandleLinkAsync("https://example.com/not-a-link");

        Assert.Equal(0, nexus.Calls);
        Assert.Contains("not a Nexus Mods download link", vm.DownloadText, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Link_without_an_account_offers_the_browser_instead()
    {
        var nexus = new FakeNexus();
        var browser = new FakeBrowser();
        var vm = new NexusViewModel(nexus, new FakeJobs(), browser: browser);

        await vm.HandleLinkAsync(Link);

        Assert.Equal(0, nexus.Calls);
        Assert.True(vm.HasFallback);
        vm.OpenInBrowserCommand.Execute(null);
        Assert.Equal("https://www.nexusmods.com/blackmythwukong/mods/123?tab=files", browser.Opened!.AbsoluteUri);
    }

    [Fact]
    public async Task Finished_download_goes_to_my_mods_for_checking()
    {
        var nexus = new FakeNexus { Connected = true };
        var vm = new NexusViewModel(nexus, new FakeJobs());
        string? handedOver = null;
        vm.ArchiveReady += (_, path) => handedOver = path;

        await vm.HandleLinkAsync(Link);
        Assert.True(vm.HasResult);
        vm.CheckInMyModsCommand.Execute(null);

        Assert.Equal(@"C:\Library\archives\ab\abc.zip", handedOver);
        Assert.StartsWith("Downloaded Cloak.zip", vm.DownloadText, StringComparison.Ordinal);
    }

    [Fact]
    public void Protocol_handler_is_changed_only_when_the_user_toggles_it()
    {
        var protocol = new FakeProtocol { Current = "\"C:\\Vortex\\Vortex.exe\" -d \"%1\"" };
        var vm = new NexusViewModel(new FakeNexus(), new FakeJobs(), protocol);

        Assert.False(vm.HandlesProtocol);
        Assert.Contains("Another app", vm.ProtocolText, StringComparison.Ordinal);
        Assert.Equal(0, protocol.Changes);

        vm.HandlesProtocol = true;
        Assert.True(vm.HandlesProtocol);
        vm.HandlesProtocol = false;
        Assert.False(vm.HandlesProtocol);
        Assert.Equal(2, protocol.Changes);
    }

    [Fact]
    public async Task Shell_takes_a_finished_download_to_my_mods()
    {
        var stager = new FakeStager();
        var nexus = new NexusViewModel(new FakeNexus { Connected = true }, new FakeJobs());
        var shell = new ShellViewModel(new TaskCenterViewModel(), new AppearanceViewModel(new FakeSettingsStore(), new FakeThemeApplier()),
            TestShell.CreateGames(), TestShell.CreateMyMods(stager), nexus);
        await nexus.HandleLinkAsync(Link);

        nexus.CheckInMyModsCommand.Execute(null);
        for (var i = 0; i < 100 && stager.Staged.IsEmpty; i++)
        {
            await Task.Delay(20);
        }

        Assert.Equal(PageKey.MyMods, shell.CurrentPage.Key);
        Assert.Equal(@"C:\Library\archives\ab\abc.zip", Assert.Single(stager.Staged));
        Assert.Same(nexus, shell.Pages.Single(p => p.Key == PageKey.NexusMods).Body);
    }

    private sealed class FakeNexus : INexus
    {
        public bool Connected { get; set; }

        public int Calls { get; private set; }

        public string? ConnectedWith { get; private set; }

        public bool IsConnected => Connected;

        public string? AccountSummary => Connected ? "Tester" : null;

        public NexusRateLimit? RateLimit => null;

        public Task<NexusUser> ConnectAsync(string apiKey, CancellationToken cancellationToken)
        {
            Calls++;
            ConnectedWith = apiKey;
            Connected = true;
            return Task.FromResult(new NexusUser(1, "Tester", false, false));
        }

        public Task<NexusUser> RecheckAsync(CancellationToken cancellationToken)
        {
            Calls++;
            return Task.FromResult(new NexusUser(1, "Tester", false, false));
        }

        public void Disconnect() => Connected = false;

        public Task<NexusDownloadResult> DownloadAsync(NxmLink link, IProgress<long>? progress, CancellationToken cancellationToken)
        {
            Calls++;
            return Task.FromResult(new NexusDownloadResult(1, new StoredArchive(new string('a', 64), 10, "archives/ab/abc.zip"),
                @"C:\Library\archives\ab\abc.zip", "Cloak.zip", "Cloak", link));
        }
    }

    private sealed class FakeJobs : IDownloadJobStore
    {
        public DownloadJob Create(string provider, string redactedSource, string fileName, long? bytesTotal) =>
            new(1, provider, redactedSource, fileName, DownloadState.Pending, bytesTotal, 0, null, null, DateTimeOffset.UtcNow);

        public void Update(long id, DownloadState state, long bytesDone, string? archiveSha256 = null, string? error = null)
        {
        }

        public IReadOnlyList<DownloadJob> ListRecent(int max) => [];

        public int PauseInterrupted() => 0;
    }

    private sealed class FakeBrowser : IUrlOpener
    {
        public Uri? Opened { get; private set; }

        public void Open(Uri uri) => Opened = uri;
    }

    private sealed class FakeProtocol : INxmProtocolRegistration
    {
        public string? Current { get; set; }

        public int Changes { get; private set; }

        public string? CurrentCommand() => Current;

        public bool IsOurs() => Current == "ours";

        public void Register()
        {
            Changes++;
            Current = "ours";
        }

        public void Unregister()
        {
            Changes++;
            Current = null;
        }
    }
}
