using System.Globalization;
using Microsoft.Data.Sqlite;
using ObsidianMM.Core.Diagnostics;
using ObsidianMM.Infrastructure.Database;

namespace ObsidianMM.Infrastructure.Diagnostics;

/// <summary>Save snapshot records (SaveSnapshots) and the "back up saves before launch" setting.</summary>
public sealed class SqliteSaveSnapshotStore(ObsidianDatabase database, TimeProvider? time = null) : ISaveSnapshotStore
{
    private const string BackupBeforeLaunchKey = "saves.backup_before_launch";
    private readonly TimeProvider _time = time ?? TimeProvider.System;

    public SaveSnapshot Add(long installationId, DateTimeOffset createdUtc, string label, SnapshotKind kind, int fileCount, long totalBytes, string folderName)
    {
        using var connection = database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO SaveSnapshots (installation_id, created_utc, label, kind, file_count, total_bytes, folder_name)
            VALUES ($i, $c, $l, $k, $f, $b, $d) RETURNING id;
            """;
        command.Parameters.AddWithValue("$i", installationId);
        command.Parameters.AddWithValue("$c", createdUtc.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture));
        command.Parameters.AddWithValue("$l", label);
        command.Parameters.AddWithValue("$k", Kind(kind));
        command.Parameters.AddWithValue("$f", fileCount);
        command.Parameters.AddWithValue("$b", totalBytes);
        command.Parameters.AddWithValue("$d", folderName);
        var id = (long)command.ExecuteScalar()!;
        return new SaveSnapshot(id, installationId, createdUtc, label, kind, false, fileCount, totalBytes, folderName);
    }

    public IReadOnlyList<SaveSnapshot> List(long installationId)
    {
        using var connection = database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = $"{Select} WHERE installation_id = $i ORDER BY created_utc DESC, id DESC;";
        command.Parameters.AddWithValue("$i", installationId);
        return Read(command);
    }

    public SaveSnapshot? Get(long snapshotId)
    {
        using var connection = database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = $"{Select} WHERE id = $id;";
        command.Parameters.AddWithValue("$id", snapshotId);
        return Read(command).FirstOrDefault();
    }

    public void SetPinned(long snapshotId, bool pinned) =>
        Execute("UPDATE SaveSnapshots SET pinned = $p WHERE id = $id;", ("$p", pinned ? 1 : 0), ("$id", snapshotId));

    public void Delete(long snapshotId) => Execute("DELETE FROM SaveSnapshots WHERE id = $id;", ("$id", snapshotId));

    public bool BackupBeforeLaunch
    {
        get
        {
            using var connection = database.Open();
            using var command = connection.CreateCommand();
            command.CommandText = "SELECT value FROM Settings WHERE key = $k;";
            command.Parameters.AddWithValue("$k", BackupBeforeLaunchKey);
            return command.ExecuteScalar() as string == "1";
        }

        set => Execute("""
            INSERT INTO Settings (key, value, updated_utc) VALUES ($k, $v, $now)
            ON CONFLICT (key) DO UPDATE SET value = excluded.value, updated_utc = excluded.updated_utc;
            """, ("$k", BackupBeforeLaunchKey), ("$v", value ? "1" : "0"), ("$now", _time.GetUtcNow().ToString("O", CultureInfo.InvariantCulture)));
    }

    private const string Select = "SELECT id, installation_id, created_utc, label, kind, pinned, file_count, total_bytes, folder_name FROM SaveSnapshots";

    private static List<SaveSnapshot> Read(SqliteCommand command)
    {
        using var reader = command.ExecuteReader();
        var list = new List<SaveSnapshot>();
        while (reader.Read())
        {
            list.Add(new SaveSnapshot(
                reader.GetInt64(0),
                reader.GetInt64(1),
                DateTimeOffset.Parse(reader.GetString(2), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind),
                reader.GetString(3),
                reader.GetString(4) switch
                {
                    "before_restore" => SnapshotKind.BeforeRestore,
                    "before_launch" => SnapshotKind.BeforeLaunch,
                    _ => SnapshotKind.Manual,
                },
                reader.GetInt64(5) == 1,
                reader.GetInt32(6),
                reader.GetInt64(7),
                reader.GetString(8)));
        }

        return list;
    }

    private static string Kind(SnapshotKind kind) => kind switch
    {
        SnapshotKind.BeforeRestore => "before_restore",
        SnapshotKind.BeforeLaunch => "before_launch",
        _ => "manual",
    };

    private void Execute(string sql, params (string Name, object Value)[] parameters)
    {
        using var connection = database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        foreach (var (name, value) in parameters)
        {
            command.Parameters.AddWithValue(name, value);
        }

        command.ExecuteNonQuery();
    }
}
