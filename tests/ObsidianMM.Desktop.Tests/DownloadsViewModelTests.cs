using ObsidianMM.Core.Downloads;
using ObsidianMM.Core.Text;
using ObsidianMM.Desktop.ViewModels;
using ObsidianMM.Providers.Nexus;

namespace ObsidianMM.Desktop.Tests;

public class DownloadsViewModelTests
{
    private static DownloadJob Job(long id, DownloadState state, string? sha = null, string? error = null) =>
        new(id, "nexus", $"nxm://blackmythwukong/mods/1/files/{id}", $"File{id}.zip", state, 2 * 1024 * 1024, 1024 * 1024, sha, error, DateTimeOffset.UtcNow);

    [Fact]
    public void Rows_offer_the_actions_that_fit_their_state()
    {
        var queue = new FakeQueue(
            Job(1, DownloadState.Running),
            Job(2, DownloadState.Waiting, error: "Link expired."),
            Job(3, DownloadState.Completed, sha: new string('a', 64)));
        var vm = new DownloadsViewModel(queue, new FakeFolders(), null, new FakeFolderPicker());

        var running = vm.Queue.Single(r => r.Job.Id == 1);
        var waiting = vm.Queue.Single(r => r.Job.Id == 2);
        var done = vm.Queue.Single(r => r.Job.Id == 3);

        Assert.True(running.CanCancel);
        Assert.False(running.CanRetry);
        Assert.Contains("50%", running.Detail, StringComparison.Ordinal);
        Assert.True(waiting.CanRetry);
        Assert.False(waiting.CanCancel);
        Assert.Contains("Link expired.", waiting.Detail, StringComparison.Ordinal);
        Assert.True(done.CanCheck);
        Assert.Equal("Downloaded", done.State);
    }

    [Fact]
    public void Cancel_retry_and_check_go_to_the_queue_and_my_mods()
    {
        var queue = new FakeQueue(Job(1, DownloadState.Running), Job(3, DownloadState.Completed, sha: new string('a', 64)));
        var vm = new DownloadsViewModel(queue, new FakeFolders(), null, new FakeFolderPicker());
        string? handed = null;
        vm.ArchiveReady += (_, path) => handed = path;

        vm.Queue.Single(r => r.Job.Id == 1).CancelCommand.Execute(null);
        vm.Queue.Single(r => r.Job.Id == 3).CheckCommand.Execute(null);

        Assert.Equal(1, queue.Cancelled);
        Assert.Equal(@"C:\Library\File3.zip", handed);
    }

    [Fact]
    public void Progress_updates_do_not_rebuild_the_list()
    {
        var queue = new FakeQueue(Job(1, DownloadState.Running));
        var vm = new DownloadsViewModel(queue, new FakeFolders(), null, new FakeFolderPicker());
        var row = vm.Queue[0];

        queue.Raise(new QueueUpdate(Job(1, DownloadState.Running), 2 * 1024 * 1024));

        Assert.Same(row, vm.Queue[0]);
        Assert.Contains("100%", row.Detail, StringComparison.Ordinal);
    }

    [Fact]
    public void Download_progress_becomes_determinate_when_the_provider_reports_size()
    {
        var job = Job(1, DownloadState.Running) with { BytesTotal = null, FileName = string.Empty };
        var queue = new FakeQueue(job);
        var vm = new DownloadsViewModel(queue, new FakeFolders(), null, new FakeFolderPicker());

        Assert.True(Assert.Single(vm.Queue).IsProgressIndeterminate);

        queue.Raise(new QueueUpdate(job with { BytesTotal = 2000, FileName = "Mod.zip" }, 500));
        var row = Assert.Single(vm.Queue);
        Assert.Equal("Mod.zip", row.Name);
        Assert.False(row.IsProgressIndeterminate);
        Assert.Equal(25, row.ProgressPercent);
    }

    [Fact]
    public void A_failed_download_without_a_link_explains_how_to_continue()
    {
        var queue = new FakeQueue(Job(1, DownloadState.Failed, error: "Connection lost.")) { HasRetryLink = false };
        var vm = new DownloadsViewModel(queue, new FakeFolders(), null, new FakeFolderPicker());

        var row = Assert.Single(vm.Queue);
        Assert.False(row.CanRetry);
        Assert.True(row.NeedsFreshLink);
        Assert.Equal("Connection lost.", row.IssueText);
        row.RetryCommand.Execute(null);
        Assert.Equal(0, queue.Retried);
    }

    [Fact]
    public void Shell_status_counts_only_running_downloads_as_downloading()
    {
        var waiting = Job(1, DownloadState.Waiting);
        var running = Job(2, DownloadState.Running);
        var vm = new DownloadsViewModel(new FakeQueue(waiting, running), new FakeFolders(), null, new FakeFolderPicker());
        var shell = new ShellViewModel(new TaskCenterViewModel(), new AppearanceViewModel(new FakeSettingsStore(), new FakeThemeApplier()),
            TestShell.CreateGames(), TestShell.CreateMyMods(), downloads: vm);

        Assert.Equal("1 downloading", shell.StatusDownloadsText);
        vm.Queue.Remove(vm.Queue.Single(row => row.Job.Id == running.Id));
        Assert.Equal("Downloads waiting", shell.StatusDownloadsText);
    }

    [Theory]
    [InlineData(500L, "500 B")]
    [InlineData(20_480L, "20 KB")]
    [InlineData(5_242_880L, "5.0 MB")]
    [InlineData(3_221_225_472L, "3.00 GB")]
    public void Sizes_use_readable_units(long bytes, string expected)
    {
        using var culture = new CultureScope("en-US");
        Assert.Equal(expected, ByteSize.FormatProgress(bytes));
    }

    [Fact]
    public void Section_headings_count_their_items()
    {
        // Original Glass kit (10_Downloads.png): "Active Downloads (4)", "Completed Downloads (27)", with real counts only.
        var vm = new DownloadsViewModel(new FakeQueue(Job(1, DownloadState.Running), Job(2, DownloadState.Completed, sha: new string('a', 64))),
            new FakeFolders(), null, new FakeFolderPicker());
        Assert.Equal("Queue · 2", vm.QueueTitle);
        Assert.Equal("Found archives", vm.FoundTitle);

        var empty = new DownloadsViewModel(new FakeQueue(), new FakeFolders(), null, new FakeFolderPicker());
        Assert.Equal("Queue", empty.QueueTitle);
    }

    [Fact]
    public void Adding_and_removing_a_watched_folder()
    {
        var folders = new FakeFolders();
        var vm = new DownloadsViewModel(new FakeQueue(), folders, null, new FakeFolderPicker(@"C:\Users\me\Downloads"));

        vm.AddFolderCommand.Execute(null);
        Assert.Equal(@"C:\Users\me\Downloads", Assert.Single(vm.Folders).Path);
        Assert.StartsWith("Watching", vm.StatusText, StringComparison.Ordinal);

        vm.RemoveFolderCommand.Execute(vm.Folders[0]);
        Assert.Single(vm.Folders);
        vm.CancelRemoveFolderCommand.Execute(null);
        Assert.False(vm.ConfirmRemoveFolderCommand.CanExecute(null));
        Assert.Single(vm.Folders);

        vm.RemoveFolderCommand.Execute(vm.Folders[0]);
        vm.ConfirmRemoveFolderCommand.Execute(null);
        Assert.Empty(vm.Folders);
    }

    [Fact]
    public void Cancelled_folder_picker_changes_nothing()
    {
        var folders = new FakeFolders();
        var vm = new DownloadsViewModel(new FakeQueue(), folders, null, new FakeFolderPicker(null));

        vm.AddFolderCommand.Execute(null);

        Assert.Empty(vm.Folders);
    }

    internal sealed class FakeQueue(params DownloadJob[] jobs) : IDownloadQueue
    {
        public int Cancelled { get; private set; }

        public int Retried { get; private set; }

        public bool HasRetryLink { get; init; } = true;

        public event EventHandler<QueueUpdate>? Changed;

        public event EventHandler<NexusDownloadResult>? Completed
        {
            add { }
            remove { }
        }

        public void Raise(QueueUpdate update) => Changed?.Invoke(this, update);

        public EnqueueResult Enqueue(NxmLink link) => new(EnqueueOutcome.Queued, 1, "ok");

        public bool CanCancel(long jobId) => jobs.Any(job =>
            job.Id == jobId && job.State is DownloadState.Running or DownloadState.Pending);

        public bool Cancel(long jobId)
        {
            Cancelled++;
            return true;
        }

        public bool CanRetry(DownloadJob job) => HasRetryLink &&
            job.State is DownloadState.Failed or DownloadState.Waiting or DownloadState.Cancelled or DownloadState.RecoveryBlocked;

        public EnqueueResult Retry(long jobId)
        {
            Retried++;
            return new(EnqueueOutcome.Queued, jobId, "ok");
        }

        public IReadOnlyList<DownloadJob> Recent(int max) => jobs;

        public string? LibraryPathFor(DownloadJob job) => job.ArchiveSha256 is null ? null : @"C:\Library\" + job.FileName;
    }

    internal sealed class FakeFolders : IWatchedFolderStore
    {
        private readonly List<WatchedFolder> _folders = [];

        public IReadOnlyList<WatchedFolder> ListFolders() => _folders.ToList();

        public WatchedFolder AddFolder(string path)
        {
            var folder = new WatchedFolder(_folders.Count + 1, path);
            _folders.Add(folder);
            return folder;
        }

        public void RemoveFolder(long id) => _folders.RemoveAll(f => f.Id == id);

        public (FoundArchive Archive, bool IsNew) RecordFound(string folderPath, string fileName, long sizeBytes, string archiveSha256) =>
            throw new NotSupportedException();

        public IReadOnlyList<FoundArchive> ListFound(int max) => [];

        public void Dismiss(long id)
        {
        }
    }

    private sealed class CultureScope : IDisposable
    {
        private readonly System.Globalization.CultureInfo _previous = System.Globalization.CultureInfo.CurrentCulture;

        public CultureScope(string name) => System.Globalization.CultureInfo.CurrentCulture = new System.Globalization.CultureInfo(name);

        public void Dispose() => System.Globalization.CultureInfo.CurrentCulture = _previous;
    }
}
