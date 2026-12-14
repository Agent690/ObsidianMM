using ObsidianMM.Core.Downloads;
using ObsidianMM.Core.Storage;

namespace ObsidianMM.Infrastructure.Downloads;

/// <summary>
/// Watches folders the user chose (for example the browser's Downloads) for finished mod archives (SMART_MOD_ENGINE.md).
/// FileSystemWatcher events are only a hint to look again; every decision comes from a bounded scan. A file is taken only
/// once it is stable (same size and time on two scans, a minimum age, and not open for writing), is never a browser
/// partial download, and is copied into the immutable library and hashed. Content already found is not added twice.
/// Nothing is installed, moved or deleted: the user's file stays where it is.
/// </summary>
public sealed class DownloadFolderWatcher : IDownloadFolderScanner, IDisposable
{
    public const int MaxEntriesPerFolder = 500;
    public const long MaxFileBytes = 8L * 1024 * 1024 * 1024;

    private static readonly HashSet<string> ArchiveExtensions = new(StringComparer.OrdinalIgnoreCase) { ".zip", ".7z", ".rar" };

    private static readonly string[] PartialSuffixes = [".crdownload", ".part", ".partial", ".download", ".tmp", ".opdownload", ".!ut"];

    private readonly IWatchedFolderStore _store;
    private readonly IContentLibrary _library;
    private readonly StoragePaths _paths;
    private readonly TimeProvider _time;
    private readonly TimeSpan _minimumAge;
    private readonly Dictionary<string, Observation> _seen = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, (long Size, DateTime Modified)> _taken = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<FileSystemWatcher> _watchers = [];
    private readonly Lock _gate = new();
    private readonly SemaphoreSlim _scan = new(1, 1);
    private Timer? _timer;
    private volatile bool _dirty;
    private DateTimeOffset _lastScan = DateTimeOffset.MinValue;

    /// <summary>A full rescan happens at least this often even without any watcher event (events can be lost).</summary>
    public static readonly TimeSpan FullRescanInterval = TimeSpan.FromSeconds(30);

    public DownloadFolderWatcher(IWatchedFolderStore store, IContentLibrary library, StoragePaths paths, TimeProvider? time = null, TimeSpan? minimumAge = null)
    {
        _store = store;
        _library = library;
        _paths = paths;
        _time = time ?? TimeProvider.System;
        _minimumAge = minimumAge ?? TimeSpan.FromSeconds(3);
    }

    /// <summary>Raised after a scan that found something new.</summary>
    public event EventHandler<ReconcileReport>? Found;

    /// <summary>True after a watcher buffer overflow until the next full scan ran.</summary>
    public bool OverflowPending { get; private set; }

    /// <summary>Starts watching the stored folders. Events only mark the folders for a rescan; a timer does the work.</summary>
    public void Start(TimeSpan? interval = null)
    {
        Restart();
        var period = interval ?? TimeSpan.FromSeconds(2);
        _timer = new Timer(_ => _ = TickAsync(), null, period, period);
    }

    /// <summary>Re-reads the folder list (after the user added or removed one).</summary>
    public void Restart()
    {
        lock (_gate)
        {
            foreach (var watcher in _watchers)
            {
                watcher.Dispose();
            }

            _watchers.Clear();
            foreach (var folder in _store.ListFolders().Where(f => Directory.Exists(f.Path)))
            {
                try
                {
                    var watcher = new FileSystemWatcher(folder.Path)
                    {
                        IncludeSubdirectories = false,
                        NotifyFilter = NotifyFilters.FileName | NotifyFilters.Size | NotifyFilters.LastWrite,
                        InternalBufferSize = 64 * 1024,
                    };
                    watcher.Created += (_, _) => _dirty = true;
                    watcher.Changed += (_, _) => _dirty = true;
                    watcher.Renamed += (_, _) => _dirty = true;
                    watcher.Error += (_, _) =>
                    {
                        // Overflow or a lost handle: events were dropped, so the next scan covers everything.
                        OverflowPending = true;
                        _dirty = true;
                    };
                    watcher.EnableRaisingEvents = true;
                    _watchers.Add(watcher);
                }
                catch (Exception ex) when (ex is ArgumentException or IOException or UnauthorizedAccessException)
                {
                    // The folder became unavailable; the scan reports nothing for it.
                }
            }
        }

        _dirty = true;
    }

    /// <summary>
    /// One bounded scan of every watched folder. Call twice (some seconds apart) for a file to be seen as stable.
    /// </summary>
    public async Task<ReconcileReport> ReconcileAsync(CancellationToken cancellationToken = default)
    {
        await _scan.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            OverflowPending = false;
            _lastScan = _time.GetUtcNow();
            int scanned = 0, imported = 0, duplicates = 0, unstable = 0, skipped = 0;
            var now = _time.GetUtcNow();
            foreach (var folder in _store.ListFolders())
            {
                cancellationToken.ThrowIfCancellationRequested();
                var dir = new DirectoryInfo(folder.Path);
                if (!dir.Exists || dir.Attributes.HasFlag(FileAttributes.ReparsePoint))
                {
                    continue;
                }

                IEnumerable<FileInfo> files;
                try
                {
                    files = dir.EnumerateFiles("*", SearchOption.TopDirectoryOnly).Take(MaxEntriesPerFolder).ToList();
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    continue;
                }

                foreach (var file in files)
                {
                    scanned++;
                    if (!IsCandidate(file))
                    {
                        skipped++;
                        continue;
                    }

                    file.Refresh();
                    var key = file.FullName;
                    var state = (file.Length, file.LastWriteTimeUtc);
                    if (_taken.TryGetValue(key, out var taken) && taken == state)
                    {
                        continue; // Already imported in this session, unchanged.
                    }

                    var unchanged = _seen.TryGetValue(key, out var previous)
                        && previous.Size == file.Length && previous.Modified == file.LastWriteTimeUtc;
                    var observation = unchanged ? previous! : new Observation(file.Length, file.LastWriteTimeUtc, now);

                    // BUG-047: age counts from the modified time or from when this state was first seen, whichever is
                    // earlier, so a file dated in the future (a PC with a wrong clock) still settles.
                    var modified = new DateTimeOffset(file.LastWriteTimeUtc, TimeSpan.Zero);
                    var since = modified < observation.FirstSeen ? modified : observation.FirstSeen;
                    var stable = unchanged && now - since >= _minimumAge && !IsOpenForWriting(file);
                    _seen[key] = observation;
                    if (!stable)
                    {
                        unstable++;
                        continue;
                    }

                    try
                    {
                        var stored = _library.Import(file.FullName, cancellationToken);
                        _taken[key] = state;
                        _seen.Remove(key);
                        var (_, isNew) = _store.RecordFound(folder.Path, file.Name, stored.SizeBytes, stored.Sha256);
                        if (isNew)
                        {
                            imported++;
                        }
                        else
                        {
                            duplicates++;
                        }
                    }
                    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
                    {
                        unstable++; // Try again on the next scan.
                    }
                }
            }

            var report = new ReconcileReport(scanned, imported, duplicates, unstable, skipped);
            if (imported > 0)
            {
                Found?.Invoke(this, report);
            }

            return report;
        }
        finally
        {
            _scan.Release();
        }
    }

    public string? LibraryPathFor(FoundArchive archive)
    {
        ArgumentNullException.ThrowIfNull(archive);
        var stored = _library.Find(archive.ArchiveSha256);
        return stored is not null && _library.Verify(stored) == ArchiveIntegrity.Verified
            ? Path.Combine(_paths.LibraryRoot, stored.RelativePath.Replace('/', Path.DirectorySeparatorChar))
            : null;
    }

    public void Dispose()
    {
        _timer?.Dispose();
        lock (_gate)
        {
            foreach (var watcher in _watchers)
            {
                watcher.Dispose();
            }

            _watchers.Clear();
        }

        _scan.Dispose();
    }

    internal static bool IsCandidate(FileInfo file)
    {
        if (file.Attributes.HasFlag(FileAttributes.ReparsePoint) || file.Attributes.HasFlag(FileAttributes.Hidden)
            || file.Name.StartsWith('~') || file.Name.StartsWith('.'))
        {
            return false;
        }

        if (PartialSuffixes.Any(s => file.Name.EndsWith(s, StringComparison.OrdinalIgnoreCase)))
        {
            return false;
        }

        return ArchiveExtensions.Contains(file.Extension) && file.Length > 0 && file.Length <= MaxFileBytes;
    }

    private static bool IsOpenForWriting(FileInfo file)
    {
        try
        {
            // Succeeds only if nobody holds the file open for writing.
            var share = OperatingSystem.IsWindows() ? FileShare.Read : FileShare.None;
            using var stream = new FileStream(file.FullName, FileMode.Open, FileAccess.Read, share);
            return false;
        }
        catch (IOException)
        {
            return true;
        }
        catch (UnauthorizedAccessException)
        {
            return true;
        }
    }

    internal async Task TickAsync()
    {
        // Events are hints: rescan when something changed, and every 30 seconds anyway (bounded, cheap).
        if (!_dirty && _time.GetUtcNow() - _lastScan < FullRescanInterval)
        {
            return;
        }

        _dirty = false;
        try
        {
            var report = await ReconcileAsync().ConfigureAwait(false);
            if (report.Unstable > 0)
            {
                _dirty = true; // Look again until the file settles.
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ObjectDisposedException)
        {
            _dirty = true;
        }
    }

    private sealed record Observation(long Size, DateTime Modified, DateTimeOffset FirstSeen);
}
