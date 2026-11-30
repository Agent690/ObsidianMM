namespace ObsidianMM.Core.Downloads;

public enum DownloadState
{
    Pending,
    Running,
    Paused,
    Failed,
    Cancelled,
    Completed,
}

/// <summary>
/// One download. <see cref="Source"/> is always redacted: never contains keys, expiry tokens or signed CDN URLs.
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
    DateTimeOffset UpdatedUtc);

public interface IDownloadJobStore
{
    DownloadJob Create(string provider, string redactedSource, string fileName, long? bytesTotal);

    void Update(long id, DownloadState state, long bytesDone, string? archiveSha256 = null, string? error = null);

    IReadOnlyList<DownloadJob> ListRecent(int max);

    /// <summary>Marks downloads left running by a closed or crashed app as paused. Returns how many.</summary>
    int PauseInterrupted();
}
