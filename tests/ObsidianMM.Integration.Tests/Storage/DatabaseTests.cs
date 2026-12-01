using Microsoft.Data.Sqlite;
using ObsidianMM.Infrastructure.Database;

namespace ObsidianMM.Integration.Tests.Storage;

public sealed class DatabaseTests : StorageFixture
{
    private static readonly string[] ExpectedTables =
    [
        "Archives", "AutomationRules", "Backups", "CompatibilityEvidence", "Dependencies", "Deployments",
        "DetectionCandidates", "Diagnostics", "DownloadJobs", "FileOwners", "FoundArchives", "GameVerifications", "Games", "ImportJobs",
        "Installations", "LifecycleHistory", "ModFiles", "ModVersions", "Mods", "ProfileMods", "Profiles", "ProviderLinks",
        "RestorePointMods", "RestorePoints", "SaveSnapshots", "Settings", "TaskJobs", "TransactionSteps", "Transactions", "WatchedFolders",
    ];

    [Fact]
    public void Fresh_database_migrates_to_latest_with_every_blueprint_table()
    {
        var db = CreateDatabase();

        var backup = db.Migrate();

        Assert.Null(backup);
        Assert.Equal(Schema.LatestVersion, db.GetVersion());
        using var connection = db.Open();
        Assert.Equal(ExpectedTables, Tables(connection));
        Assert.Equal("wal", Scalar(connection, "PRAGMA journal_mode;"));
        Assert.Equal(1L, Scalar(connection, "PRAGMA foreign_keys;"));
    }

    [Fact]
    public void Migrate_is_idempotent()
    {
        var db = CreateDatabase();
        db.Migrate();

        Assert.Null(db.Migrate());
        Assert.Equal(Schema.LatestVersion, db.GetVersion());
    }

    [Fact]
    public void Foreign_keys_are_enforced()
    {
        var db = CreateDatabase();
        db.Migrate();
        using var connection = db.Open();

        var ex = Assert.Throws<SqliteException>(() =>
            Exec(connection, "INSERT INTO Mods (game_id, name, created_utc) VALUES (999, 'orphan', 'now');"));
        Assert.Contains("FOREIGN KEY", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Paths_are_unique_regardless_of_case()
    {
        var db = CreateDatabase();
        db.Migrate();
        using var connection = db.Open();
        Exec(connection, "INSERT INTO Games (adapter_id, display_name) VALUES ('fixture', 'Fixture');");
        Exec(connection, @"INSERT INTO Installations (game_id, root_path, store, created_utc) VALUES (1, 'C:\Games\Fixture', 'manual', 'now');");

        Assert.Throws<SqliteException>(() =>
            Exec(connection, @"INSERT INTO Installations (game_id, root_path, store, created_utc) VALUES (1, 'c:\games\FIXTURE', 'manual', 'now');"));
    }

    [Fact]
    public void Archive_identity_is_immutable()
    {
        var db = CreateDatabase();
        db.Migrate();
        using var connection = db.Open();
        Exec(connection, $"INSERT INTO Archives (sha256, size_bytes, stored_relative_path, original_file_name, imported_utc) VALUES ('{new string('a', 64)}', 10, 'archives/aa/x.zip', 'x.zip', 'now');");

        var ex = Assert.Throws<SqliteException>(() => Exec(connection, "UPDATE Archives SET size_bytes = 11;"));
        Assert.Contains("immutable", ex.Message, StringComparison.Ordinal);

        // Non-identity metadata may still change.
        Exec(connection, "UPDATE Archives SET original_file_name = 'renamed.zip';");
    }

    [Fact]
    public void Referenced_archives_cannot_be_deleted()
    {
        var db = CreateDatabase();
        db.Migrate();
        using var connection = db.Open();
        Exec(connection, "INSERT INTO Games (adapter_id, display_name) VALUES ('fixture', 'Fixture');");
        Exec(connection, $"INSERT INTO Archives (sha256, size_bytes, stored_relative_path, original_file_name, imported_utc) VALUES ('{new string('b', 64)}', 1, 'archives/bb/y.zip', 'y.zip', 'now');");
        Exec(connection, "INSERT INTO Mods (game_id, name, created_utc) VALUES (1, 'Mod', 'now');");
        Exec(connection, "INSERT INTO ModVersions (mod_id, archive_id, created_utc) VALUES (1, 1, 'now');");

        Assert.Throws<SqliteException>(() => Exec(connection, "DELETE FROM Archives WHERE id = 1;"));
    }

    [Fact]
    public void Newer_database_is_refused_and_left_unchanged()
    {
        var db = CreateDatabase();
        db.Migrate();
        using (var connection = db.Open())
        {
            Exec(connection, "PRAGMA user_version = 99;");
            Exec(connection, "PRAGMA wal_checkpoint(TRUNCATE);");
        }

        var before = File.ReadAllBytes(Paths.DatabasePath);

        var ex = Assert.Throws<DatabaseTooNewException>(db.Migrate);
        Assert.Equal(99, ex.FoundVersion);
        SqliteConnection.ClearAllPools();
        Assert.Equal(before, File.ReadAllBytes(Paths.DatabasePath));
    }

    [Fact]
    public void Failed_migration_rolls_back_and_keeps_a_backup()
    {
        // The current schema applied by an "older build".
        CreateDatabase().Migrate();
        var current = Schema.LatestVersion;

        // A "newer build" whose next migration creates a table and then fails halfway.
        var broken = Schema.Migrations.Append(new Migration(current + 1, "broken", """
            CREATE TABLE HalfDone (id INTEGER PRIMARY KEY);
            INSERT INTO NoSuchTable VALUES (1);
            """)).ToList();
        var db = CreateDatabase(broken);

        var ex = Assert.Throws<MigrationFailedException>(db.Migrate);

        Assert.Equal(current + 1, ex.Version);
        Assert.Equal(current, db.GetVersion());
        using var connection = db.Open();
        Assert.DoesNotContain("HalfDone", Tables(connection));

        var backups = Directory.GetFiles(Paths.DatabaseBackupsDirectory, $"obsidianmm-v{current}-*.db");
        Assert.Single(backups);
        using var backup = new SqliteConnection($"Data Source={backups[0]};Pooling=False");
        backup.Open();
        Assert.Equal((long)current, Scalar(backup, "PRAGMA user_version;"));
        Assert.Contains("TaskJobs", Tables(backup));
    }

    [Fact]
    public void Successful_upgrade_takes_a_backup_first()
    {
        CreateDatabase().Migrate();
        var next = Schema.LatestVersion + 1;
        var upgraded = Schema.Migrations.Append(new Migration(next, "add table", "CREATE TABLE Extra (id INTEGER PRIMARY KEY);")).ToList();

        var backup = CreateDatabase(upgraded).Migrate();

        Assert.NotNull(backup);
        Assert.True(File.Exists(backup));
        Assert.Equal(next, CreateDatabase(upgraded).GetVersion());
    }

    [Fact]
    public void Version_1_database_upgrades_to_the_latest_schema_and_keeps_its_data()
    {
        var v1 = CreateDatabase(Schema.Migrations.Take(1).ToList());
        v1.Migrate();
        using (var connection = v1.Open())
        {
            Exec(connection, "INSERT INTO Games (adapter_id, display_name) VALUES ('g', 'G');");
        }

        var backup = CreateDatabase().Migrate();

        Assert.NotNull(backup);
        using var upgraded = CreateDatabase().Open();
        Assert.Equal((long)Schema.LatestVersion, Scalar(upgraded, "PRAGMA user_version;"));
        Assert.Contains("LifecycleHistory", Tables(upgraded));
        Assert.Contains("GameVerifications", Tables(upgraded));
        Assert.Equal(1L, Scalar(upgraded, "SELECT COUNT(*) FROM Games;"));
    }

    [Fact]
    public void Uncommitted_work_is_lost_on_crash_not_half_applied()
    {
        var db = CreateDatabase();
        db.Migrate();

        // Simulate a crash: begin a transaction, write, and drop the connection without committing.
        using (var connection = db.Open())
        {
            var tx = connection.BeginTransaction();
            using var command = connection.CreateCommand();
            command.Transaction = tx;
            command.CommandText = "INSERT INTO Games (adapter_id, display_name) VALUES ('crash', 'Crash');";
            command.ExecuteNonQuery();
        }

        using var check = db.Open();
        Assert.Equal(0L, Scalar(check, "SELECT COUNT(*) FROM Games;"));
    }

    [Fact]
    public void Migrations_must_be_contiguous() =>
        Assert.Throws<ArgumentException>(() => CreateDatabase([new Migration(2, "gap", "SELECT 1;")]));

    private static List<string> Tables(SqliteConnection connection)
    {
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT name FROM sqlite_master WHERE type = 'table' AND name NOT LIKE 'sqlite_%' ORDER BY name COLLATE BINARY;";
        using var reader = command.ExecuteReader();
        var names = new List<string>();
        while (reader.Read())
        {
            names.Add(reader.GetString(0));
        }

        return names;
    }

    private static object? Scalar(SqliteConnection connection, string sql)
    {
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        return command.ExecuteScalar();
    }

    private static void Exec(SqliteConnection connection, string sql)
    {
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }
}
