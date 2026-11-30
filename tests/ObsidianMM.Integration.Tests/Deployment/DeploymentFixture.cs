using System.Security.Cryptography;
using Microsoft.Data.Sqlite;
using ObsidianMM.Core.Deployment;
using ObsidianMM.Deployment;
using ObsidianMM.Infrastructure.Database;
using ObsidianMM.Infrastructure.Deployment;
using ObsidianMM.Integration.Tests.Storage;

namespace ObsidianMM.Integration.Tests.Deployment;

/// <summary>
/// A fake game folder plus database rows for one installation and a few mod files.
/// Nothing here is a real game; every test gets its own temporary copy.
/// </summary>
public abstract class DeploymentFixture : StorageFixture
{
    public const string DeployRoot = @"b1\Content\Paks\~mods";

    protected DeploymentFixture()
    {
        GameRoot = Path.Combine(Root, "Game");
        Directory.CreateDirectory(Path.Combine(GameRoot, "b1", "Content", "Paks", "~mods"));
        Directory.CreateDirectory(Path.Combine(GameRoot, "b1", "Binaries", "Win64"));
        File.WriteAllText(Path.Combine(GameRoot, "b1", "Binaries", "Win64", "b1-Win64-Shipping.exe"), "original game exe");
        File.WriteAllText(Path.Combine(GameRoot, "b1", "Content", "Paks", "pakchunk0-Windows.pak"), "original game data");
        File.WriteAllText(Path.Combine(GameRoot, "b1", "Content", "Paks", "~mods", "UserOwn_P.pak"), "installed by hand, not by ObsidianMM");

        Database = CreateDatabase();
        Database.Migrate();
        Store = new SqliteDeploymentStore(Database);
        Journal = new DeploymentJournal(Paths.JournalDirectory);
        Installation = new InstallationTarget(SeedInstallation(), GameRoot);
        Probe = new FakeProbe();
    }

    protected string GameRoot { get; }

    protected ObsidianDatabase Database { get; }

    protected SqliteDeploymentStore Store { get; }

    protected DeploymentJournal Journal { get; }

    protected InstallationTarget Installation { get; }

    protected FakeProbe Probe { get; }

    protected string LocksDirectory => Path.Combine(Paths.StateRoot, "locks");

    protected DeploymentCoordinator Coordinator(IFaultInjector? faults = null) =>
        new(Store, Journal, Paths.BackupsDirectory, LocksDirectory, Probe, faults);

    /// <summary>Creates a staged source file and a ModFiles row; returns the deployment file.</summary>
    protected DeploymentFile Staged(string relativeTarget, string content)
    {
        var dir = Path.Combine(Paths.StagingDirectory, "fixture");
        Directory.CreateDirectory(dir);
        var source = Path.Combine(dir, Guid.NewGuid().ToString("N") + ".src");
        File.WriteAllText(source, content);
        var sha = Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(source)));
        return new DeploymentFile(relativeTarget, source, sha, new FileInfo(source).Length, SeedModFile(relativeTarget, sha));
    }

    protected string Full(string relative) => Path.Combine(GameRoot, relative.Replace('\\', Path.DirectorySeparatorChar));

    /// <summary>Every file under the game root with its hash, including any leftovers such as temp files.</summary>
    protected Dictionary<string, string> Snapshot() =>
        Directory.EnumerateFiles(GameRoot, "*", SearchOption.AllDirectories).ToDictionary(
            f => Path.GetRelativePath(GameRoot, f),
            f => Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(f))),
            StringComparer.OrdinalIgnoreCase);

    protected int OwnerRows()
    {
        using var connection = Database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM FileOwners;";
        return Convert.ToInt32(command.ExecuteScalar(), System.Globalization.CultureInfo.InvariantCulture);
    }

    protected static void AssertSameFolder(Dictionary<string, string> expected, Dictionary<string, string> actual)
    {
        Assert.Equal(expected.Keys.Order(StringComparer.OrdinalIgnoreCase), actual.Keys.Order(StringComparer.OrdinalIgnoreCase));
        foreach (var (path, hash) in expected)
        {
            Assert.True(actual[path] == hash, $"{path} differs");
        }
    }

    private long SeedInstallation()
    {
        using var connection = Database.Open();
        Exec(connection, "INSERT INTO Games (adapter_id, display_name) VALUES ('fixture-game', 'Fixture Game');");
        using var command = connection.CreateCommand();
        command.CommandText = "INSERT INTO Installations (game_id, root_path, store, created_utc) VALUES (1, $r, 'manual', 'now') RETURNING id;";
        command.Parameters.AddWithValue("$r", GameRoot);
        var id = Convert.ToInt64(command.ExecuteScalar(), System.Globalization.CultureInfo.InvariantCulture);
        Exec(connection, $"INSERT INTO Archives (sha256, size_bytes, stored_relative_path, original_file_name, imported_utc) VALUES ('{new string('a', 64)}', 1, 'archives/aa/fixture.zip', 'fixture.zip', 'now');");
        Exec(connection, "INSERT INTO Mods (game_id, name, created_utc) VALUES (1, 'Fixture mod', 'now');");
        Exec(connection, "INSERT INTO ModVersions (mod_id, archive_id, created_utc) VALUES (1, 1, 'now');");
        return id;
    }

    private long SeedModFile(string relative, string sha)
    {
        using var connection = Database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO ModFiles (mod_version_id, relative_path, size_bytes, sha256)
            VALUES (1, $p, 0, $s)
            RETURNING id;
            """;
        // Unique per call so the same target can be provided by several "mods" in sharing tests.
        command.Parameters.AddWithValue("$p", relative + "#" + Guid.NewGuid().ToString("N"));
        command.Parameters.AddWithValue("$s", sha);
        return Convert.ToInt64(command.ExecuteScalar(), System.Globalization.CultureInfo.InvariantCulture);
    }

    private static void Exec(SqliteConnection connection, string sql)
    {
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }

    protected sealed class FakeProbe : IGameRunningProbe
    {
        public bool Running { get; set; }

        public bool IsRunning(string gameRoot) => Running;
    }

    /// <summary>Throws a real (non-simulated) exception at a point, to test in-process rollback.</summary>
    protected sealed class FailAt(FaultPoint point, int seq, Exception error) : IFaultInjector
    {
        public void Hit(FaultPoint p, int s)
        {
            if (p == point && s == seq)
            {
                throw error;
            }
        }
    }

    /// <summary>Cancels a token when a point is reached, to test cancellation mid-deployment.</summary>
    protected sealed class CancelAt(FaultPoint point, int seq, CancellationTokenSource cts) : IFaultInjector
    {
        public void Hit(FaultPoint p, int s)
        {
            if (p == point && s == seq)
            {
                cts.Cancel();
            }
        }
    }
}
