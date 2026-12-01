using System.Globalization;
using ObsidianMM.Core.Storage;
using ObsidianMM.Infrastructure.Database;

namespace ObsidianMM.Infrastructure.Storage;

/// <summary>
/// Library archives with no remaining use: not part of any registered mod version (installed, disabled or pending), not in
/// an import that is still running, and not a found download waiting in a watched folder list. Download history and
/// provider links do not keep an archive; their reference is cleared when it is forgotten.
/// </summary>
public sealed class SqliteArchiveUsage(ObsidianDatabase database) : IArchiveUsage
{
    private const string UnusedCondition = """
        NOT EXISTS (SELECT 1 FROM ModVersions v WHERE v.archive_id = a.id)
        AND NOT EXISTS (SELECT 1 FROM ImportJobs j WHERE j.archive_id = a.id AND j.state NOT IN ('failed','completed'))
        AND NOT EXISTS (SELECT 1 FROM FoundArchives f WHERE f.archive_sha256 = a.sha256 AND f.dismissed_utc IS NULL)
        AND NOT EXISTS (SELECT 1 FROM DownloadJobs d WHERE (d.archive_id = a.id OR d.archive_sha256 = a.sha256) AND d.state IN ('pending','running','waiting'))
        """;

    public IReadOnlyList<UnusedArchive> ListUnused()
    {
        using var connection = database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = $"""
            SELECT a.id, a.sha256, a.original_file_name, a.size_bytes, a.stored_relative_path, a.imported_utc
              FROM Archives a WHERE {UnusedCondition} ORDER BY a.size_bytes DESC, a.id;
            """;
        using var reader = command.ExecuteReader();
        var list = new List<UnusedArchive>();
        while (reader.Read())
        {
            list.Add(new UnusedArchive(reader.GetInt64(0), reader.GetString(1), reader.GetString(2), reader.GetInt64(3), reader.GetString(4),
                DateTimeOffset.TryParse(reader.GetString(5), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var imported) ? imported : DateTimeOffset.MinValue));
        }

        return list;
    }

    public string? ForgetIfUnused(long archiveId)
    {
        using var connection = database.Open();
        using var tx = connection.BeginTransaction();
        string? path;
        using (var check = connection.CreateCommand())
        {
            check.Transaction = tx;
            check.CommandText = $"SELECT a.stored_relative_path FROM Archives a WHERE a.id = $id AND {UnusedCondition};";
            check.Parameters.AddWithValue("$id", archiveId);
            path = check.ExecuteScalar() as string;
        }

        if (path is null)
        {
            return null;
        }

        foreach (var sql in new[]
        {
            "UPDATE DownloadJobs SET archive_id = NULL WHERE archive_id = $id;",
            "UPDATE ProviderLinks SET archive_id = NULL WHERE archive_id = $id;",
            "UPDATE ImportJobs SET archive_id = NULL WHERE archive_id = $id;",
            "DELETE FROM Archives WHERE id = $id;",
        })
        {
            using var command = connection.CreateCommand();
            command.Transaction = tx;
            command.CommandText = sql;
            command.Parameters.AddWithValue("$id", archiveId);
            command.ExecuteNonQuery();
        }

        tx.Commit();
        return path;
    }
}
