using System.Buffers.Binary;
using System.Globalization;
using System.Security.Cryptography;
using Microsoft.Data.Sqlite;
using ObsidianMM.Infrastructure.Database;
using ObsidianMM.Infrastructure.Storage;

namespace ObsidianMM.Integration.Tests.Storage;

/// <summary>
/// S05 (RISK-004): a damaged database is found at startup before anything writes to it, can be replaced by its latest
/// migration backup, and writes are durable. Temporary fixture folders only.
/// </summary>
public sealed class DatabaseIntegrityTests : StorageFixture
{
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

    /// <summary>A migrated database with enough rows in Games to span several pages.</summary>
    private ObsidianDatabase Populated(int rows = 300)
    {
        var db = CreateDatabase();
        db.Migrate();
        using var connection = db.Open();
        for (var i = 0; i < rows; i++)
        {
            Exec(connection, string.Create(CultureInfo.InvariantCulture, $"INSERT INTO Games (adapter_id, display_name) VALUES ('g{i}', '{new string('x', 200)}');"));
        }

        return db;
    }

    private string FileHash() => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(Paths.DatabasePath)));

    /// <summary>Overwrites the Games table's root page, the way a bad sector or a torn write could.</summary>
    private void DamageGamesTable(ObsidianDatabase db)
    {
        long root;
        using (var connection = db.Open())
        {
            root = (long)Scalar(connection, "SELECT rootpage FROM sqlite_master WHERE name = 'Games';")!;
        }

        using var file = new FileStream(Paths.DatabasePath, FileMode.Open, FileAccess.ReadWrite);
        var header = new byte[100];
        file.ReadExactly(header);
        var pageSize = BinaryPrimitives.ReadUInt16BigEndian(header.AsSpan(16));
        file.Position = (root - 1) * (pageSize == 1 ? 65536 : pageSize);
        file.Write(Enumerable.Repeat((byte)0x5A, pageSize).ToArray());
    }

    private void DamageHeader()
    {
        using var file = new FileStream(Paths.DatabasePath, FileMode.Open, FileAccess.ReadWrite);
        file.Write(Enumerable.Repeat((byte)0x5A, 100).ToArray());
    }

    private StorageStartupReport Startup(ObsidianDatabase db) =>
        StorageBootstrapper.Initialize(Paths, db, new FileContentLibrary(Paths), new SqliteTaskQueue(db));

    [Fact]
    public void Connections_write_with_full_synchronous_mode_in_WAL()
    {
        var db = CreateDatabase();
        db.Migrate();

        using var connection = db.Open();

        Assert.Equal("wal", Scalar(connection, "PRAGMA journal_mode;"));
        Assert.Equal(2L, Scalar(connection, "PRAGMA synchronous;")); // 2 = FULL: each commit is flushed to disk
    }

    [Fact]
    public void Startup_refuses_a_database_with_a_damaged_table_and_writes_nothing_to_it()
    {
        var db = Populated();
        DamageGamesTable(db);
        var before = FileHash();

        var ex = Assert.Throws<DatabaseDamagedException>(() => Startup(db));

        Assert.Equal(before, FileHash());
        Assert.NotEmpty(ex.Detail);
    }

    [Fact]
    public void Startup_refuses_a_file_that_is_not_a_database_and_leaves_it_as_it_is()
    {
        Populated();
        DamageHeader();
        var before = FileHash();

        Assert.Throws<DatabaseDamagedException>(() => Startup(CreateDatabase()));

        Assert.Equal(before, FileHash());
    }

    [Fact]
    public void A_damaged_database_can_be_replaced_by_its_latest_migration_backup_and_is_kept_aside()
    {
        var v1 = CreateDatabase(Schema.Migrations.Take(1).ToList());
        v1.Migrate();
        using (var connection = v1.Open())
        {
            Exec(connection, "INSERT INTO Games (adapter_id, display_name) VALUES ('before', 'Before the upgrade');");
        }

        var db = CreateDatabase();
        Assert.NotNull(db.Migrate()); // the upgrade takes a backup
        Populated(); // later changes, then damage
        DamageHeader();
        var damaged = FileHash();
        var ex = Assert.Throws<DatabaseDamagedException>(() => Startup(db));

        var kept = db.RestoreFromBackup(ex.LatestBackup!);

        Assert.True(File.Exists(kept));
        Assert.Equal(damaged, Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(kept)))); // the damaged file is kept, unchanged
        Assert.Null(db.IntegrityProblem());
        Startup(db); // migrates the restored backup again
        using var check = db.Open();
        Assert.Equal(1L, Scalar(check, "SELECT COUNT(*) FROM Games;"));
        Assert.Equal((long)Schema.LatestVersion, Scalar(check, "PRAGMA user_version;"));
    }

    [Fact]
    public void Only_the_newest_migration_backups_are_kept_and_other_files_are_left_alone()
    {
        Directory.CreateDirectory(Paths.DatabaseBackupsDirectory);
        for (var day = 1; day <= 7; day++)
        {
            File.WriteAllText(Path.Combine(Paths.DatabaseBackupsDirectory,
                string.Create(CultureInfo.InvariantCulture, $"obsidianmm-v1-2020010{day}T000000Z-{Guid.NewGuid():N}.db")), "old backup");
        }

        File.WriteAllText(Path.Combine(Paths.DatabaseBackupsDirectory, "notes.txt"), "not a backup");
        CreateDatabase(Schema.Migrations.Take(1).ToList()).Migrate();

        var backup = CreateDatabase().Migrate();

        var backups = Directory.GetFiles(Paths.DatabaseBackupsDirectory, "obsidianmm-v*.db").Select(Path.GetFileName).ToList();
        Assert.Equal(ObsidianDatabase.KeepMigrationBackups, backups.Count);
        Assert.Contains(Path.GetFileName(backup), backups);
        Assert.DoesNotContain(backups, b => b!.Contains("20200101", StringComparison.Ordinal) || b.Contains("20200102", StringComparison.Ordinal) || b.Contains("20200103", StringComparison.Ordinal));
        Assert.True(File.Exists(Path.Combine(Paths.DatabaseBackupsDirectory, "notes.txt")));
    }
}
