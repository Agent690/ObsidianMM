using System.Globalization;
using ObsidianMM.Core.Downloads;
using ObsidianMM.Core.Storage;
using ObsidianMM.Infrastructure.Downloads;
using ObsidianMM.Infrastructure.Storage;
using ObsidianMM.Integration.Tests.Storage;
using ObsidianMM.Providers.Downloads;
using ObsidianMM.Providers.Nexus;

namespace ObsidianMM.Integration.Tests.Providers;

/// <summary>Phase 13: the persistent, bounded download queue (states, dedupe, retries, cancel, restart).</summary>
public sealed class DownloadQueueTests : StorageFixture
{
    private readonly SqliteDownloadJobStore _jobs;
    private readonly FileContentLibrary _library;
    private readonly ScriptedNexus _nexus;
    private readonly List<NexusDownloadQueue> _queues = [];

    public DownloadQueueTests()
    {
        var db = CreateDatabase();
        db.Migrate();
        _jobs = new SqliteDownloadJobStore(db);
        _library = new FileContentLibrary(Paths);
        _nexus = new ScriptedNexus(_jobs, _library, Root);
    }

    private NexusDownloadQueue Queue(int maxQueued = 20, int maxAttempts = 3)
    {
        var queue = new NexusDownloadQueue(_nexus, _jobs, _library, Paths, maxQueued, maxAttempts, _ => TimeSpan.FromMilliseconds(10));
        _queues.Add(queue);
        return queue;
    }

    private static NxmLink Link(long file = 456, long expires = 4102444800)
    {
        Assert.True(NxmLink.TryParse(string.Create(CultureInfo.InvariantCulture,
            $"nxm://blackmythwukong/mods/123/files/{file}?key=k&expires={expires}"), out var link, out var error), error);
        return link!;
    }

    private static async Task Idle(NexusDownloadQueue queue)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        await queue.WhenIdleAsync(timeout.Token);
    }

    [Fact]
    public async Task Queued_download_completes_and_is_recorded()
    {
        var queue = Queue();
        NexusDownloadResult? completed = null;
        queue.Completed += (_, r) => completed = r;

        var result = queue.Enqueue(Link());
        await Idle(queue);

        Assert.Equal(EnqueueOutcome.Queued, result.Outcome);
        var job = _jobs.Get(result.JobId!.Value)!;
        Assert.Equal(DownloadState.Completed, job.State);
        Assert.Equal(1, job.Attempts);
        Assert.NotNull(completed);
        Assert.NotNull(queue.LibraryPathFor(job));
    }

    [Fact]
    public void Nothing_is_queued_without_an_account_or_with_an_expired_link()
    {
        _nexus.Connected = false;
        Assert.Equal(EnqueueOutcome.Refused, Queue().Enqueue(Link()).Outcome);

        _nexus.Connected = true;
        Assert.Equal(EnqueueOutcome.Refused, Queue().Enqueue(Link(expires: 1000)).Outcome);
        Assert.Empty(_jobs.ListRecent(10));
    }

    [Fact]
    public async Task Same_file_is_never_queued_twice()
    {
        _nexus.Gate = new SemaphoreSlim(0);
        var queue = Queue();

        var first = queue.Enqueue(Link());
        var second = queue.Enqueue(Link());
        _nexus.Gate.Release(10);
        await Idle(queue);

        Assert.Equal(EnqueueOutcome.AlreadyQueued, second.Outcome);
        Assert.Equal(first.JobId, second.JobId);
        Assert.Single(_jobs.ListRecent(10));
        Assert.Equal(1, _nexus.Calls);
    }

    [Fact]
    public async Task File_already_in_the_library_is_not_downloaded_again()
    {
        var queue = Queue();
        queue.Enqueue(Link());
        await Idle(queue);

        var again = queue.Enqueue(Link());

        Assert.Equal(EnqueueOutcome.AlreadyDownloaded, again.Outcome);
        Assert.True(File.Exists(again.LibraryPath));
        Assert.Equal(1, _nexus.Calls);
    }

    [Fact]
    public async Task Missing_library_copy_is_downloaded_again()
    {
        var queue = Queue();
        var first = queue.Enqueue(Link());
        await Idle(queue);
        var stored = queue.LibraryPathFor(_jobs.Get(first.JobId!.Value)!)!;
        File.SetAttributes(stored, FileAttributes.Normal);
        File.Delete(stored);

        var again = queue.Enqueue(Link());
        await Idle(queue);

        Assert.Equal(EnqueueOutcome.Queued, again.Outcome);
        Assert.Equal(2, _nexus.Calls);
    }

    [Fact]
    public async Task Queue_is_bounded()
    {
        _nexus.Gate = new SemaphoreSlim(0);
        var queue = Queue(maxQueued: 2);

        var results = Enumerable.Range(1, 5).Select(i => queue.Enqueue(Link(file: i))).ToList();
        _nexus.Gate.Release(10);
        await Idle(queue);

        Assert.Contains(results, r => r.Outcome == EnqueueOutcome.QueueFull);
        Assert.True(results.Count(r => r.Outcome == EnqueueOutcome.Queued) <= 3); // 1 running + 2 waiting
    }

    [Fact]
    public async Task Transient_failures_are_retried_a_bounded_number_of_times()
    {
        _nexus.Failures.Enqueue(new DownloadException("connection reset"));
        _nexus.Failures.Enqueue(new DownloadException("connection reset"));
        var queue = Queue(maxAttempts: 3);

        var result = queue.Enqueue(Link());
        await Idle(queue);

        var job = _jobs.Get(result.JobId!.Value)!;
        Assert.Equal(DownloadState.Completed, job.State);
        Assert.Equal(3, _nexus.Calls);
    }

    [Fact]
    public async Task A_time_out_is_retried_not_shown_as_cancelled()
    {
        // BUG-030: HttpClient's time-out arrives as a cancellation nobody asked for.
        _nexus.Failures.Enqueue(new TaskCanceledException("The request timed out.", new TimeoutException()));
        var queue = Queue(maxAttempts: 3);

        var result = queue.Enqueue(Link());
        await Idle(queue);

        var job = _jobs.Get(result.JobId!.Value)!;
        Assert.Equal(DownloadState.Completed, job.State);
        Assert.Equal(2, _nexus.Calls);
    }

    [Fact]
    public async Task The_queue_keeps_working_after_an_unexpected_error()
    {
        // BUG-030: one unexpected exception used to stop the worker for good, leaving every later download queued.
        _nexus.Failures.Enqueue(new InvalidOperationException("Something nobody planned for."));
        var queue = Queue();

        var first = queue.Enqueue(Link(456));
        await Idle(queue);
        var second = queue.Enqueue(Link(457));
        await Idle(queue);

        var failed = _jobs.Get(first.JobId!.Value)!;
        Assert.Equal(DownloadState.Failed, failed.State);
        Assert.DoesNotContain("Something nobody planned for", failed.Error, StringComparison.Ordinal);
        Assert.Equal(DownloadState.Completed, _jobs.Get(second.JobId!.Value)!.State);
    }

    [Fact]
    public async Task Gives_up_after_the_last_attempt()
    {
        for (var i = 0; i < 5; i++)
        {
            _nexus.Failures.Enqueue(new DownloadException("connection reset"));
        }

        var queue = Queue(maxAttempts: 2);
        var result = queue.Enqueue(Link());
        await Idle(queue);

        var job = _jobs.Get(result.JobId!.Value)!;
        Assert.Equal(DownloadState.Failed, job.State);
        Assert.Contains("Gave up after 2 attempts", job.Error, StringComparison.Ordinal);
        Assert.Equal(2, _nexus.Calls);
    }

    [Fact]
    public async Task Expired_link_waits_for_a_fresh_click_which_continues_the_same_job()
    {
        _nexus.Failures.Enqueue(new DownloadLinkExpiredException("expired"));
        var queue = Queue();
        var first = queue.Enqueue(Link());
        await Idle(queue);
        Assert.Equal(DownloadState.Waiting, _jobs.Get(first.JobId!.Value)!.State);

        var again = queue.Enqueue(Link());
        await Idle(queue);

        Assert.Equal(first.JobId, again.JobId);
        Assert.Equal(DownloadState.Completed, _jobs.Get(first.JobId.Value)!.State);
        Assert.Single(_jobs.ListRecent(10));
    }

    [Fact]
    public async Task Auth_failure_is_not_retried()
    {
        _nexus.Failures.Enqueue(new NexusAuthException("revoked"));
        var queue = Queue();

        var result = queue.Enqueue(Link());
        await Idle(queue);

        Assert.Equal(DownloadState.Failed, _jobs.Get(result.JobId!.Value)!.State);
        Assert.Equal(1, _nexus.Calls);
    }

    [Fact]
    public async Task Rate_limit_waits_and_does_not_use_up_attempts()
    {
        _nexus.Failures.Enqueue(new NexusRateLimitedException("limit", DateTimeOffset.UtcNow.AddMilliseconds(50)));
        var queue = Queue(maxAttempts: 1);

        var result = queue.Enqueue(Link());
        await Idle(queue);

        Assert.Equal(DownloadState.Completed, _jobs.Get(result.JobId!.Value)!.State);
        Assert.Equal(2, _nexus.Calls);
    }

    [Fact]
    public async Task Cancelling_a_running_download_keeps_it_resumable()
    {
        _nexus.Gate = new SemaphoreSlim(0);
        var queue = Queue();
        var result = queue.Enqueue(Link());
        while (_nexus.Calls == 0)
        {
            await Task.Delay(10);
        }

        Assert.True(queue.Cancel(result.JobId!.Value));
        await Idle(queue);

        var cancelled = _jobs.Get(result.JobId.Value)!;
        Assert.Equal(DownloadState.Cancelled, cancelled.State);
        Assert.True(queue.CanRetry(cancelled));
        Assert.Equal(EnqueueOutcome.Queued, queue.Retry(result.JobId.Value).Outcome);
        _nexus.Gate.Release(10);
        await Idle(queue);
        Assert.Equal(DownloadState.Completed, _jobs.Get(result.JobId.Value)!.State);
    }

    [Fact]
    public async Task Cancelling_a_queued_download_removes_it_from_the_queue()
    {
        _nexus.Gate = new SemaphoreSlim(0);
        var queue = Queue();
        var first = queue.Enqueue(Link(file: 1));
        var second = queue.Enqueue(Link(file: 2));

        try
        {
            Assert.True(queue.CanCancel(second.JobId!.Value));
            Assert.True(queue.Cancel(second.JobId.Value));
            Assert.False(queue.CanCancel(second.JobId.Value));
        }
        finally
        {
            // Finish the released download before StorageFixture removes the temporary database.
            _nexus.Gate.Release(10);
            await Idle(queue);
        }

        Assert.Equal(DownloadState.Completed, _jobs.Get(first.JobId!.Value)!.State);
        Assert.Equal(DownloadState.Cancelled, _jobs.Get(second.JobId!.Value)!.State);
        Assert.Equal(1, _nexus.Calls);
    }

    [Fact]
    public async Task After_a_restart_a_new_click_continues_the_waiting_job()
    {
        // A previous session left a running job behind.
        var stale = _jobs.Create(NexusService.Provider, Link().Redacted, "Cloak.zip", 10, NexusService.TargetKey(Link()));
        _jobs.Update(stale.Id, DownloadState.Running, 4);
        Assert.Equal(1, _jobs.ReconcileAfterRestart());
        Assert.Equal(DownloadState.Waiting, _jobs.Get(stale.Id)!.State);

        var queue = Queue();
        var result = queue.Enqueue(Link());
        await Idle(queue);

        Assert.Equal(stale.Id, result.JobId);
        Assert.Equal(DownloadState.Completed, _jobs.Get(stale.Id)!.State);
        Assert.Single(_jobs.ListRecent(10));
    }

    [Fact]
    public void Retry_without_a_known_link_asks_for_a_fresh_click()
    {
        var job = _jobs.Create(NexusService.Provider, "nxm://blackmythwukong/mods/1/files/2", "a.zip", 1, "nexus:blackmythwukong:1:2");
        _jobs.Update(job.Id, DownloadState.Failed, 0);

        var queue = Queue();
        Assert.False(queue.CanRetry(_jobs.Get(job.Id)!));
        var result = queue.Retry(job.Id);

        Assert.Equal(EnqueueOutcome.Refused, result.Outcome);
        Assert.Contains("Mod Manager Download", result.Message, StringComparison.Ordinal);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            foreach (var queue in _queues)
            {
                queue.Dispose();
            }
        }

        base.Dispose(disposing);
    }

    /// <summary>Stands in for NexusService: writes a small archive into the library unless told to fail.</summary>
    private sealed class ScriptedNexus(IDownloadJobStore jobs, IContentLibrary library, string root) : INexus
    {
        private int _calls;

        public bool Connected { get; set; } = true;

        public SemaphoreSlim? Gate { get; set; }

        public System.Collections.Concurrent.ConcurrentQueue<Exception> Failures { get; } = new();

        public int Calls => Volatile.Read(ref _calls);

        public bool IsConnected => Connected;

        public string? AccountSummary => "Tester";

        public NexusRateLimit? RateLimit => null;

        public Task<NexusUser> ConnectAsync(string apiKey, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<NexusUser> RecheckAsync(CancellationToken cancellationToken) => throw new NotSupportedException();

        public void Disconnect()
        {
        }

        public async Task<NexusDownloadResult> DownloadAsync(NxmLink link, long? jobId, IProgress<long>? progress, CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref _calls);
            if (Gate is not null)
            {
                await Gate.WaitAsync(cancellationToken);
            }

            if (Failures.TryDequeue(out var failure))
            {
                throw failure;
            }

            progress?.Report(5);
            var file = Path.Combine(root, "src-" + Guid.NewGuid().ToString("N") + ".zip");
            await File.WriteAllTextAsync(file, "archive " + link.FileId.ToString(CultureInfo.InvariantCulture), cancellationToken);
            var stored = library.Import(file, cancellationToken);
            jobs.Update(jobId!.Value, DownloadState.Completed, stored.SizeBytes, stored.Sha256, fileName: "Cloak.zip", bytesTotal: stored.SizeBytes);
            return new NexusDownloadResult(jobId.Value, stored, Path.Combine(root, stored.RelativePath), "Cloak.zip", "Cloak", link);
        }
    }
}
