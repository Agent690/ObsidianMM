using System.Diagnostics;
using System.Security.Cryptography;
using ObsidianMM.Core.Archives;
using ObsidianMM.Core.Storage;
using ObsidianMM.Infrastructure.Security;
using SharpCompress.Archives;
using SharpCompress.Common;

namespace ObsidianMM.Infrastructure.Archives;

/// <summary>
/// Extracts a mod archive into a private staging folder under strict limits.
/// <list type="number">
/// <item>Identify the format from the file's bytes, never its extension (except loose .pak files).</item>
/// <item>Validate every entry before writing anything: names, links, encryption, collisions, counts, declared sizes.</item>
/// <item>Check free disk space.</item>
/// <item>Stream-extract with live limits on bytes per file, total bytes and time; files are created new, never overwritten.</item>
/// <item>Scan the staged folder with the malware scanner. A detection deletes everything.</item>
/// </list>
/// Any failure removes the staging folder. Nothing is executed and no game folder is touched.
/// </summary>
public sealed class ArchiveStager : IArchiveStager
{
    public const string MarkerFileName = ".obsidianmm-staging";

    /// <summary>Most memory one decoder may use for its dictionary or history (S03, RISK-003).</summary>
    public const long MaxDecoderMemoryBytes = 64L * 1024 * 1024;

    private const int BufferSize = 256 * 1024;

    // FILE_ATTRIBUTE_REPARSE_POINT, and the Unix symlink file type stored in the high 16 bits of zip external attributes.
    private const int WindowsReparseAttribute = 0x400;
    private const int UnixFileTypeMask = 0xF000;
    private const int UnixSymlinkType = 0xA000;

    private static readonly byte[] SevenZipSignature = [0x37, 0x7A, 0xBC, 0xAF, 0x27, 0x1C];

    private readonly StoragePaths _paths;
    private readonly IMalwareScanner _scanner;
    private readonly StagingLimits _limits;
    private readonly Func<string, long> _freeSpace;
    private readonly Func<ArchiveExtractionRequest, CancellationToken, Task<ArchiveExtraction>>? _extract;

    public ArchiveStager(StoragePaths paths, IMalwareScanner scanner, StagingLimits? limits = null, Func<string, long>? freeSpaceProbe = null,
        Func<ArchiveExtractionRequest, CancellationToken, Task<ArchiveExtraction>>? extract = null)
    {
        ArgumentNullException.ThrowIfNull(paths);
        ArgumentNullException.ThrowIfNull(scanner);
        _paths = paths;
        _scanner = scanner;
        _limits = limits ?? StagingLimits.Default;
        _extract = extract;
        _freeSpace = freeSpaceProbe ?? (path => new DriveInfo(Path.GetPathRoot(path)!).AvailableFreeSpace);
    }

    internal Func<string, Mutex> StagingMutexFactory { get; init; } = OpenStagingMutex;

    /// <summary>
    /// Runs inside <see cref="Extract"/> after the staging lock and lease are taken and before the archive is read, with the
    /// staging folder. The archive worker lowers itself to low integrity here: the lock and lease live in the staging root,
    /// which it can no longer write to afterwards. Throwing refuses the archive.
    /// </summary>
    public Action<string>? BeforeDecoding { get; init; }

    public async Task<StagingResult> StageAsync(string sourcePath, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (string.IsNullOrWhiteSpace(sourcePath) || !Path.IsPathFullyQualified(sourcePath))
        {
            throw new ArchiveRejectedException(RejectReason.NotFound, "Choose a mod archive by its full path.");
        }

        var source = new FileInfo(sourcePath);

        PrivateDirectory.Ensure(_paths.LibraryRoot);
        PrivateDirectory.Ensure(_paths.StagingDirectory);
        var id = Guid.NewGuid().ToString("N");
        var stagingDir = Path.Combine(_paths.StagingDirectory, id);
        PrivateDirectory.Ensure(stagingDir);
        // Written before anything else so cleanup can always prove this folder is ours.
        File.WriteAllText(Path.Combine(stagingDir, MarkerFileName), source.Name);

        try
        {
            var request = new ArchiveExtractionRequest(source.FullName, _paths.StateRoot, _paths.LibraryRoot, id, _limits);
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            deadline.CancelAfter(_limits.MaxDuration);
            ArchiveExtraction extraction;
            try
            {
                extraction = _extract is null
                    ? Extract(request, deadline.Token)
                    : await _extract(request, deadline.Token).ConfigureAwait(false);
                deadline.Token.ThrowIfCancellationRequested();
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                throw new ArchiveRejectedException(RejectReason.TimedOut, "Unpacking took too long and was stopped.");
            }

            // The worker's report is checked against the folder on disk before anything relies on it.
            var files = StagedFolderVerifier.Verify(stagingDir, extraction.Files);

            var scan = await _scanner.ScanAsync(stagingDir, cancellationToken).ConfigureAwait(false);
            if (scan.Verdict == ScanVerdict.ThreatDetected)
            {
                throw new ArchiveRejectedException(RejectReason.MalwareDetected,
                    $"{scan.Scanner} reported a threat in this archive. Nothing was kept. {scan.Detail}".Trim());
            }

            return new StagingResult(id, stagingDir, extraction.Format, files, extraction.Excluded, scan);
        }
        catch (ArchiveRejectedException ex) when (ex.StagingInUse)
        {
            throw;
        }
        catch
        {
            DeleteOwned(stagingDir);
            throw;
        }
    }

    /// <summary>Extracts into the staging folder already created by the caller. Scanning remains in the parent process.</summary>
    public ArchiveExtraction Extract(ArchiveExtractionRequest request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (request.StateRoot != _paths.StateRoot || request.LibraryRoot != _paths.LibraryRoot
            || !Guid.TryParseExact(request.StagingId, "N", out _))
        {
            throw new ArchiveRejectedException(RejectReason.UnsafePath, "The staging folder is invalid.");
        }

        var stagingDir = Path.Combine(_paths.StagingDirectory, request.StagingId);
        using var ownership = OpenExtractionMutex(request.StagingId);
        if (!TryAcquire(ownership))
        {
            throw new ArchiveRejectedException(RejectReason.Unreadable, "The staging folder is in use.") { StagingInUse = true };
        }

        try
        {
            EnsureOwnedExtractionFolder(stagingDir);
            using var lease = OpenExtractionFileLease(request.StagingId);
            EnsureOwnedExtractionFolder(stagingDir);

            ApplyDecoderLimits();
            BeforeDecoding?.Invoke(stagingDir);
            var clock = Stopwatch.StartNew();
            var source = CheckSource(request.Source);
            var format = DetectFormat(source);
            var (files, excluded) = format == ArchiveFormat.LoosePak
                ? StageLoosePak(source, stagingDir, clock, cancellationToken)
                : StageArchive(source, stagingDir, clock, cancellationToken);
            return new ArchiveExtraction(format, files, excluded);
        }
        finally
        {
            ownership.ReleaseMutex();
        }
    }

    private static void EnsureOwnedExtractionFolder(string stagingDir)
    {
        var directory = new DirectoryInfo(stagingDir);
        if (!directory.Exists || IsLink(directory) || IsLink(directory.Parent!) || IsLink(directory.Parent!.Parent!)
            || !File.Exists(Path.Combine(stagingDir, MarkerFileName)))
        {
            throw new ArchiveRejectedException(RejectReason.UnsafePath, "The staging folder is not owned by ObsidianMM.");
        }
    }

    private Mutex OpenExtractionMutex(string id)
    {
        try
        {
            return StagingMutexFactory(id);
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or WaitHandleCannotBeOpenedException)
        {
            throw new ArchiveRejectedException(RejectReason.Unreadable, "ObsidianMM could not open the archive staging lock.") { StagingInUse = true };
        }
    }

    private FileStream? OpenExtractionFileLease(string id)
    {
        try
        {
            return OpenStagingFileLease(id);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new ArchiveRejectedException(RejectReason.Unreadable, "ObsidianMM could not reserve the archive staging folder.") { StagingInUse = true };
        }
    }

    public void Discard(StagingResult staging)
    {
        ArgumentNullException.ThrowIfNull(staging);
        DeleteOwned(staging.Directory);
    }

    public int ReconcileAbandoned()
    {
        var root = new DirectoryInfo(_paths.StagingDirectory);
        if (!root.Exists || IsLink(root))
        {
            return 0;
        }

        var removed = 0;
        foreach (var dir in root.EnumerateDirectories())
        {
            if (DeleteOwned(dir.FullName))
            {
                removed++;
            }
        }

        return removed;
    }

    private FileInfo CheckSource(string sourcePath)
    {
        if (string.IsNullOrWhiteSpace(sourcePath) || !Path.IsPathFullyQualified(sourcePath))
        {
            throw new ArchiveRejectedException(RejectReason.NotFound, "Choose a mod archive by its full path.");
        }

        var source = new FileInfo(sourcePath);
        if (!source.Exists)
        {
            throw new ArchiveRejectedException(RejectReason.NotFound, "The archive was not found.");
        }

        if (IsLink(source))
        {
            throw new ArchiveRejectedException(RejectReason.LinkEntry, "The selected file is a link. Choose the real archive.");
        }

        if (source.Length > _limits.MaxArchiveBytes)
        {
            throw new ArchiveRejectedException(RejectReason.TooLarge, $"The archive is larger than {_limits.MaxArchiveBytes / (1024 * 1024)} MiB.");
        }

        return source;
    }

    /// <summary>Identifies the format by its signature bytes. The file extension is not trusted.</summary>
    internal static ArchiveFormat DetectFormat(FileInfo source)
    {
        Span<byte> head = stackalloc byte[8];
        int read;
        using (var stream = source.OpenRead())
        {
            read = stream.ReadAtLeast(head, head.Length, throwOnEndOfStream: false);
        }

        head = head[..read];
        if (head.StartsWith("PK\x03\x04"u8) || head.StartsWith("PK\x05\x06"u8))
        {
            return ArchiveFormat.Zip;
        }

        if (head.StartsWith(SevenZipSignature))
        {
            return ArchiveFormat.SevenZip;
        }

        if (head.StartsWith("Rar!\x1A\x07"u8))
        {
            return ArchiveFormat.Rar;
        }

        if (string.Equals(source.Extension, ".pak", StringComparison.OrdinalIgnoreCase))
        {
            return ArchiveFormat.LoosePak;
        }

        throw new ArchiveRejectedException(RejectReason.UnsupportedFormat,
            "Unsupported file. ObsidianMM accepts .zip, .7z and .rar archives, or a single .pak file.");
    }

    private (List<StagedFile>, List<ExcludedEntry>) StageLoosePak(FileInfo source, string stagingDir, Stopwatch clock, CancellationToken ct)
    {
        var name = ArchivePathRules.Normalize(source.Name, out var reason)
            ?? throw new ArchiveRejectedException(RejectReason.UnsafePath, $"Unsafe file name: {reason}", source.Name);

        EnsureSpace(source.Length);
        using var input = source.OpenRead();
        var file = WriteFile(input, stagingDir, name, totalSoFar: 0, clock, ct);
        return ([file], []);
    }

    private (List<StagedFile>, List<ExcludedEntry>) StageArchive(FileInfo source, string stagingDir, Stopwatch clock, CancellationToken ct)
    {
        IArchive archive;
        try
        {
            archive = ArchiveFactory.OpenArchive(source.FullName);
        }
        catch (Exception ex) when (ex is not OperationCanceledException and not OutOfMemoryException)
        {
            throw Rejection(ex, "The archive is damaged or could not be read.");
        }

        using (archive)
        {
            // Pass 1: validate everything before writing a single byte.
            ExtractionPlan plan;
            try
            {
                plan = Validate(archive, ct);
            }
            catch (Exception ex) when (ex is not ArchiveRejectedException and not OperationCanceledException and not OutOfMemoryException)
            {
                throw Rejection(ex, "The archive is damaged or its file list could not be read.");
            }

            EnsureSpace(plan.DeclaredBytes);

            // Pass 2: extract. Solid archives (most 7z, some RAR) are read sequentially; others entry by entry.
            var files = new List<StagedFile>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            long total = 0;

            void Extract(string? key, bool isDirectory, Func<Stream> open)
            {
                ct.ThrowIfCancellationRequested();
                if (isDirectory || key is null || plan.Excluded.Contains(key))
                {
                    return;
                }

                if (!plan.Files.TryGetValue(key, out var relative) || !seen.Add(key))
                {
                    throw new ArchiveRejectedException(RejectReason.Inconsistent,
                        "The archive's contents changed between checks or list the same entry twice.", key);
                }

                using var input = open();
                var staged = WriteFile(input, stagingDir, relative, total, clock, ct);
                total += staged.SizeBytes;
                files.Add(staged);
            }

            try
            {
                if (archive.IsSolid)
                {
                    using var reader = archive.ExtractAllEntries();
                    while (reader.MoveToNextEntry())
                    {
                        Extract(reader.Entry.Key, reader.Entry.IsDirectory, reader.OpenEntryStream);
                    }
                }
                else
                {
                    foreach (var entry in archive.Entries)
                    {
                        Extract(entry.Key, entry.IsDirectory, entry.OpenEntryStream);
                    }
                }
            }
            catch (Exception ex) when (ex is not ArchiveRejectedException and not OperationCanceledException and not IOException and not OutOfMemoryException)
            {
                throw Rejection(ex, $"The archive is damaged or could not be extracted ({ex.GetType().Name}).");
            }

            if (files.Count != plan.Files.Count)
            {
                throw new ArchiveRejectedException(RejectReason.Inconsistent, "Some files listed in the archive could not be extracted.");
            }

            return (files, plan.ExcludedEntries);
        }
    }

    /// <summary>
    /// Sets SharpCompress's decoder memory limits to ObsidianMM's own values before every staging (S03, RISK-003).
    /// SharpCompress checks a declared LZMA, PPMd or RAR dictionary against these limits before allocating it, and grows
    /// LZMA2 history only from data actually decoded, up to the limit. The limits are process-wide settings, so they are
    /// put back each time in case anything else (or a library upgrade) changed them.
    /// </summary>
    private static void ApplyDecoderLimits()
    {
        DictionarySizeLimits.Lzma = MaxDecoderMemoryBytes;
        DictionarySizeLimits.Lzma2 = MaxDecoderMemoryBytes;
        DictionarySizeLimits.Ppmd = MaxDecoderMemoryBytes;
        DictionarySizeLimits.Rar5 = MaxDecoderMemoryBytes;
        DictionarySizeLimits.Rar4 = 4L * 1024 * 1024;           // the RAR4 format maximum
        DictionarySizeLimits.ZStandard = 2 * MaxDecoderMemoryBytes; // SharpCompress's own default
    }

    /// <summary>A decoder refusing a dictionary over the limit gets its own reason; anything else is "damaged".</summary>
    private static ArchiveRejectedException Rejection(Exception ex, string damaged) =>
        ex is InvalidFormatException && ex.Message.Contains("dictionary", StringComparison.OrdinalIgnoreCase)
            ? new ArchiveRejectedException(RejectReason.TooMuchMemory,
                $"This archive needs more memory to unpack than ObsidianMM allows ({MaxDecoderMemoryBytes / (1024 * 1024)} MiB per file). "
                + "It may be crafted to exhaust memory, or packed with an unusually large dictionary. Re-pack it with a dictionary of 64 MB or less.")
            : new ArchiveRejectedException(RejectReason.Unreadable, damaged);

    private sealed record ExtractionPlan(
        Dictionary<string, string> Files,
        HashSet<string> Excluded,
        List<ExcludedEntry> ExcludedEntries,
        long DeclaredBytes);

    private ExtractionPlan Validate(IArchive archive, CancellationToken cancellationToken)
    {
        var files = new Dictionary<string, string>(StringComparer.Ordinal);
        var excluded = new HashSet<string>(StringComparer.Ordinal);
        var excludedEntries = new List<ExcludedEntry>();
        var fileKeys = new Dictionary<string, string>(StringComparer.Ordinal);   // collision key -> display name
        var folderKeys = new HashSet<string>(StringComparer.Ordinal);
        long declared = 0;
        var count = 0;

        foreach (var entry in archive.Entries)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (++count > _limits.MaxEntries)
            {
                throw new ArchiveRejectedException(RejectReason.TooManyEntries, $"The archive has more than {_limits.MaxEntries:N0} entries.");
            }

            var key = entry.Key ?? string.Empty;
            if (entry.IsEncrypted)
            {
                throw new ArchiveRejectedException(RejectReason.Encrypted, "Password-protected archives are not supported.", key);
            }

            if (entry.IsSplitAfter || entry.VolumeIndexLast > entry.VolumeIndexFirst)
            {
                throw new ArchiveRejectedException(RejectReason.MultiVolume, "Multi-part archives are not supported. Join the parts into one archive first.", key);
            }

            if (IsLinkEntry(entry))
            {
                throw new ArchiveRejectedException(RejectReason.LinkEntry, "The archive contains a link or junction, which could redirect files outside the mod.", key);
            }

            var relative = ArchivePathRules.Normalize(key, out var reason)
                ?? throw new ArchiveRejectedException(RejectReason.UnsafePath, $"Unsafe name in archive: {reason}", key);

            if (string.Equals(relative, MarkerFileName, StringComparison.OrdinalIgnoreCase))
            {
                throw new ArchiveRejectedException(RejectReason.UnsafePath, "The archive uses a file name reserved by ObsidianMM.", key);
            }

            // Register every parent folder so a file named like a folder ("a" and "a\b.pak") is caught.
            var parts = relative.Split('\\');
            for (var i = 1; i < parts.Length; i++)
            {
                var folder = ArchivePathRules.CollisionKey(string.Join('\\', parts[..i]));
                if (fileKeys.ContainsKey(folder))
                {
                    throw new ArchiveRejectedException(RejectReason.NameCollision, "A file and a folder have the same name.", key);
                }

                folderKeys.Add(folder);
            }

            if (entry.IsDirectory)
            {
                folderKeys.Add(ArchivePathRules.CollisionKey(relative));
                continue;
            }

            if (FileTypePolicy.Classify(relative) == FileRisk.Blocked)
            {
                excluded.Add(key);
                excludedEntries.Add(new ExcludedEntry(relative, "Installers and scripts are never extracted or run."));
                continue;
            }

            var collision = ArchivePathRules.CollisionKey(relative);
            if (folderKeys.Contains(collision) || !fileKeys.TryAdd(collision, relative))
            {
                throw new ArchiveRejectedException(RejectReason.NameCollision,
                    "Two entries would become the same file on Windows (names differing only by letter case or look-alike characters).", key);
            }

            if (entry.Size < 0 || entry.Size > _limits.MaxEntryBytes)
            {
                throw new ArchiveRejectedException(RejectReason.ExpandedTooLarge, "A file in the archive is larger than the allowed size.", key);
            }

            declared += entry.Size;
            if (declared > _limits.MaxTotalBytes)
            {
                throw new ArchiveRejectedException(RejectReason.ExpandedTooLarge,
                    $"The archive would expand to more than {_limits.MaxTotalBytes / (1024 * 1024)} MiB.");
            }

            if (!files.TryAdd(key, relative))
            {
                throw new ArchiveRejectedException(RejectReason.NameCollision, "The archive lists the same entry twice.", key);
            }
        }

        return new ExtractionPlan(files, excluded, excludedEntries, declared);
    }

    private static bool IsLinkEntry(IArchiveEntry entry)
    {
        if (!string.IsNullOrEmpty(entry.LinkTarget))
        {
            return true;
        }

        if (entry.Attrib is int attrib)
        {
            if ((attrib & WindowsReparseAttribute) != 0)
            {
                return true;
            }

            if (((attrib >> 16) & UnixFileTypeMask) == UnixSymlinkType)
            {
                return true;
            }
        }

        return false;
    }

    private void EnsureSpace(long bytes)
    {
        long free;
        try
        {
            free = _freeSpace(_paths.StagingDirectory);
        }
        catch (Exception ex) when (ex is IOException or ArgumentException or UnauthorizedAccessException)
        {
            return; // Unknown free space; streaming limits still apply.
        }

        if (free - bytes < _limits.FreeSpaceMarginBytes)
        {
            throw new ArchiveRejectedException(RejectReason.InsufficientSpace,
                $"Not enough free disk space to unpack this archive safely (needs about {(bytes + _limits.FreeSpaceMarginBytes) / (1024 * 1024)} MiB).");
        }
    }

    private StagedFile WriteFile(Stream input, string stagingDir, string relative, long totalSoFar, Stopwatch clock, CancellationToken ct)
    {
        var target = Path.GetFullPath(Path.Combine(stagingDir, relative.Replace('\\', Path.DirectorySeparatorChar)));
        if (!PathRules.IsSameOrInside(stagingDir, target) || string.Equals(Path.TrimEndingDirectorySeparator(target), stagingDir, StringComparison.OrdinalIgnoreCase))
        {
            throw new ArchiveRejectedException(RejectReason.UnsafePath, "An entry would be written outside the staging folder.", relative);
        }

        Directory.CreateDirectory(Path.GetDirectoryName(target)!);

        long written = 0;
        using var sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        using (var output = new FileStream(target, FileMode.CreateNew, FileAccess.Write, FileShare.None, BufferSize))
        {
            var buffer = new byte[BufferSize];
            while (true)
            {
                ct.ThrowIfCancellationRequested();
                var read = input.Read(buffer, 0, buffer.Length);
                ct.ThrowIfCancellationRequested();
                if (read == 0)
                {
                    break;
                }

                written += read;
                if (written > _limits.MaxEntryBytes)
                {
                    throw new ArchiveRejectedException(RejectReason.ExpandedTooLarge, "A file expanded beyond the allowed size (possible archive bomb).", relative);
                }

                if (totalSoFar + written > _limits.MaxTotalBytes)
                {
                    throw new ArchiveRejectedException(RejectReason.ExpandedTooLarge, "The archive expanded beyond the allowed total size (possible archive bomb).");
                }

                if (clock.Elapsed > _limits.MaxDuration)
                {
                    throw new ArchiveRejectedException(RejectReason.TimedOut, "Unpacking took too long and was stopped.");
                }

                sha.AppendData(buffer, 0, read);
                output.Write(buffer, 0, read);
            }

            output.Flush(flushToDisk: true);
        }

        return new StagedFile(relative, written, Convert.ToHexStringLower(sha.GetHashAndReset()), FileTypePolicy.Classify(relative));
    }

    /// <summary>Deletes a folder only if it is directly inside the staging root and carries the marker file.</summary>
    private bool DeleteOwned(string directory)
    {
        try
        {
            var dir = new DirectoryInfo(directory);
            var parent = dir.Parent?.FullName;
            if (!dir.Exists || IsLink(dir) || parent is null
                || !string.Equals(Path.TrimEndingDirectorySeparator(parent), Path.TrimEndingDirectorySeparator(Path.GetFullPath(_paths.StagingDirectory)), StringComparison.OrdinalIgnoreCase)
                || IsLink(dir.Parent!))
            {
                return false;
            }

            if (!Guid.TryParseExact(dir.Name, "N", out _))
            {
                return false;
            }

            using var ownership = StagingMutexFactory(dir.Name);
            if (!TryAcquire(ownership))
            {
                return false;
            }

            try
            {
                using var lease = OpenStagingFileLease(dir.Name);
                var marker = new FileInfo(Path.Combine(dir.FullName, MarkerFileName));
                if (!marker.Exists || IsLink(marker))
                {
                    return false;
                }

                foreach (var file in dir.EnumerateFiles("*", SearchOption.AllDirectories))
                {
                    file.Attributes = FileAttributes.Normal;
                }

                dir.Delete(recursive: true);
                return true;
            }
            finally
            {
                ownership.ReleaseMutex();
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or WaitHandleCannotBeOpenedException)
        {
            return false;
        }
    }

    // Windows sessions can share a library. The lease lives beside the folder so cleanup can delete the
    // folder while it holds the lease, and Windows removes the lease when its handle closes.
    private FileStream? OpenStagingFileLease(string id) => OperatingSystem.IsWindows()
        ? new FileStream(Path.Combine(_paths.StagingDirectory, id.ToLowerInvariant() + ".lock"),
            FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None, 1, FileOptions.DeleteOnClose)
        : null;

    // The app and its archive worker run in the same Windows session.
    private static Mutex OpenStagingMutex(string id) =>
        new(false, StagingMutexName(id));

    internal static string StagingMutexName(string id) =>
        (OperatingSystem.IsWindows() ? @"Local\" : "") + "ObsidianMM.ArchiveStaging." + id.ToLowerInvariant();

    private static bool TryAcquire(Mutex ownership)
    {
        try
        {
            return ownership.WaitOne(0);
        }
        catch (AbandonedMutexException)
        {
            // The previous owner exited; this thread now holds the mutex.
            return true;
        }
    }

    private static bool IsLink(FileSystemInfo info) =>
        info.Attributes.HasFlag(FileAttributes.ReparsePoint) || info.LinkTarget is not null;
}


public sealed record ArchiveExtractionRequest(string Source, string StateRoot, string LibraryRoot, string StagingId, StagingLimits Limits);

public sealed record ArchiveExtraction(ArchiveFormat Format, List<StagedFile> Files, List<ExcludedEntry> Excluded);
