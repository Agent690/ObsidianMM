using System.Globalization;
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
public sealed class ObsidianDatabase
{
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

    /// <summary>Null when <c>PRAGMA quick_check</c> passes; otherwise what is wrong. (S05 placeholder.)</summary>
    public string? IntegrityProblem() => null;

    /// <summary>The newest migration backup, or null. (S05 placeholder.)</summary>
    public string? LatestBackup() => null;

    /// <summary>Replaces the database with a backup, keeping the damaged file aside. (S05 placeholder.)</summary>
    public string RestoreFromBackup(string backupPath) => throw new NotSupportedException("Not implemented yet.");

    public SqliteConnection Open()
    {
        var connection = new SqliteConnection(_connectionString);
        connection.Open();
        Execute(connection, "PRAGMA busy_timeout = 5000;");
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
