using System.Globalization;
using ObsidianMM.Core.Diagnostics;
using ObsidianMM.Core.Storage;

namespace ObsidianMM.Deployment;

/// <summary>How much space one kind of ObsidianMM data uses.</summary>
public sealed record StorageCategory(string Name, string Explanation, long Bytes, int Files, bool CanFreeSpace);

public sealed record StorageReport(IReadOnlyList<StorageCategory> Categories, IReadOnlyList<UnusedArchive> UnusedArchives)
{
    public long TotalBytes => Categories.Sum(c => c.Bytes);

    public long UnusedBytes => UnusedArchives.Sum(a => a.SizeBytes);
}

public sealed record StorageCleanupResult(int Removed, long FreedBytes, IReadOnlyList<string> Skipped);

public interface IStorageManager
{
    Task<StorageReport> MeasureAsync(CancellationToken cancellationToken);

    /// <summary>Removes exactly the archives the user reviewed, each only if it is still unused at that moment.</summary>
    Task<StorageCleanupResult> RemoveUnusedAsync(IReadOnlyCollection<long> archiveIds, CancellationToken cancellationToken);
}

/// <summary>
/// Storage manager (Phase 17): shows what ObsidianMM's own data uses, and frees space only on request, only for library
/// archives that nothing uses any more, after the user has seen the list. Nothing is removed automatically. Deployment
/// backups and the journal are never offered: recovery and undo depend on them. Save snapshots are managed on Backups.
/// </summary>
public sealed class StorageManager(StoragePaths paths, IArchiveUsage usage, IAppLog? log = null) : IStorageManager
{
    public Task<StorageReport> MeasureAsync(CancellationToken cancellationToken) => Task.Run(() =>
    {
        var unused = usage.ListUnused();
        var (archiveBytes, archiveFiles) = Measure(paths.ArchivesDirectory);
        var categories = new List<StorageCategory>
        {
            new("Mod archives", string.Create(CultureInfo.CurrentCulture,
                $"Every archive you checked or downloaded, kept unchanged so mods can be enabled, repaired and reinstalled. {unused.Count} are no longer used."),
                archiveBytes, archiveFiles, unused.Count > 0),
            Category("Game file backups", "Copies of game files taken before changes, used by recovery and undo. Never removed here.", paths.BackupsDirectory),
            Category("Save snapshots", "Your save backups. Manage them on the Backups page.", paths.SaveSnapshotsDirectory),
            Category("Temporary files", "Unpacked archives and unfinished imports. Cleared automatically at startup.", paths.StagingDirectory, paths.LibraryTempDirectory),
            Category("Database and journal", "Settings, mod records and the change journal.", paths.DatabasePath, paths.JournalDirectory, paths.DatabaseBackupsDirectory),
            Category("Logs", "Redacted local logs, at most 14 days.", paths.LogsDirectory),
        };
        return new StorageReport(categories, unused);
    }, cancellationToken);

    public Task<StorageCleanupResult> RemoveUnusedAsync(IReadOnlyCollection<long> archiveIds, CancellationToken cancellationToken) => Task.Run(() =>
    {
        ArgumentNullException.ThrowIfNull(archiveIds);
        var removed = 0;
        long freed = 0;
        var skipped = new List<string>();
        var archivesRoot = Path.GetFullPath(paths.ArchivesDirectory).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        foreach (var id in archiveIds.Distinct())
        {
            cancellationToken.ThrowIfCancellationRequested();
            var relative = usage.ForgetIfUnused(id);
            if (relative is null)
            {
                skipped.Add(string.Create(CultureInfo.InvariantCulture, $"Archive {id} is in use again and was kept."));
                continue;
            }

            var full = Path.GetFullPath(Path.Combine(paths.LibraryRoot, relative.Replace('\\', Path.DirectorySeparatorChar)));
            try
            {
                var file = new FileInfo(full);
                if (!full.StartsWith(archivesRoot, StringComparison.OrdinalIgnoreCase) || (file.Exists && (file.Attributes & FileAttributes.ReparsePoint) != 0))
                {
                    skipped.Add($"{relative} is not a plain file in the archive folder and was not deleted.");
                    continue;
                }

                if (file.Exists)
                {
                    freed += file.Length;
                    file.Attributes &= ~FileAttributes.ReadOnly; // Library archives are stored read-only so nothing changes them by accident.
                    file.Delete();
                }

                removed++;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                skipped.Add($"{relative}: {ex.Message}");
            }
        }

        log.Info("storage", string.Create(CultureInfo.InvariantCulture, $"Removed {removed} unused archive(s), {freed} bytes freed, {skipped.Count} skipped."));
        return new StorageCleanupResult(removed, freed, skipped);
    }, cancellationToken);

    private static StorageCategory Category(string name, string explanation, params string[] locations)
    {
        long bytes = 0;
        var files = 0;
        foreach (var location in locations)
        {
            var (b, f) = Measure(location);
            bytes += b;
            files += f;
        }

        return new StorageCategory(name, explanation, bytes, files, false);
    }

    /// <summary>Size of a file, or of every file under a folder (links are not followed).</summary>
    private static (long Bytes, int Files) Measure(string location)
    {
        try
        {
            if (File.Exists(location))
            {
                return (new FileInfo(location).Length, 1);
            }

            if (!Directory.Exists(location))
            {
                return (0, 0);
            }

            var files = new DirectoryInfo(location)
                .EnumerateFiles("*", new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = FileAttributes.ReparsePoint, IgnoreInaccessible = true })
                .ToList();
            return (files.Sum(f => f.Length), files.Count);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return (0, 0);
        }
    }
}
