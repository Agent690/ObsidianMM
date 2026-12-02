using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using Microsoft.Win32.SafeHandles;
using ObsidianMM.Core.Archives;
using ObsidianMM.Core.Deployment;
using ObsidianMM.Core.Storage;

namespace ObsidianMM.Deployment;

/// <summary>
/// File operations used by deployment, each re-checking the path right before use (blueprint §7: revalidate parents
/// and handle identity immediately before writes).
/// </summary>
public static partial class SafeFiles
{
    private const int BufferSize = 256 * 1024;

    /// <summary>
    /// Resolves a relative target to a full path inside <paramref name="deployRootRelative"/> under the game root, and
    /// verifies that no folder on the way (from the game root down) is a link or junction.
    /// </summary>
    public static string ResolveTarget(string gameRoot, string deployRootRelative, string relativePath)
    {
        var normalized = ArchivePathRules.Normalize(relativePath, out var reason)
            ?? throw new DeploymentRefusedException(RefusalReason.UnsafeTarget, $"Unsafe target path: {reason}", relativePath);
        var deployNormalized = ArchivePathRules.Normalize(deployRootRelative, out reason)
            ?? throw new DeploymentRefusedException(RefusalReason.UnsafeTarget, $"Unsafe deploy folder: {reason}", deployRootRelative);

        var root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(gameRoot));
        var deployRoot = Path.Combine(root, ToPlatform(deployNormalized));
        var target = Path.GetFullPath(Path.Combine(root, ToPlatform(normalized)));

        if (!PathRules.IsSameOrInside(deployRoot, target) || string.Equals(Path.TrimEndingDirectorySeparator(target), deployRoot, StringComparison.OrdinalIgnoreCase))
        {
            throw new DeploymentRefusedException(RefusalReason.OutsideDeployRoot,
                $"Mods may only change files inside {deployNormalized}.", relativePath);
        }

        EnsureNoLinksOnPath(root, Path.GetDirectoryName(target)!);
        return target;
    }

    /// <summary>Walks from the game root to <paramref name="directory"/>; every existing folder must be a real folder.</summary>
    public static void EnsureNoLinksOnPath(string root, string directory)
    {
        var rootInfo = new DirectoryInfo(root);
        if (!rootInfo.Exists)
        {
            throw new DeploymentRefusedException(RefusalReason.UnsafeTarget, "The game folder does not exist.");
        }

        if (IsLink(rootInfo))
        {
            throw new DeploymentRefusedException(RefusalReason.UnsafeTarget, "The game folder is a link or junction.");
        }

        var relative = Path.GetRelativePath(root, directory);
        if (relative == ".")
        {
            return;
        }

        var current = root;
        foreach (var part in relative.Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries))
        {
            current = Path.Combine(current, part);
            var info = new DirectoryInfo(current);
            if (!info.Exists)
            {
                return; // Nothing below can exist yet; it will be created as a real folder.
            }

            if (IsLink(info))
            {
                throw new DeploymentRefusedException(RefusalReason.UnsafeTarget, $"A folder on the way is a link or junction: {part}");
            }
        }
    }

    /// <summary>Refuses a target that is a link or has more than one hard link, so a write cannot reach another file.</summary>
    public static void EnsurePlainFile(string path)
    {
        var info = new FileInfo(path);
        if (!info.Exists)
        {
            return;
        }

        if (IsLink(info))
        {
            throw new DeploymentRefusedException(RefusalReason.UnsafeTarget, "The target file is a link.", info.Name);
        }

        if (HardLinkCount(path) > 1)
        {
            throw new DeploymentRefusedException(RefusalReason.UnsafeTarget, "The target file is hard-linked to another file.", info.Name);
        }
    }

    public static string? Sha256OrNull(string path)
    {
        if (!File.Exists(path))
        {
            return null;
        }

        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, BufferSize, FileOptions.SequentialScan);
        return Convert.ToHexStringLower(SHA256.HashData(stream));
    }

    /// <summary>Copies to a new temporary file next to the destination and verifies the hash. Returns the temp path.</summary>
    public static void CopyVerified(string source, string destination, string expectedSha256)
    {
        using var input = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.Read, BufferSize, FileOptions.SequentialScan);
        var output = new FileStream(destination, FileMode.CreateNew, FileAccess.Write, FileShare.None, BufferSize);
        try
        {
            using (output)
            using (var sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA256))
            {
                var buffer = new byte[BufferSize];
                int read;
                while ((read = input.Read(buffer, 0, buffer.Length)) > 0)
                {
                    sha.AppendData(buffer, 0, read);
                    output.Write(buffer, 0, read);
                }

                output.Flush(flushToDisk: true);
                if (!string.Equals(Convert.ToHexStringLower(sha.GetHashAndReset()), expectedSha256, StringComparison.Ordinal))
                {
                    throw new IOException($"Copy of {Path.GetFileName(source)} did not match its expected content.");
                }
            }
        }
        catch
        {
            File.Delete(destination);
            throw;
        }
    }

    public static bool IsLink(FileSystemInfo info) =>
        info.Attributes.HasFlag(FileAttributes.ReparsePoint) || info.LinkTarget is not null;

    internal static string ToPlatform(string relative) => relative.Replace('\\', Path.DirectorySeparatorChar);

    /// <summary>Number of hard links to a file (Windows). Returns 1 elsewhere or when it cannot be read.</summary>
    public static int HardLinkCount(string path)
    {
        if (!OperatingSystem.IsWindows())
        {
            return 1;
        }

        using SafeFileHandle handle = File.OpenHandle(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        if (!GetFileInformationByHandle(handle, out var info))
        {
            throw new IOException("Could not read file information.", new Win32Exception(Marshal.GetLastPInvokeError()));
        }

        return (int)info.NumberOfLinks;
    }

    /// <summary>BY_HANDLE_FILE_INFORMATION. FILETIME fields are two DWORDs each, so 4-byte alignment holds throughout.</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct ByHandleFileInformation
    {
        public uint FileAttributes;
        public uint CreationTimeLow;
        public uint CreationTimeHigh;
        public uint LastAccessTimeLow;
        public uint LastAccessTimeHigh;
        public uint LastWriteTimeLow;
        public uint LastWriteTimeHigh;
        public uint VolumeSerialNumber;
        public uint FileSizeHigh;
        public uint FileSizeLow;
        public uint NumberOfLinks;
        public uint FileIndexHigh;
        public uint FileIndexLow;
    }

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetFileInformationByHandle(SafeFileHandle file, out ByHandleFileInformation info);
}
