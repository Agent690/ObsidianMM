using System.Globalization;
using Microsoft.Data.Sqlite;
using ObsidianMM.Core.Downloads;
using ObsidianMM.Infrastructure.Database;

namespace ObsidianMM.Infrastructure.Downloads;

/// <summary>Download queue history (DownloadJobs table). Only redacted sources and short errors are stored.</summary>
public sealed class SqliteDownloadJobStore(ObsidianDatabase database, TimeProvider? time = null) : IDownloadJobStore
{
    private const int MaxErrorLength = 400;
    private const string Columns = "id, provider, url_redacted, file_name, state, bytes_total, bytes_done, archive_sha256, error, updated_utc, target_key, attempts";

    private readonly TimeProvider _time = time ?? TimeProvider.System;

    public DownloadJob Create(string provider, string redactedSource, string fileName, long? bytesTotal, string? targetKey = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(provider);
        ArgumentException.ThrowIfNullOrWhiteSpace(redactedSource);
        ArgumentNullException.ThrowIfNull(fileName);
        var now = _time.GetUtcNow();
        using var connection = database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO DownloadJobs (provider, url_redacted, file_name, state, bytes_total, bytes_done, created_utc, updated_utc, target_key)
            VALUES ($p, $u, $f, 'pending', $t, 0, $now, $now, $k) RETURNING id;
            """;
        command.Parameters.AddWithValue("$p", provider);
        command.Parameters.AddWithValue("$u", redactedSource);
        command.Parameters.AddWithValue("$f", fileName);
        command.Parameters.AddWithValue("$t", (object?)bytesTotal ?? DBNull.Value);
        command.Parameters.AddWithValue("$k", (object?)targetKey ?? DBNull.Value);
        command.Parameters.AddWithValue("$now", Format(now));
        var id = Convert.ToInt64(command.ExecuteScalar(), CultureInfo.InvariantCulture);
        return new DownloadJob(id, provider, redactedSource, fileName, DownloadState.Pending, bytesTotal, 0, null, null, now) { TargetKey = targetKey };
    }

    public void Update(long id, DownloadState state, long bytesDone, string? archiveSha256 = null, string? error = null, int? attempts = null, string? fileName = null, long? bytesTotal = null, string? versionLabel = null)
    {
        using var connection = database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE DownloadJobs
               SET state = $s, bytes_done = $d, archive_sha256 = COALESCE($a, archive_sha256), error = $e,
                   attempts = COALESCE($n, attempts), file_name = COALESCE($f, file_name), bytes_total = COALESCE($t, bytes_total),
                   version_label = COALESCE($v, version_label),
                   updated_utc = $now
             WHERE id = $id;
            """;
        command.Parameters.AddWithValue("$id", id);
        command.Parameters.AddWithValue("$s", Name(state));
        command.Parameters.AddWithValue("$d", bytesDone);
        command.Parameters.AddWithValue("$a", (object?)archiveSha256 ?? DBNull.Value);
        command.Parameters.AddWithValue("$e", error is null ? DBNull.Value : error.Length > MaxErrorLength ? error[..MaxErrorLength] : error);
        command.Parameters.AddWithValue("$n", (object?)attempts ?? DBNull.Value);
        command.Parameters.AddWithValue("$f", (object?)fileName ?? DBNull.Value);
        command.Parameters.AddWithValue("$t", (object?)bytesTotal ?? DBNull.Value);
        command.Parameters.AddWithValue("$v", (object?)versionLabel ?? DBNull.Value);
        command.Parameters.AddWithValue("$now", Format(_time.GetUtcNow()));
        command.ExecuteNonQuery();
    }

    public DownloadJob? Get(long id) => Query($"SELECT {Columns} FROM DownloadJobs WHERE id = $id;", ("$id", id)).FirstOrDefault();

    public IReadOnlyList<DownloadJob> ListRecent(int max) =>
        Query($"SELECT {Columns} FROM DownloadJobs ORDER BY id DESC LIMIT $max;", ("$max", Math.Clamp(max, 1, 500)));

    public DownloadJob? FindActive(string targetKey) => Query(
        $"SELECT {Columns} FROM DownloadJobs WHERE target_key = $k AND state IN ('pending','running','waiting') ORDER BY id DESC LIMIT 1;",
        ("$k", targetKey)).FirstOrDefault();

    public DownloadJob? FindCompleted(string targetKey) => Query(
        $"SELECT {Columns} FROM DownloadJobs WHERE target_key = $k AND state = 'completed' AND archive_sha256 IS NOT NULL ORDER BY id DESC LIMIT 1;",
        ("$k", targetKey)).FirstOrDefault();

    public int ReconcileAfterRestart()
    {
        using var connection = database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE DownloadJobs SET state = 'waiting',
                   error = 'Stopped when ObsidianMM closed. Click "Mod Manager Download" again to continue; the part already downloaded is kept.',
                   updated_utc = $now
             WHERE state IN ('pending','running');
            """;
        command.Parameters.AddWithValue("$now", Format(_time.GetUtcNow()));
        return command.ExecuteNonQuery();
    }

    private List<DownloadJob> Query(string sql, params (string Name, object Value)[] parameters)
    {
        using var connection = database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        foreach (var (name, value) in parameters)
        {
            command.Parameters.AddWithValue(name, value);
        }

        using var reader = command.ExecuteReader();
        var list = new List<DownloadJob>();
        while (reader.Read())
        {
            list.Add(Read(reader));
        }

        return list;
    }

    private static DownloadJob Read(SqliteDataReader reader) => new(
        reader.GetInt64(0),
        reader.GetString(1),
        reader.GetString(2),
        reader.GetString(3),
        Parse(reader.GetString(4)),
        reader.IsDBNull(5) ? null : reader.GetInt64(5),
        reader.GetInt64(6),
        reader.IsDBNull(7) ? null : reader.GetString(7),
        reader.IsDBNull(8) ? null : reader.GetString(8),
        DateTimeOffset.Parse(reader.GetString(9), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind))
    {
        TargetKey = reader.IsDBNull(10) ? null : reader.GetString(10),
        Attempts = reader.GetInt32(11),
    };

    private static string Format(DateTimeOffset value) => value.ToString("O", CultureInfo.InvariantCulture);

    private static string Name(DownloadState state) => state switch
    {
        DownloadState.Pending => "pending",
        DownloadState.Running => "running",
        DownloadState.Waiting => "waiting",
        DownloadState.Failed => "failed",
        DownloadState.Cancelled => "cancelled",
        DownloadState.RecoveryBlocked => "recovery_blocked",
        _ => "completed",
    };

    private static DownloadState Parse(string state) => state switch
    {
        "pending" => DownloadState.Pending,
        "running" => DownloadState.Running,
        "waiting" => DownloadState.Waiting,
        "failed" => DownloadState.Failed,
        "cancelled" => DownloadState.Cancelled,
        "recovery_blocked" => DownloadState.RecoveryBlocked,
        _ => DownloadState.Completed,
    };
}
