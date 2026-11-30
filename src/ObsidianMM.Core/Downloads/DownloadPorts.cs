namespace ObsidianMM.Core.Downloads;

/// <summary>Download queue states (SMART_MOD_ENGINE.md).</summary>
public enum DownloadState
{
    /// <summary>Queued, not started.</summary>
    Pending,

    Running,

    /// <summary>Needs something before it can continue: a fresh link, the rate limit to reset, or a retry delay.</summary>
    Waiting,

    Failed,

    Cancelled,

    Completed,

    /// <summary>The partial file no longer matches what was recorded. Nothing is resumed until the user restarts it.</summary>
    RecoveryBlocked,
}

/// <summary>
/// One download. <see cref="Source"/> is always redacted: never contains keys, expiry tokens or signed CDN URLs.
/// <see cref="TargetKey"/> identifies the provider file (for Nexus: game/mod/file) so the same file is never queued twice.
/// </summary>
public sealed record DownloadJob(
    long Id,
    string Provider,
    string Source,
    string FileName,
    DownloadState State,
    long? BytesTotal,
    long BytesDone,
    string? ArchiveSha256,
    string? Error,
    DateTimeOffset UpdatedUtc)
{
    public string? TargetKey { get; init; }

    public int Attempts { get; init; }

    public bool IsActive => State is DownloadState.Pending or DownloadState.Running or DownloadState.Waiting;
}

public interface IDownloadJobStore
{
    DownloadJob Create(string provider, string redactedSource, string fileName, long? bytesTotal, string? targetKey = null);

    void Update(long id, DownloadState state, long bytesDone, string? archiveSha256 = null, string? error = null, int? attempts = null, string? fileName = null, long? bytesTotal = null, string? versionLabel = null);

    DownloadJob? Get(long id);

    IReadOnlyList<DownloadJob> ListRecent(int max);

    /// <summary>The newest pending, running or waiting job for this provider file, if any.</summary>
    DownloadJob? FindActive(string targetKey);

    /// <summary>The newest completed job for this provider file, if any.</summary>
    DownloadJob? FindCompleted(string targetKey);

    /// <summary>
    /// After a restart nothing is running: pending and running jobs become waiting (their links may have expired).
    /// Returns how many were changed.
    /// </summary>
    int ReconcileAfterRestart();
}

/// <summary>A folder the user asked ObsidianMM to watch for finished mod archives (for example the browser's Downloads).</summary>
public sealed record WatchedFolder(long Id, string Path);

/// <summary>A finished archive found in a watched folder and copied into the library. Not installed.</summary>
public sealed record FoundArchive(long Id, string FolderPath, string FileName, long SizeBytes, string ArchiveSha256, DateTimeOffset FoundUtc);

public interface IWatchedFolderStore
{
    IReadOnlyList<WatchedFolder> ListFolders();

    WatchedFolder AddFolder(string path);

    void RemoveFolder(long id);

    /// <summary>Records a found archive. Content already recorded (same SHA-256) is not added again; returns the existing entry.</summary>
    (FoundArchive Archive, bool IsNew) RecordFound(string folderPath, string fileName, long sizeBytes, string archiveSha256);

    IReadOnlyList<FoundArchive> ListFound(int max);

    void Dismiss(long id);
}

public sealed record ReconcileReport(int Scanned, int Imported, int Duplicates, int Unstable, int Skipped);

/// <summary>Scans watched folders for finished archives. See the Infrastructure implementation for the rules.</summary>
public interface IDownloadFolderScanner
{
    event EventHandler<ReconcileReport>? Found;

    /// <summary>Re-reads the folder list after the user added or removed a folder.</summary>
    void Restart();

    Task<ReconcileReport> ReconcileAsync(CancellationToken cancellationToken = default);

    /// <summary>The verified library copy of a found archive, or null if it is missing or changed.</summary>
    string? LibraryPathFor(FoundArchive archive);
}
