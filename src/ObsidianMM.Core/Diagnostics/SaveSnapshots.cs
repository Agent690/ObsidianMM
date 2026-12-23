using ObsidianMM.Core.Games;

namespace ObsidianMM.Core.Diagnostics;

/// <summary>
/// Where a game may keep its saves, as a template: <c>{GameRoot}</c> is the install folder and <c>{LocalAppData}</c> is
/// the user's local application data folder. Every existing location is backed up; none is assumed to be the only one.
/// </summary>
public sealed record SaveRootTemplate(string Key, string Template, string Description);

/// <summary>A save location resolved for one installation.</summary>
public sealed record SaveRoot(string Key, string Path, string Description, bool Exists);

public enum SnapshotKind
{
    Manual,
    BeforeRestore,
    BeforeLaunch,
}

/// <summary>A verified copy of a game's save folders (Phase 17). Kept separate from deployment backups of game files.</summary>
public sealed record SaveSnapshot(
    long Id,
    long InstallationId,
    DateTimeOffset CreatedUtc,
    string Label,
    SnapshotKind Kind,
    bool Pinned,
    int FileCount,
    long TotalBytes,
    string FolderName)
{
    public bool IsStale(DateTimeOffset now) => CreatedUtc < now.AddDays(-7);
}

/// <summary>One file in a snapshot manifest: which save location, the path inside it, size and SHA-256.</summary>
public sealed record SaveFileEntry(string RootKey, string RelativePath, long SizeBytes, string Sha256);

public interface ISaveSnapshotStore
{
    SaveSnapshot Add(long installationId, DateTimeOffset createdUtc, string label, SnapshotKind kind, int fileCount, long totalBytes, string folderName);

    IReadOnlyList<SaveSnapshot> List(long installationId);

    SaveSnapshot? Get(long snapshotId);

    void SetPinned(long snapshotId, bool pinned);

    void Delete(long snapshotId);

    bool BackupBeforeLaunch { get; set; }
}

/// <summary>What a restore would change, shown before the user confirms it.</summary>
public sealed record SaveRestorePreview(
    SaveSnapshot Snapshot,
    IReadOnlyList<string> Replaced,
    IReadOnlyList<string> Added,
    IReadOnlyList<string> Removed,
    IReadOnlyList<string> Problems,
    IReadOnlyList<string> Notes)
{
    /// <summary>Identifies the exact paths and contents reviewed for this restore.</summary>
    public string? ApprovalFingerprint { get; init; }

    /// <summary>Confirms returning to the saved state from before an interrupted restore.</summary>
    public bool ResolvesPendingRestore { get; init; }

    public bool CanRestore => Problems.Count == 0;

    public bool ChangesNothing => Replaced.Count + Added.Count + Removed.Count == 0;
}

public sealed record SaveRestoreResult(bool Succeeded, string Message, SaveSnapshot? Before);

public sealed class SaveBackupException(string message) : Exception(message);

public static class SaveRoots
{
    public const string GameRootToken = "{GameRoot}";
    public const string LocalAppDataToken = "{LocalAppData}";

    public static IReadOnlyList<SaveRoot> Resolve(GameProfile profile, string gameRoot, string localAppData)
    {
        ArgumentNullException.ThrowIfNull(profile);
        return profile.SaveRoots.Select(t =>
        {
            var path = t.Template.Replace(GameRootToken, gameRoot.TrimEnd('\\', '/'), StringComparison.Ordinal)
                .Replace(LocalAppDataToken, localAppData.TrimEnd('\\', '/'), StringComparison.Ordinal)
                .Replace('\\', System.IO.Path.DirectorySeparatorChar);
            path = System.IO.Path.GetFullPath(path);
            return new SaveRoot(t.Key, path, t.Description, Directory.Exists(path));
        }).ToList();
    }

    /// <summary>
    /// A manifest path is restorable only if it stays inside its save location: relative, no "..", no drive or stream
    /// names, no control characters. Returns the full target path, or null.
    /// </summary>
    public static string? SafeTarget(string root, string relativePath)
    {
        ArgumentNullException.ThrowIfNull(root);
        if (string.IsNullOrWhiteSpace(relativePath) || relativePath.Length > 400 || relativePath.Any(char.IsControl)
            || relativePath.Contains(':', StringComparison.Ordinal) || System.IO.Path.IsPathRooted(relativePath)
            || relativePath.StartsWith('\\') || relativePath.StartsWith('/'))
        {
            return null;
        }

        var segments = relativePath.Split('\\', '/');
        if (segments.Any(s => s.Length == 0 || s == "." || s == ".." || s.EndsWith(' ') || s.EndsWith('.')))
        {
            return null;
        }

        var full = System.IO.Path.GetFullPath(System.IO.Path.Combine(root, System.IO.Path.Combine(segments)));
        var rootFull = System.IO.Path.GetFullPath(root).TrimEnd(System.IO.Path.DirectorySeparatorChar) + System.IO.Path.DirectorySeparatorChar;
        return full.StartsWith(rootFull, StringComparison.OrdinalIgnoreCase) ? full : null;
    }
}
