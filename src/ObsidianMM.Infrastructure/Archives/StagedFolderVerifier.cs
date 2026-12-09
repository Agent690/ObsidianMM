using System.Security.Cryptography;
using ObsidianMM.Core.Archives;

namespace ObsidianMM.Infrastructure.Archives;

/// <summary>
/// Re-checks the archive worker's report in the main process. The worker parses hostile input, so its file list, risk
/// labels, sizes and hashes count only where they match the staging folder on disk. The returned records are built from disk.
/// </summary>
internal static class StagedFolderVerifier
{
    public static IReadOnlyList<StagedFile> Verify(string stagingDir, IReadOnlyList<StagedFile> reported)
    {
        var onDisk = ListOnDisk(stagingDir);

        var claimed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var file in reported)
        {
            if (!claimed.Add(file.RelativePath))
            {
                throw Refuse("The archive checker reported the same file twice.");
            }
        }

        if (claimed.Count != onDisk.Count || claimed.Any(name => !onDisk.ContainsKey(name)))
        {
            throw Refuse("The files the archive checker reported do not match the files it left in the staging folder.");
        }

        var verified = new List<StagedFile>(onDisk.Count);
        foreach (var (relative, file) in onDisk)
        {
            if (ArchivePathRules.Normalize(relative, out _) is not { } normalized
                || !string.Equals(normalized, relative, StringComparison.OrdinalIgnoreCase))
            {
                throw Refuse("A file in the staging folder has an unsafe name.");
            }

            var risk = FileTypePolicy.Classify(relative);
            if (risk == FileRisk.Blocked)
            {
                throw Refuse("Installers and scripts are never kept.");
            }

            verified.Add(new StagedFile(relative, file.Length, HashOf(file), risk));
        }

        return verified;
    }

    /// <summary>Every file under the staging folder, found without following links. The root marker file is not an archive file.</summary>
    private static Dictionary<string, FileInfo> ListOnDisk(string stagingDir)
    {
        var files = new Dictionary<string, FileInfo>(StringComparer.OrdinalIgnoreCase);
        var pending = new Stack<DirectoryInfo>();
        pending.Push(new DirectoryInfo(stagingDir));

        while (pending.Count > 0)
        {
            foreach (var entry in pending.Pop().EnumerateFileSystemInfos())
            {
                if (IsLink(entry))
                {
                    throw Refuse("The archive left a link in the staging folder.");
                }

                if (entry is DirectoryInfo folder)
                {
                    pending.Push(folder);
                    continue;
                }

                var relative = Path.GetRelativePath(stagingDir, entry.FullName);
                if (string.Equals(relative, ArchiveStager.MarkerFileName, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                files.Add(relative, (FileInfo)entry);
            }
        }

        return files;
    }

    private static string HashOf(FileInfo file)
    {
        using var stream = file.OpenRead();
        return Convert.ToHexStringLower(SHA256.HashData(stream));
    }

    private static bool IsLink(FileSystemInfo info) =>
        info.Attributes.HasFlag(FileAttributes.ReparsePoint) || info.LinkTarget is not null;

    private static ArchiveRejectedException Refuse(string message) => new(RejectReason.Inconsistent, message);
}
