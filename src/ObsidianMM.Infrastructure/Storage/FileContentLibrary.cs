using System.Security.Cryptography;
using ObsidianMM.Core.Storage;
using ObsidianMM.Infrastructure.Security;

namespace ObsidianMM.Infrastructure.Storage;

/// <summary>
/// Content-addressed archive store: <c>archives/&lt;first two hex&gt;/&lt;sha256&gt;&lt;ext&gt;</c>, marked read-only.
/// Imports stream into a private temp file while hashing, then move into place in one step, so a crash
/// never leaves a partial archive under its final name. Identical content is stored once.
/// </summary>
public sealed class FileContentLibrary : IContentLibrary
{
    /// <summary>Default upper bound for a single imported archive (blueprint: bounded inputs).</summary>
    public const long DefaultMaxArchiveBytes = 8L * 1024 * 1024 * 1024;

    private const string PartialSuffix = ".partial";
    private const int BufferSize = 1024 * 1024;

    private static readonly HashSet<string> KnownExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".zip", ".7z", ".rar", ".pak",
    };

    private readonly StoragePaths _paths;
    private readonly long _maxBytes;

    public FileContentLibrary(StoragePaths paths, long maxArchiveBytes = DefaultMaxArchiveBytes)
    {
        ArgumentNullException.ThrowIfNull(paths);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxArchiveBytes, 1);
        _paths = paths;
        _maxBytes = maxArchiveBytes;
    }

    public StoredArchive Import(string sourcePath, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourcePath);
        if (!Path.IsPathFullyQualified(sourcePath))
        {
            throw new ArgumentException("Source must be an absolute path.", nameof(sourcePath));
        }

        var source = new FileInfo(sourcePath);
        if (!source.Exists)
        {
            throw new FileNotFoundException("Archive to import was not found.", sourcePath);
        }

        if (source.Attributes.HasFlag(FileAttributes.ReparsePoint) || source.LinkTarget is not null)
        {
            throw new IOException("Refusing to import a link; select the real file.");
        }

        if (source.Length > _maxBytes)
        {
            throw new IOException($"Archive is larger than the {_maxBytes / (1024 * 1024)} MiB import limit.");
        }

        PrivateDirectory.Ensure(_paths.LibraryRoot);
        PrivateDirectory.Ensure(_paths.ArchivesDirectory);
        PrivateDirectory.Ensure(_paths.LibraryTempDirectory);

        var temp = Path.Combine(_paths.LibraryTempDirectory, Guid.NewGuid().ToString("N") + PartialSuffix);
        try
        {
            string hash;
            long written = 0;
            using (var input = new FileStream(sourcePath, FileMode.Open, FileAccess.Read, FileShare.Read, BufferSize, FileOptions.SequentialScan))
            using (var output = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None, BufferSize))
            using (var sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA256))
            {
                var buffer = new byte[BufferSize];
                int read;
                while ((read = input.Read(buffer, 0, buffer.Length)) > 0)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    written += read;
                    if (written > _maxBytes)
                    {
                        throw new IOException("Archive grew past the import limit while being copied.");
                    }

                    sha.AppendData(buffer, 0, read);
                    output.Write(buffer, 0, read);
                }

                output.Flush(flushToDisk: true);
                hash = Convert.ToHexStringLower(sha.GetHashAndReset());
            }

            var relative = RelativePathFor(hash, Path.GetExtension(sourcePath));
            var final = Path.Combine(_paths.LibraryRoot, relative);

            if (File.Exists(final))
            {
                // Same content already stored: keep the existing immutable copy.
                return new StoredArchive(hash, written, ToForwardSlashes(relative));
            }

            Directory.CreateDirectory(Path.GetDirectoryName(final)!);
            File.Move(temp, final, overwrite: false);
            File.SetAttributes(final, File.GetAttributes(final) | FileAttributes.ReadOnly);

            return new StoredArchive(hash, written, ToForwardSlashes(relative));
        }
        finally
        {
            if (File.Exists(temp))
            {
                File.Delete(temp);
            }
        }
    }

    public ArchiveIntegrity Verify(StoredArchive archive, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(archive);
        var path = ResolveInsideLibrary(archive.RelativePath);
        var info = new FileInfo(path);
        if (!info.Exists)
        {
            return ArchiveIntegrity.Missing;
        }

        if (info.Length != archive.SizeBytes)
        {
            return ArchiveIntegrity.Drifted;
        }

        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, BufferSize, FileOptions.SequentialScan);
        using var sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var buffer = new byte[BufferSize];
        int read;
        while ((read = stream.Read(buffer, 0, buffer.Length)) > 0)
        {
            cancellationToken.ThrowIfCancellationRequested();
            sha.AppendData(buffer, 0, read);
        }

        var actual = Convert.ToHexStringLower(sha.GetHashAndReset());
        return string.Equals(actual, archive.Sha256, StringComparison.Ordinal) ? ArchiveIntegrity.Verified : ArchiveIntegrity.Drifted;
    }

    public StoredArchive? Find(string sha256)
    {
        if (sha256 is not { Length: 64 } || !sha256.All(char.IsAsciiHexDigitLower))
        {
            return null;
        }

        foreach (var ext in KnownExtensions.Select(e => e.ToLowerInvariant()).Append(".bin").Distinct())
        {
            var relative = Path.Combine("archives", sha256[..2], sha256 + ext);
            var info = new FileInfo(ResolveInsideLibrary(relative));
            if (info.Exists)
            {
                return new StoredArchive(sha256, info.Length, relative);
            }
        }

        return null;
    }

    public int ReconcileTemporaryFiles()
    {
        var temp = new DirectoryInfo(_paths.LibraryTempDirectory);
        if (!temp.Exists || temp.Attributes.HasFlag(FileAttributes.ReparsePoint))
        {
            return 0;
        }

        var removed = 0;
        foreach (var file in temp.EnumerateFiles("*" + PartialSuffix, SearchOption.TopDirectoryOnly))
        {
            if (file.Attributes.HasFlag(FileAttributes.ReparsePoint))
            {
                continue;
            }

            file.Delete();
            removed++;
        }

        return removed;
    }

    private static string RelativePathFor(string hash, string extension)
    {
        var ext = KnownExtensions.Contains(extension) ? extension.ToLowerInvariant() : ".bin";
        return Path.Combine("archives", hash[..2], hash + ext);
    }

    private string ResolveInsideLibrary(string relative)
    {
        var full = Path.GetFullPath(Path.Combine(_paths.LibraryRoot, relative));
        if (!PathRules.IsSameOrInside(_paths.ArchivesDirectory, full))
        {
            throw new ArgumentException("Archive path escapes the library.", nameof(relative));
        }

        return full;
    }

    private static string ToForwardSlashes(string path) => path.Replace('\\', '/');
}
