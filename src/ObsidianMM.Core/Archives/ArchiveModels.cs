namespace ObsidianMM.Core.Archives;

public enum ArchiveFormat
{
    Zip,
    SevenZip,
    Rar,

    /// <summary>A single Unreal Engine .pak file imported directly, not inside an archive.</summary>
    LoosePak,
}

/// <summary>Bounds applied while staging (DEVELOPMENT_BLUEPRINT.md §7). Defaults are reviewable starting values.</summary>
public sealed record StagingLimits
{
    public static StagingLimits Default { get; } = new();

    public int MaxEntries { get; init; } = 20_000;

    /// <summary>Largest single extracted file, counted from actual bytes written, not the archive's own claim.</summary>
    public long MaxEntryBytes { get; init; } = 2L * 1024 * 1024 * 1024;

    /// <summary>Total extracted size (default 2 GiB; a bounded override is allowed for large mods).</summary>
    public long MaxTotalBytes { get; init; } = 2L * 1024 * 1024 * 1024;

    public long MaxArchiveBytes { get; init; } = 8L * 1024 * 1024 * 1024;

    public TimeSpan MaxDuration { get; init; } = TimeSpan.FromMinutes(15);

    /// <summary>Free space that must remain on the staging drive after extraction.</summary>
    public long FreeSpaceMarginBytes { get; init; } = 512L * 1024 * 1024;
}

public enum FileRisk
{
    /// <summary>Assets and data (pak, utoc, ucas, txt, images, ini…).</summary>
    Data,

    /// <summary>Code the game may load (dll, asi, lua). Staged, but needs separate review before deployment.</summary>
    GameLoadedCode,

    /// <summary>Installers and scripts. Never staged; never executed.</summary>
    Blocked,
}

public enum RejectReason
{
    NotFound,
    TooLarge,
    UnsupportedFormat,
    Unreadable,
    Encrypted,
    MultiVolume,
    UnsafePath,
    LinkEntry,
    NameCollision,
    TooManyEntries,
    ExpandedTooLarge,
    InsufficientSpace,
    TimedOut,
    Inconsistent,
    MalwareDetected,

    /// <summary>Unpacking would need more memory than allowed (for example a huge declared LZMA dictionary).</summary>
    TooMuchMemory,
}

/// <summary>The whole archive was refused. No staged files are approved for use.</summary>
public sealed class ArchiveRejectedException(RejectReason reason, string message, string? entry = null) : Exception(message)
{
    public RejectReason Reason { get; } = reason;

    /// <summary>The offending entry name, if one caused the rejection (shown to the user, never used as a path).</summary>
    public string? Entry { get; } = entry;

    /// <summary>The extraction worker may still be using the staging folder. Defer cleanup until it releases it.</summary>
    public bool StagingInUse { get; init; }
}

public sealed record StagedFile(string RelativePath, long SizeBytes, string Sha256, FileRisk Risk);

public sealed record ExcludedEntry(string Name, string Reason);

public enum ScanVerdict
{
    /// <summary>Scanner ran and reported no threats. This is not proof the files are safe.</summary>
    NoThreatsDetected,
    ThreatDetected,

    /// <summary>No supported scanner is available on this PC.</summary>
    Unavailable,

    /// <summary>The scanner ran but did not complete or gave an unclear result.</summary>
    Failed,
    NotChecked,
}

public sealed record ScanReport(ScanVerdict Verdict, string Scanner, string Detail, DateTimeOffset CheckedUtc)
{
    public static ScanReport NotChecked(string detail) => new(ScanVerdict.NotChecked, "none", detail, DateTimeOffset.UtcNow);

    /// <summary>Only a clean, completed scan allows automation. Unavailable or failed scans require explicit review.</summary>
    public bool AllowsAutomation => Verdict == ScanVerdict.NoThreatsDetected;
}

/// <summary>Files extracted into a private, temporary staging folder. Nothing here has touched a game folder.</summary>
public sealed record StagingResult(
    string StagingId,
    string Directory,
    ArchiveFormat Format,
    IReadOnlyList<StagedFile> Files,
    IReadOnlyList<ExcludedEntry> Excluded,
    ScanReport Scan)
{
    public long TotalBytes => Files.Sum(f => f.SizeBytes);

    public bool ContainsGameLoadedCode => Files.Any(f => f.Risk == FileRisk.GameLoadedCode);
}

public interface IMalwareScanner
{
    string Name { get; }

    Task<ScanReport> ScanAsync(string path, CancellationToken cancellationToken);
}

public interface IArchiveStager
{
    Task<StagingResult> StageAsync(string sourcePath, CancellationToken cancellationToken);

    /// <summary>Deletes a staging folder created by this stager. Ignores folders it does not own.</summary>
    void Discard(StagingResult staging);

    /// <summary>Removes staging folders left behind by a crash. Only touches folders carrying the stager's marker.</summary>
    int ReconcileAbandoned();
}
