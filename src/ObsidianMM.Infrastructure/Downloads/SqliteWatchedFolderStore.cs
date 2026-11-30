using System.Globalization;
using ObsidianMM.Core.Downloads;
using ObsidianMM.Infrastructure.Database;

namespace ObsidianMM.Infrastructure.Downloads;

/// <summary>Watched download folders and the archives found in them (WatchedFolders, FoundArchives tables).</summary>
public sealed class SqliteWatchedFolderStore(ObsidianDatabase database, TimeProvider? time = null) : IWatchedFolderStore
{
    public const int MaxFolders = 8;

    private readonly TimeProvider _time = time ?? TimeProvider.System;

    public IReadOnlyList<WatchedFolder> ListFolders()
    {
        using var connection = database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT id, path FROM WatchedFolders ORDER BY id;";
        using var reader = command.ExecuteReader();
        var list = new List<WatchedFolder>();
        while (reader.Read())
        {
            list.Add(new WatchedFolder(reader.GetInt64(0), reader.GetString(1)));
        }

        return list;
    }

    public WatchedFolder AddFolder(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        var full = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
        var existing = ListFolders();
        if (existing.FirstOrDefault(f => string.Equals(f.Path, full, StringComparison.OrdinalIgnoreCase)) is { } same)
        {
            return same;
        }

        if (existing.Count >= MaxFolders)
        {
            throw new InvalidOperationException($"You can watch at most {MaxFolders} folders.");
        }

        using var connection = database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "INSERT INTO WatchedFolders (path, added_utc) VALUES ($p, $now) RETURNING id;";
        command.Parameters.AddWithValue("$p", full);
        command.Parameters.AddWithValue("$now", Format(_time.GetUtcNow()));
        return new WatchedFolder(Convert.ToInt64(command.ExecuteScalar(), CultureInfo.InvariantCulture), full);
    }

    public void RemoveFolder(long id)
    {
        using var connection = database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM WatchedFolders WHERE id = $id;";
        command.Parameters.AddWithValue("$id", id);
        command.ExecuteNonQuery();
    }

    public (FoundArchive Archive, bool IsNew) RecordFound(string folderPath, string fileName, long sizeBytes, string archiveSha256)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(folderPath);
        ArgumentException.ThrowIfNullOrWhiteSpace(fileName);
        ArgumentException.ThrowIfNullOrWhiteSpace(archiveSha256);
        using var connection = database.Open();
        using var tx = connection.BeginTransaction();
        using (var find = connection.CreateCommand())
        {
            find.Transaction = tx;
            find.CommandText = "SELECT id, folder_path, file_name, size_bytes, archive_sha256, found_utc FROM FoundArchives WHERE archive_sha256 = $s;";
            find.Parameters.AddWithValue("$s", archiveSha256);
            using var reader = find.ExecuteReader();
            if (reader.Read())
            {
                return (Read(reader), false);
            }
        }

        var now = _time.GetUtcNow();
        using var insert = connection.CreateCommand();
        insert.Transaction = tx;
        insert.CommandText = """
            INSERT INTO FoundArchives (folder_path, file_name, size_bytes, archive_sha256, found_utc)
            VALUES ($d, $f, $z, $s, $now) RETURNING id;
            """;
        insert.Parameters.AddWithValue("$d", folderPath);
        insert.Parameters.AddWithValue("$f", fileName);
        insert.Parameters.AddWithValue("$z", sizeBytes);
        insert.Parameters.AddWithValue("$s", archiveSha256);
        insert.Parameters.AddWithValue("$now", Format(now));
        var id = Convert.ToInt64(insert.ExecuteScalar(), CultureInfo.InvariantCulture);
        tx.Commit();
        return (new FoundArchive(id, folderPath, fileName, sizeBytes, archiveSha256, now), true);
    }

    public IReadOnlyList<FoundArchive> ListFound(int max)
    {
        using var connection = database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT id, folder_path, file_name, size_bytes, archive_sha256, found_utc FROM FoundArchives
             WHERE dismissed_utc IS NULL ORDER BY id DESC LIMIT $max;
            """;
        command.Parameters.AddWithValue("$max", Math.Clamp(max, 1, 500));
        using var reader = command.ExecuteReader();
        var list = new List<FoundArchive>();
        while (reader.Read())
        {
            list.Add(Read(reader));
        }

        return list;
    }

    public void Dismiss(long id)
    {
        using var connection = database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "UPDATE FoundArchives SET dismissed_utc = $now WHERE id = $id;";
        command.Parameters.AddWithValue("$id", id);
        command.Parameters.AddWithValue("$now", Format(_time.GetUtcNow()));
        command.ExecuteNonQuery();
    }

    private static FoundArchive Read(Microsoft.Data.Sqlite.SqliteDataReader reader) => new(
        reader.GetInt64(0), reader.GetString(1), reader.GetString(2), reader.GetInt64(3), reader.GetString(4),
        DateTimeOffset.Parse(reader.GetString(5), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind));

    private static string Format(DateTimeOffset value) => value.ToString("O", CultureInfo.InvariantCulture);
}
