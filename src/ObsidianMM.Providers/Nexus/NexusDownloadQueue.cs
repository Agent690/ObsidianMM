using System.Globalization;
using ObsidianMM.Core.Downloads;
using ObsidianMM.Core.Storage;
using ObsidianMM.Providers.Downloads;

namespace ObsidianMM.Providers.Nexus;

public enum EnqueueOutcome
{
    Queued,
    AlreadyQueued,
    AlreadyDownloaded,
    QueueFull,
    Refused,
}

/// <param name="LibraryPath">For <see cref="EnqueueOutcome.AlreadyDownloaded"/>: the verified library copy.</param>
public sealed record EnqueueResult(EnqueueOutcome Outcome, long? JobId, string Message, string? LibraryPath = null);

/// <summary>A change in the queue, with live progress for running downloads.</summary>
public sealed record QueueUpdate(DownloadJob Job, long BytesDone);

public interface IDownloadQueue
{
    EnqueueResult Enqueue(NxmLink link);

    bool CanCancel(long jobId);

    bool Cancel(long jobId);

    /// <summary>Whether the queue still has a usable link for an inactive download that can be retried.</summary>
    bool CanRetry(DownloadJob job);

    /// <summary>Retries a failed, waiting or cancelled job with the link it was started from, if that link is still valid.</summary>
    EnqueueResult Retry(long jobId);

    IReadOnlyList<DownloadJob> Recent(int max);

    /// <summary>The verified library copy of a completed job, or null if it is missing or changed.</summary>
    string? LibraryPathFor(DownloadJob job);

    event EventHandler<QueueUpdate>? Changed;

    event EventHandler<NexusDownloadResult>? Completed;
}

/// <summary>
/// Persistent, bounded download queue (Phase 13). One download runs at a time. The same Nexus file is never queued
/// twice, and a file already in the library is not downloaded again. Transient failures are retried a bounded number of
/// times with backoff; an expired link or a used-up request limit puts the job in Waiting. Cancelling keeps the partial
/// file for a later, validated resume. Every state is stored, so a restart shows exactly where each download stopped.
/// Links (and their short-lived keys) are held in memory only.
/// </summary>
public sealed class NexusDownloadQueue : IDownloadQueue, IDisposable
{
    public const int DefaultMaxQueued = 20;
    public const int DefaultMaxAttempts = 3;

    public static readonly TimeSpan ProgressInterval = TimeSpan.FromMilliseconds(250);

    private readonly INexus _nexus;
    private readonly IDownloadJobStore _jobs;
    private readonly IContentLibrary _library;
    private readonly StoragePaths _paths;
    private readonly int _maxQueued;
    private readonly int _maxAttempts;
    private readonly Func<int, TimeSpan> _backoff;
    private readonly TimeProvider _time;
    private readonly Lock _gate = new();
    private readonly List<Item> _pending = [];
    private readonly Dictionary<long, NxmLink> _links = [];
    private readonly SemaphoreSlim _signal = new(0);
    private readonly CancellationTokenSource _stop = new();
    private Item? _running;
    private Task? _worker;

    public NexusDownloadQueue(INexus nexus, IDownloadJobStore jobs, IContentLibrary library, StoragePaths paths,
        int maxQueued = DefaultMaxQueued, int maxAttempts = DefaultMaxAttempts, Func<int, TimeSpan>? backoff = null, TimeProvider? time = null)
    {
        _nexus = nexus;
        _jobs = jobs;
        _library = library;
        _paths = paths;
        _maxQueued = maxQueued;
        _maxAttempts = maxAttempts;
        _backoff = backoff ?? (attempt => TimeSpan.FromSeconds(Math.Min(60, 2 * Math.Pow(4, attempt - 1))));
        _time = time ?? TimeProvider.System;
    }

    public event EventHandler<QueueUpdate>? Changed;

    public event EventHandler<NexusDownloadResult>? Completed;

    /// <summary>Completes when the queue has nothing pending or running (for tests and orderly shutdown).</summary>
    public async Task WhenIdleAsync(CancellationToken cancellationToken = default)
    {
        while (true)
        {
            lock (_gate)
            {
                if (_running is null && _pending.Count == 0)
                {
                    return;
                }
            }

            await Task.Delay(20, cancellationToken).ConfigureAwait(false);
        }
    }

    public EnqueueResult Enqueue(NxmLink link)
    {
        ArgumentNullException.ThrowIfNull(link);
        if (!_nexus.IsConnected)
        {
            return new EnqueueResult(EnqueueOutcome.Refused, null, "Connect your Nexus Mods account first, then click \"Mod Manager Download\" again.");
        }

        if (link.IsExpired(_time.GetUtcNow()))
        {
            return new EnqueueResult(EnqueueOutcome.Refused, null, "This download link has expired. Click \"Mod Manager Download\" on Nexus Mods again.");
        }

        var key = NexusService.TargetKey(link);

        // Deduplication 1: already in the library.
        if (_jobs.FindCompleted(key) is { ArchiveSha256: { } sha } done && VerifiedPath(sha) is { } path)
        {
            return new EnqueueResult(EnqueueOutcome.AlreadyDownloaded, done.Id, $"{done.FileName} is already downloaded.", path);
        }

        lock (_gate)
        {
            // Deduplication 2: already queued or running. A waiting job takes the fresh link and continues.
            if (_jobs.FindActive(key) is { } active)
            {
                var queued = _running?.JobId == active.Id || _pending.Any(p => p.JobId == active.Id);
                _links[active.Id] = link;
                if (queued)
                {
                    return new EnqueueResult(EnqueueOutcome.AlreadyQueued, active.Id, $"{Name(active)} is already in the download queue.");
                }

                if (_pending.Count >= _maxQueued)
                {
                    return Full();
                }

                _jobs.Update(active.Id, DownloadState.Pending, active.BytesDone, error: null, attempts: 0);
                _pending.Add(new Item(active.Id, link, 0, _time.GetUtcNow()));
                Notify(active.Id);
                StartWorker();
                return new EnqueueResult(EnqueueOutcome.Queued, active.Id, $"Continuing {Name(active)}.");
            }

            if (_pending.Count >= _maxQueued)
            {
                return Full();
            }

            var job = _jobs.Create(NexusService.Provider, link.Redacted, string.Empty, null, key);
            _links[job.Id] = link;
            _pending.Add(new Item(job.Id, link, 0, _time.GetUtcNow()));
            Notify(job.Id);
            StartWorker();
            return new EnqueueResult(EnqueueOutcome.Queued, job.Id, "Added to the download queue.");
        }
    }

    public bool CanCancel(long jobId)
    {
        lock (_gate)
        {
            return _running?.JobId == jobId || _pending.Any(item => item.JobId == jobId);
        }
    }

    public bool Cancel(long jobId)
    {
        lock (_gate)
        {
            var index = _pending.FindIndex(p => p.JobId == jobId);
            if (index >= 0)
            {
                _pending.RemoveAt(index);
                var job = _jobs.Get(jobId);
                _jobs.Update(jobId, DownloadState.Cancelled, job?.BytesDone ?? 0, error: "Cancelled. Start it again to resume.");
                Notify(jobId);
                return true;
            }

            if (_running?.JobId == jobId)
            {
                try
                {
                    _running.Cancel.Cancel(); // The worker records the state.
                }
                catch (ObjectDisposedException)
                {
                    // It finished at this moment.
                }

                return true;
            }
        }

        return false;
    }

    public bool CanRetry(DownloadJob job)
    {
        ArgumentNullException.ThrowIfNull(job);
        if (job.State is not (DownloadState.Failed or DownloadState.Waiting or DownloadState.Cancelled or DownloadState.RecoveryBlocked)
            || !_nexus.IsConnected)
        {
            return false;
        }

        lock (_gate)
        {
            return _links.TryGetValue(job.Id, out var link) && !link.IsExpired(_time.GetUtcNow());
        }
    }

    public EnqueueResult Retry(long jobId)
    {
        NxmLink? link;
        lock (_gate)
        {
            _links.TryGetValue(jobId, out link);
        }

        if (link is null || _jobs.Get(jobId) is not { } job || job.State is DownloadState.Completed or DownloadState.Running or DownloadState.Pending)
        {
            return new EnqueueResult(EnqueueOutcome.Refused, jobId, "Click \"Mod Manager Download\" on Nexus Mods again to start this download.");
        }

        if (job.State == DownloadState.RecoveryBlocked)
        {
            SafeDownloader.Discard(PartialPathFor(link));
        }

        if (job.State is DownloadState.Failed or DownloadState.Cancelled or DownloadState.RecoveryBlocked)
        {
            _jobs.Update(jobId, DownloadState.Waiting, job.BytesDone, error: null, attempts: 0);
        }

        return Enqueue(link);
    }

    public IReadOnlyList<DownloadJob> Recent(int max) => _jobs.ListRecent(max);

    public string? LibraryPathFor(DownloadJob job)
    {
        ArgumentNullException.ThrowIfNull(job);
        return job is { State: DownloadState.Completed, ArchiveSha256: { } sha } ? VerifiedPath(sha) : null;
    }

    public void Dispose()
    {
        _stop.Cancel();
        lock (_gate)
        {
            try
            {
                _running?.Cancel.Cancel();
            }
            catch (ObjectDisposedException)
            {
            }
        }

        try
        {
            _worker?.Wait(TimeSpan.FromSeconds(5));
        }
        catch (AggregateException)
        {
        }

        _stop.Dispose();
        _signal.Dispose();
    }

    // ───────────────────────────── Worker ─────────────────────────────

    private void StartWorker()
    {
        // Callers hold _gate. BUG-030: a worker that ever stopped is started again instead of leaving every download queued.
        _signal.Release();
        if (_worker is null || _worker.IsCompleted)
        {
            _worker = Task.Run(WorkAsync);
        }
    }

    private async Task WorkAsync()
    {
        while (!_stop.IsCancellationRequested)
        {
            Item? next;
            TimeSpan wait;
            lock (_gate)
            {
                var now = _time.GetUtcNow();
                next = _pending.Where(p => p.NotBefore <= now).OrderBy(p => p.NotBefore).ThenBy(p => p.JobId).FirstOrDefault();
                if (next is not null)
                {
                    _pending.Remove(next);
                    _running = next;
                }

                wait = next is not null ? TimeSpan.Zero
                    : _pending.Count > 0 ? _pending.Min(p => p.NotBefore) - now
                    : Timeout.InfiniteTimeSpan;
            }

            if (next is null)
            {
                try
                {
                    var timeout = wait == Timeout.InfiniteTimeSpan ? wait : wait < TimeSpan.Zero ? TimeSpan.Zero : wait;
                    await _signal.WaitAsync(timeout, _stop.Token).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    return;
                }

                continue;
            }

            try
            {
                await RunAsync(next).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                // BUG-030: one unexpected error fails that download only; the queue keeps working.
                MarkFailedQuietly(next.JobId, "The download stopped because of an unexpected problem. Retry it from Downloads.");
            }

            lock (_gate)
            {
                _running = null;
            }

            Notify(next.JobId);
        }
    }

    private async Task RunAsync(Item item)
    {
        var job = _jobs.Get(item.JobId);
        long done = job?.BytesDone ?? 0;
        _jobs.Update(item.JobId, DownloadState.Running, done, error: null, attempts: item.Attempts + 1);
        Notify(item.JobId);
        var lastReport = DateTimeOffset.MinValue;
        var progress = new SyncProgress(bytes =>
        {
            done = bytes;

            // At most four updates a second: progress must not cost a database read per network chunk.
            var now = _time.GetUtcNow();
            if (now - lastReport < ProgressInterval)
            {
                return;
            }

            lastReport = now;
            if (_jobs.Get(item.JobId) is { } current)
            {
                Changed?.Invoke(this, new QueueUpdate(current with { State = DownloadState.Running }, bytes));
            }
        });

        try
        {
            var result = await _nexus.DownloadAsync(item.Link, item.JobId, progress, item.Cancel.Token).ConfigureAwait(false);
            Completed?.Invoke(this, result);
        }
        catch (OperationCanceledException) when (item.Cancel.IsCancellationRequested || _stop.IsCancellationRequested)
        {
            _jobs.Update(item.JobId, DownloadState.Cancelled, PartialLength(item.Link), error: "Cancelled. Start it again to resume where it stopped.");
        }
        catch (DownloadLinkExpiredException ex)
        {
            _jobs.Update(item.JobId, DownloadState.Waiting, PartialLength(item.Link), error: ex.Message);
        }
        catch (NexusRateLimitedException ex)
        {
            Requeue(item, ex.RetryAfter ?? _time.GetUtcNow().AddMinutes(10), ex.Message, countsAsAttempt: false);
        }
        catch (NexusAuthException ex)
        {
            _jobs.Update(item.JobId, DownloadState.Failed, PartialLength(item.Link), error: ex.Message);
        }
        catch (Exception ex) when (ex is NexusApiException { Status: null or >= System.Net.HttpStatusCode.InternalServerError } or DownloadException or IOException
            or OperationCanceledException)
        {
            // A cancellation that is not this job's or the queue's own is a time-out (BUG-030).
            var reason = ex is OperationCanceledException ? "The server didn't respond in time." : ex.Message;
            // Network and server problems are retried a bounded number of times; the partial file is resumed.
            if (item.Attempts + 1 < _maxAttempts)
            {
                Requeue(item, _time.GetUtcNow() + _backoff(item.Attempts + 1), reason, countsAsAttempt: true);
            }
            else
            {
                _jobs.Update(item.JobId, DownloadState.Failed, PartialLength(item.Link),
                    error: string.Create(CultureInfo.InvariantCulture, $"Gave up after {_maxAttempts} attempts: {reason}"));
            }
        }
        catch (Exception ex) when (ex is NexusApiException or NotSupportedException or UnauthorizedAccessException)
        {
            _jobs.Update(item.JobId, DownloadState.Failed, PartialLength(item.Link), error: ex.Message);
        }
        finally
        {
            item.Cancel.Dispose();
        }
    }

    private void MarkFailedQuietly(long jobId, string error)
    {
        try
        {
            _jobs.Update(jobId, DownloadState.Failed, _jobs.Get(jobId)?.BytesDone ?? 0, error: error);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // The job store itself failed; the job is reconciled at the next start (SqliteDownloadJobStore.ReconcileAfterRestart).
        }
    }

    private void Requeue(Item item, DateTimeOffset notBefore, string reason, bool countsAsAttempt)
    {
        var attempts = item.Attempts + (countsAsAttempt ? 1 : 0);
        _jobs.Update(item.JobId, DownloadState.Waiting, PartialLength(item.Link),
            error: reason + " Trying again at " + notBefore.ToLocalTime().ToString("t", CultureInfo.CurrentCulture) + ".", attempts: attempts);
        lock (_gate)
        {
            _pending.Add(new Item(item.JobId, item.Link, attempts, notBefore));
        }

        _signal.Release();
    }

    private long PartialLength(NxmLink link)
    {
        var path = PartialPathFor(link);
        return File.Exists(path) ? new FileInfo(path).Length : 0;
    }

    private string PartialPathFor(NxmLink link) => Path.Combine(_paths.LibraryTempDirectory, "downloads",
        string.Create(CultureInfo.InvariantCulture, $"nexus-{link.GameDomain}-{link.ModId}-{link.FileId}.part"));

    private string? VerifiedPath(string sha)
    {
        var stored = _library.Find(sha);
        return stored is not null && _library.Verify(stored) == ArchiveIntegrity.Verified
            ? Path.Combine(_paths.LibraryRoot, stored.RelativePath.Replace('/', Path.DirectorySeparatorChar))
            : null;
    }

    private void Notify(long jobId)
    {
        if (_jobs.Get(jobId) is { } job)
        {
            Changed?.Invoke(this, new QueueUpdate(job, job.BytesDone));
        }
    }

    private EnqueueResult Full() => new(EnqueueOutcome.QueueFull, null,
        string.Create(CultureInfo.InvariantCulture, $"The download queue is full ({_maxQueued} waiting). Let some finish first."));

    private static string Name(DownloadJob job) => job.FileName.Length > 0 ? job.FileName : job.Source;

    private sealed class Item(long jobId, NxmLink link, int attempts, DateTimeOffset notBefore)
    {
        public long JobId { get; } = jobId;

        public NxmLink Link { get; } = link;

        public int Attempts { get; } = attempts;

        public DateTimeOffset NotBefore { get; } = notBefore;

        public CancellationTokenSource Cancel { get; } = new();
    }

    /// <summary>Reports on the calling thread (unlike Progress&lt;T&gt;), so state stays ordered.</summary>
    private sealed class SyncProgress(Action<long> report) : IProgress<long>
    {
        public void Report(long value) => report(value);
    }
}
