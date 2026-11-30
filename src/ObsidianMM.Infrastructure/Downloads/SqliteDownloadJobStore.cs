using System.Globalization;
using ObsidianMM.Core.Downloads;
using ObsidianMM.Infrastructure.Database;

namespace ObsidianMM.Infrastructure.Downloads;

/// <summary>Download history (DownloadJobs table). Only redacted sources and short errors are stored.</summary>
public sealed class SqliteDownloadJobStore(ObsidianDatabase database, TimeProvider? time = null) : IDownloadJobStore
{
    private const int MaxErrorLength = 400;

    private readonly TimeProvider _time = time ?? TimeProvider.System;

    public DownloadJob Create(string provider, string redactedSource, string fileName, long? bytesTotal)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(provider);
        ArgumentException.ThrowIfNullOrWhiteSpace(redactedSource);
        ArgumentNullException.ThrowIfNull(fileName);
        var now = _time.GetUtcNow();
        using var connection = database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO DownloadJobs (provider, url_redacted, file_name, state, bytes_total, bytes_done, created_utc, updated_utc)
            VALUES ($p, $u, $f, 'pending', $t, 0, $now, $now) RETURNING id;
            """;
        command.Parameters.AddWithValue("$p", provider);
        command.Parameters.AddWithValue("$u", redactedSource);
        command.Parameters.AddWithValue("$f", fileName);
        command.Parameters.AddWithValue("$t", (object?)bytesTotal ?? DBNull.Value);
        command.Parameters.AddWithValue("$now", Format(now));
        var id = Convert.ToInt64(command.ExecuteScalar(), CultureInfo.InvariantCulture);
        return new DownloadJob(id, provider, redactedSource, fileName, DownloadState.Pending, bytesTotal, 0, null, null, now);
    }

    public void Update(long id, DownloadState state, long bytesDone, string? archiveSha256 = null, string? error = null)
    {
        using var connection = database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE DownloadJobs
               SET state = $s, bytes_done = $d, archive_sha256 = COALESCE($a, archive_sha256), error = $e, updated_utc = $now
             WHERE id = $id;
            """;
        command.Parameters.AddWithValue("$id", id);
        command.Parameters.AddWithValue("$s", Name(state));
        command.Parameters.AddWithValue("$d", bytesDone);
        command.Parameters.AddWithValue("$a", (object?)archiveSha256 ?? DBNull.Value);
        command.Parameters.AddWithValue("$e", error is null ? DBNull.Value : error.Length > MaxErrorLength ? error[..MaxErrorLength] : error);
        command.Parameters.AddWithValue("$now", Format(_time.GetUtcNow()));
        command.ExecuteNonQuery();
    }

    public IReadOnlyList<DownloadJob> ListRecent(int max)
    {
        using var connection = database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT id, provider, url_redacted, file_name, state, bytes_total, bytes_done, archive_sha256, error, updated_utc
              FROM DownloadJobs ORDER BY id DESC LIMIT $max;
            """;
        command.Parameters.AddWithValue("$max", Math.Clamp(max, 1, 500));
        using var reader = command.ExecuteReader();
        var list = new List<DownloadJob>();
        while (reader.Read())
        {
            list.Add(new DownloadJob(
                reader.GetInt64(0),
                reader.GetString(1),
                reader.GetString(2),
                reader.GetString(3),
                Parse(reader.GetString(4)),
                reader.IsDBNull(5) ? null : reader.GetInt64(5),
                reader.GetInt64(6),
                reader.IsDBNull(7) ? null : reader.GetString(7),
                reader.IsDBNull(8) ? null : reader.GetString(8),
                DateTimeOffset.Parse(reader.GetString(9), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind)));
        }

        return list;
    }

    public int PauseInterrupted()
    {
        using var connection = database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "UPDATE DownloadJobs SET state = 'paused', error = 'Interrupted when ObsidianMM closed.', updated_utc = $now WHERE state IN ('pending','running');";
        command.Parameters.AddWithValue("$now", Format(_time.GetUtcNow()));
        return command.ExecuteNonQuery();
    }

    private static string Format(DateTimeOffset value) => value.ToString("O", CultureInfo.InvariantCulture);

    private static string Name(DownloadState state) => state switch
    {
        DownloadState.Pending => "pending",
        DownloadState.Running => "running",
        DownloadState.Paused => "paused",
        DownloadState.Failed => "failed",
        DownloadState.Cancelled => "cancelled",
        _ => "completed",
    };

    private static DownloadState Parse(string state) => state switch
    {
        "pending" => DownloadState.Pending,
        "running" => DownloadState.Running,
        "paused" => DownloadState.Paused,
        "failed" => DownloadState.Failed,
        "cancelled" => DownloadState.Cancelled,
        _ => DownloadState.Completed,
    };
}
