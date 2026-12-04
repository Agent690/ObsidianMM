using ObsidianMM.Core.Downloads;
using ObsidianMM.Core.Storage;
using ObsidianMM.Desktop.Navigation;
using ObsidianMM.Desktop.Platform;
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
        var vm = new NexusViewModel(nexus, new FakeQueue());

        Assert.False(vm.IsConnected);
        Assert.Contains("Nothing is sent", vm.AccountText, StringComparison.Ordinal);
        Assert.False(vm.ConnectCommand.CanExecute(null));
        Assert.Equal(0, nexus.Calls);
    }

    [Fact]
    public async Task Connect_uses_the_key_once_and_then_forgets_it()
    {
        var nexus = new FakeNexus();
        var vm = new NexusViewModel(nexus, new FakeQueue()) { ApiKey = "secret-key-1234567890" };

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
        var queue = new FakeQueue();
        var vm = new NexusViewModel(nexus, queue);

        await vm.HandleLinkAsync("https://example.com/not-a-link");

        Assert.Equal(0, queue.Enqueued);
        Assert.Contains("not a Nexus Mods download link", vm.DownloadText, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Link_without_an_account_offers_the_browser_instead()
    {
        var nexus = new FakeNexus();
        var browser = new FakeBrowser();
        var queue = new FakeQueue();
        var vm = new NexusViewModel(nexus, queue, browser: browser);

        await vm.HandleLinkAsync(Link);

        Assert.Equal(0, queue.Enqueued);
        Assert.True(vm.HasFallback);
        vm.OpenInBrowserCommand.Execute(null);
        Assert.Equal("https://www.nexusmods.com/blackmythwukong/mods/123?tab=files", browser.Opened!.AbsoluteUri);
    }

    [Fact]
    public async Task Link_is_added_to_the_queue()
    {
        var queue = new FakeQueue();
        var vm = new NexusViewModel(new FakeNexus { Connected = true }, queue) { LinkInput = Link };
        var shown = false;
        vm.ShowDownloads += (_, _) => shown = true;

        await vm.DownloadLinkCommand.ExecuteAsync(null);
        vm.OpenDownloadsCommand.Execute(null);

        Assert.Equal(1, queue.Enqueued);
        Assert.Equal("Added to the download queue.", vm.DownloadText);
        Assert.Equal(string.Empty, vm.LinkInput);
        Assert.True(shown);
    }

    [Fact]
    public void External_link_needs_confirmation_and_keeps_credentials_out_of_the_review()
    {
        var queue = new FakeQueue();
        var vm = new NexusViewModel(new FakeNexus { Connected = true }, queue);

        vm.ReceiveExternalLink(Link);
        vm.ReceiveExternalLink(Link.Replace("files/456", "files/789", StringComparison.Ordinal));

        Assert.Equal(0, queue.Enqueued);
        Assert.True(vm.HasExternalLink);
        Assert.Contains("/files/456", vm.ExternalLinkText, StringComparison.Ordinal);
        Assert.DoesNotContain("key=", vm.ExternalLinkText, StringComparison.Ordinal);
        Assert.Empty(vm.LinkInput);

        vm.ConfirmExternalLinkCommand.Execute(null);
        vm.ConfirmExternalLinkCommand.Execute(null);

        Assert.Equal(1, queue.Enqueued);
        Assert.False(vm.HasExternalLink);
    }

    [Fact]
    public void Dismissing_an_external_link_does_not_queue_it()
    {
        var queue = new FakeQueue();
        var vm = new NexusViewModel(new FakeNexus { Connected = true }, queue);
        vm.ReceiveExternalLink(Link);
        vm.DismissExternalLinkCommand.Execute(null);

        Assert.False(vm.HasExternalLink);
        Assert.False(vm.ConfirmExternalLinkCommand.CanExecute(null));
        Assert.Equal(0, queue.Enqueued);
    }

    [Fact]
    public async Task Browser_actions_are_opt_in_and_never_include_link_credentials()
    {
        var nexus = new FakeNexus { Connected = true };
        var browser = new FakeBrowser();
        var vm = new NexusViewModel(nexus, new FakeQueue(), browser: browser);

        Assert.Equal("Personal key saved", vm.AccountStateText);
        await vm.HandleLinkAsync(Link);
        Assert.Null(browser.Opened);
        vm.OpenInBrowserCommand.Execute(null);
        Assert.Equal("https://www.nexusmods.com/blackmythwukong/mods/123?tab=files", browser.Opened!.AbsoluteUri);

        vm.BrowseNexusCommand.Execute(null);
        Assert.Equal("https://www.nexusmods.com/", browser.Opened!.AbsoluteUri);
        Assert.Equal(0, nexus.Calls);
    }

    [Fact]
    public async Task File_already_downloaded_goes_straight_to_my_mods()
    {
        var vm = new NexusViewModel(new FakeNexus { Connected = true }, new FakeQueue { AlreadyDownloaded = true });
        string? handedOver = null;
        vm.ArchiveReady += (_, path) => handedOver = path;

        await vm.HandleLinkAsync(Link);
        Assert.True(vm.HasResult);
        vm.CheckInMyModsCommand.Execute(null);

        Assert.Equal(@"C:\Library\archives\ab\abc.zip", handedOver);
    }

    [Fact]
    public void Protocol_handler_is_changed_only_when_the_user_toggles_it()
    {
        var protocol = new FakeProtocol { Current = "\"C:\\Vortex\\Vortex.exe\" -d \"%1\"" };
        var vm = new NexusViewModel(new FakeNexus(), new FakeQueue(), protocol);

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
        var nexus = new NexusViewModel(new FakeNexus { Connected = true }, new FakeQueue { AlreadyDownloaded = true });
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

        public Task<NexusDownloadResult> DownloadAsync(NxmLink link, long? jobId, IProgress<long>? progress, CancellationToken cancellationToken)
        {
            Calls++;
            return Task.FromResult(new NexusDownloadResult(1, new StoredArchive(new string('a', 64), 10, "archives/ab/abc.zip"),
                @"C:\Library\archives\ab\abc.zip", "Cloak.zip", "Cloak", link));
        }
    }

    private sealed class FakeQueue : IDownloadQueue
    {
        public bool AlreadyDownloaded { get; init; }

        public int Enqueued { get; private set; }

        public event EventHandler<QueueUpdate>? Changed
        {
            add { }
            remove { }
        }

        public event EventHandler<NexusDownloadResult>? Completed
        {
            add { }
            remove { }
        }

        public EnqueueResult Enqueue(NxmLink link)
        {
            Enqueued++;
            return AlreadyDownloaded
                ? new EnqueueResult(EnqueueOutcome.AlreadyDownloaded, 1, "Cloak.zip is already downloaded.", @"C:\Library\archives\ab\abc.zip")
                : new EnqueueResult(EnqueueOutcome.Queued, 1, "Added to the download queue.");
        }

        public bool CanCancel(long jobId) => false;

        public bool Cancel(long jobId) => false;

        public bool CanRetry(DownloadJob job) => false;

        public EnqueueResult Retry(long jobId) => new(EnqueueOutcome.Refused, jobId, "no");

        public IReadOnlyList<DownloadJob> Recent(int max) => [];

        public string? LibraryPathFor(DownloadJob job) => null;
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
