using ObsidianMM.Core.Storage;
using ObsidianMM.Core.Tasks;
using ObsidianMM.Infrastructure.Database;
using ObsidianMM.Infrastructure.Security;

namespace ObsidianMM.Infrastructure.Storage;

public sealed record StorageStartupReport(string? DatabaseBackup, int RemovedTemporaryFiles, ReconcileResult Tasks);

/// <summary>
/// Startup sequence for storage: private folders, schema migration, leftover cleanup and task reconciliation.
/// Safe to run on every start; each step is idempotent.
/// </summary>
public static class StorageBootstrapper
{
    public static StorageStartupReport Initialize(StoragePaths paths, ObsidianDatabase database, IContentLibrary library, ITaskQueue queue)
    {
        ArgumentNullException.ThrowIfNull(paths);
        ArgumentNullException.ThrowIfNull(database);
        ArgumentNullException.ThrowIfNull(library);
        ArgumentNullException.ThrowIfNull(queue);

        PrivateDirectory.Ensure(paths.StateRoot);
        PrivateDirectory.Ensure(paths.JournalDirectory);
        PrivateDirectory.Ensure(paths.SecretsDirectory);
        PrivateDirectory.Ensure(paths.DatabaseBackupsDirectory);
        PrivateDirectory.Ensure(paths.LibraryRoot);
        PrivateDirectory.Ensure(paths.ArchivesDirectory);
        PrivateDirectory.Ensure(paths.LibraryTempDirectory);
        PrivateDirectory.Ensure(paths.StagingDirectory);
        PrivateDirectory.Ensure(paths.BackupsDirectory);
        PrivateDirectory.Ensure(paths.SaveSnapshotsDirectory);
        PrivateDirectory.Ensure(paths.LogsDirectory);

        // Before anything writes to the database: a damaged file is refused, never repaired or written in place (S05).
        if (database.IntegrityProblem() is { } problem)
        {
            throw new DatabaseDamagedException(problem, database.LatestBackup());
        }

        var backup = database.Migrate();
        var removed = library.ReconcileTemporaryFiles();
        var tasks = queue.ReconcileAfterRestart();

        return new StorageStartupReport(backup, removed, tasks);
    }
}
