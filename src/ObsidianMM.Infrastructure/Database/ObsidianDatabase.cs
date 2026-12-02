using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.Data.Sqlite;

namespace ObsidianMM.Infrastructure.Database;

public sealed class DatabaseTooNewException(int found, int supported)
    : InvalidOperationException(string.Create(CultureInfo.InvariantCulture,
        $"The database schema is version {found}, but this ObsidianMM build supports up to {supported}. It was left unchanged; use a newer ObsidianMM."))
{
    public int FoundVersion { get; } = found;

    public int SupportedVersion { get; } = supported;
}

public sealed class MigrationFailedException(int version, Exception inner)
    : InvalidOperationException(string.Create(CultureInfo.InvariantCulture,
        $"Database migration to version {version} failed and was rolled back."), inner)
{
    public int Version { get; } = version;
}

/// <summary>The database file is damaged. Nothing was written to it (S05, RISK-004).</summary>
public sealed class DatabaseDamagedException(string detail, string? latestBackup)
    : InvalidOperationException("ObsidianMM's database is damaged, so nothing was written to it. " + detail)
{
    public string Detail { get; } = detail;

    /// <summary>The newest migration backup, if any, that could replace the damaged file.</summary>
    public string? LatestBackup { get; } = latestBackup;
}

/// <summary>
/// The local SQLite database. Opens connections with foreign keys enforced and WAL journaling,
/// and applies forward-only migrations, each atomically, after taking a backup of the existing file.
/// </summary>
public sealed partial class ObsidianDatabase
{
    private const int SqliteCorrupt = 11;      // SQLITE_CORRUPT
    private const int SqliteNotADatabase = 26; // SQLITE_NOTADB

    private readonly string _connectionString;
    private readonly IReadOnlyList<Migration> _migrations;

    public ObsidianDatabase(string databasePath, string backupDirectory, IReadOnlyList<Migration>? migrations = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(databasePath);
        ArgumentException.ThrowIfNullOrWhiteSpace(backupDirectory);
        if (!Path.IsPathFullyQualified(databasePath) || !Path.IsPathFullyQualified(backupDirectory))
        {
            throw new ArgumentException("Database and backup paths must be absolute.");
        }

        DatabasePath = databasePath;
        BackupDirectory = backupDirectory;
        _migrations = migrations ?? Schema.Migrations;
        if (_migrations.Count == 0 || _migrations.Select((m, i) => m.Version == i + 1).Any(ok => !ok))
        {
            throw new ArgumentException("Migrations must be numbered 1, 2, 3 … without gaps.", nameof(migrations));
        }

        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = databasePath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Cache = SqliteCacheMode.Private,
            Pooling = false,
            ForeignKeys = true,
        }.ToString();
    }

    public string DatabasePath { get; }

    public string BackupDirectory { get; }

    public int LatestVersion => _migrations[^1].Version;

    /// <summary>How many migration backups are kept; older ones are removed after a successful migration (S05).</summary>
    public const int KeepMigrationBackups = 5;

    /// <summary>
    /// Null when the database passes <c>PRAGMA quick_check</c> (or does not exist yet); otherwise what is wrong. Only reads:
    /// startup calls this before anything writes, so a damaged file is never written to (S05, RISK-004).
    /// </summary>
    public string? IntegrityProblem() => File.Exists(DatabasePath) ? IntegrityOf(DatabasePath) : null;

    /// <summary>The newest of ObsidianMM's own migration backups, or null when there is none.</summary>
    public string? LatestBackup() => MigrationBackups().Select(b => b.Path).FirstOrDefault();

    /// <summary>
    /// Replaces the damaged database with one of ObsidianMM's migration backups, after checking the backup itself. The
    /// damaged file (and its WAL files) is moved aside, never deleted. Returns where it was kept. The next start migrates
    /// the backup to the current schema as usual.
    /// </summary>
    public string RestoreFromBackup(string backupPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(backupPath);
        var backup = Path.GetFullPath(backupPath);
        if (!MigrationBackups().Any(b => string.Equals(Path.GetFullPath(b.Path), backup, StringComparison.OrdinalIgnoreCase)))
        {
            throw new ArgumentException("This is not one of ObsidianMM's database backups.", nameof(backupPath));
        }

        if (IntegrityOf(backup) is { } problem)
        {
            throw new DatabaseDamagedException("The backup is damaged too: " + problem, null);
        }

        var kept = DatabasePath + string.Create(CultureInfo.InvariantCulture, $".damaged-{DateTime.UtcNow:yyyyMMdd'T'HHmmss'Z'}");
        if (File.Exists(DatabasePath))
        {
            File.Move(DatabasePath, kept);
        }

        foreach (var suffix in new[] { "-wal", "-shm" })
        {
            if (File.Exists(DatabasePath + suffix))
            {
                File.Move(DatabasePath + suffix, kept + suffix);
            }
        }

        File.Copy(backup, DatabasePath);
        return kept;
    }

    private static string? IntegrityOf(string path)
    {
        // Read-write mode only because SQLite needs it to open a WAL database at all; quick_check itself only reads.
        var connectionString = new SqliteConnectionStringBuilder { DataSource = path, Mode = SqliteOpenMode.ReadWrite, Pooling = false }.ToString();
        try
        {
            using var connection = new SqliteConnection(connectionString);
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = "PRAGMA quick_check(10);";
            var rows = new List<string>();
            using (var reader = command.ExecuteReader())
            {
                while (reader.Read())
                {
                    rows.Add(reader.GetString(0));
                }
            }

            return rows is ["ok"] ? null : string.Join(" ", rows);
        }
        catch (SqliteException ex) when (ex.SqliteErrorCode is SqliteCorrupt or SqliteNotADatabase)
        {
            return ex.Message;
        }
    }

    [GeneratedRegex(@"^obsidianmm-v\d+-(\d{8}T\d{6}Z)-[0-9a-f]{32}\.db\z", RegexOptions.CultureInvariant)]
    private static partial Regex BackupName();

    /// <summary>ObsidianMM's own migration backups (by their exact name pattern), newest first.</summary>
    private List<(string Path, string Stamp)> MigrationBackups()
    {
        if (!Directory.Exists(BackupDirectory))
        {
            return [];
        }

        return Directory.EnumerateFiles(BackupDirectory, "obsidianmm-v*.db")
            .Select(path => (Path: path, Match: BackupName().Match(Path.GetFileName(path))))
            .Where(b => b.Match.Success)
            .Select(b => (b.Path, Stamp: b.Match.Groups[1].Value))
            .OrderByDescending(b => b.Stamp, StringComparer.Ordinal)
            .ThenByDescending(b => File.GetLastWriteTimeUtc(b.Path))
            .ToList();
    }

    /// <summary>Keeps the newest <see cref="KeepMigrationBackups"/> backups (always including <paramref name="keep"/>).</summary>
    private void PruneBackups(string keep)
    {
        foreach (var (path, _) in MigrationBackups().Skip(KeepMigrationBackups))
        {
            if (string.Equals(path, keep, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            try
            {
                File.Delete(path);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // A backup that cannot be removed now is tried again after the next migration.
            }
        }
    }

    public SqliteConnection Open()
    {
        var connection = new SqliteConnection(_connectionString);
        connection.Open();
        // FULL: every commit is flushed to disk before it is reported done, so a power cut cannot lose a committed change
        // (S05). It is a per-connection setting, so it is set on every connection instead of relying on the build default.
        Execute(connection, "PRAGMA busy_timeout = 5000; PRAGMA synchronous = FULL;");
        return connection;
    }

    public int GetVersion()
    {
        using var connection = Open();
        return ReadVersion(connection);
    }

    /// <summary>
    /// Brings the schema up to date. Refuses databases from newer builds without touching them.
    /// Returns the path of the pre-migration backup, or null when none was needed.
    /// </summary>
    public string? Migrate()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(DatabasePath)!);

        using var connection = Open();
        var current = ReadVersion(connection);

        if (current > LatestVersion)
        {
            throw new DatabaseTooNewException(current, LatestVersion);
        }

        if (current == LatestVersion)
        {
            return null;
        }

        // WAL cannot be switched inside a transaction; it persists in the file once set.
        Execute(connection, "PRAGMA journal_mode = WAL;");

        string? backup = null;
        if (current > 0)
        {
            backup = Backup(connection, current);
        }

        foreach (var migration in _migrations.Where(m => m.Version > current))
        {
            using var tx = connection.BeginTransaction();
            try
            {
                Execute(connection, migration.Sql, tx);
                Execute(connection, string.Create(CultureInfo.InvariantCulture, $"PRAGMA user_version = {migration.Version};"), tx);
                tx.Commit();
            }
            catch (SqliteException ex)
            {
                // Disposing the uncommitted transaction rolls back the schema change and the version bump.
                throw new MigrationFailedException(migration.Version, ex);
            }
        }

        var check = ExecuteScalar(connection, "PRAGMA foreign_key_check;");
        if (check is not null)
        {
            throw new InvalidOperationException("Foreign key check failed after migration.");
        }

        if (backup is not null)
        {
            PruneBackups(keep: backup);
        }

        return backup;
    }

    private string Backup(SqliteConnection source, int version)
    {
        Directory.CreateDirectory(BackupDirectory);
        var name = string.Create(CultureInfo.InvariantCulture,
            $"obsidianmm-v{version}-{DateTime.UtcNow:yyyyMMdd'T'HHmmss'Z'}-{Guid.NewGuid():N}.db");
        var path = Path.Combine(BackupDirectory, name);

        using (var target = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, Pooling = false }.ToString()))
        {
            target.Open();
            source.BackupDatabase(target);
        }

        return path;
    }

    private static int ReadVersion(SqliteConnection connection) =>
        Convert.ToInt32(ExecuteScalar(connection, "PRAGMA user_version;"), CultureInfo.InvariantCulture);

    internal static void Execute(SqliteConnection connection, string sql, SqliteTransaction? tx = null)
    {
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.Transaction = tx;
        command.ExecuteNonQuery();
    }

    internal static object? ExecuteScalar(SqliteConnection connection, string sql)
    {
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        return command.ExecuteScalar();
    }
}
