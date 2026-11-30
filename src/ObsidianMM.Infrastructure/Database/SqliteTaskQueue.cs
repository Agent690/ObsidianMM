using System.Globalization;
using Microsoft.Data.Sqlite;
using ObsidianMM.Core.Tasks;

namespace ObsidianMM.Infrastructure.Database;

/// <summary>Persistent task queue on the TaskJobs table. All state changes are single SQL statements, so they are atomic.</summary>
public sealed class SqliteTaskQueue : ITaskQueue
{
    public const int MaxPayloadChars = 65536;
    public const int MaxErrorChars = 2000;

    private readonly ObsidianDatabase _database;
    private readonly TimeProvider _time;

    public SqliteTaskQueue(ObsidianDatabase database, TimeProvider? time = null)
    {
        ArgumentNullException.ThrowIfNull(database);
        _database = database;
        _time = time ?? TimeProvider.System;
    }

    public EnqueueResult Enqueue(string kind, string idempotencyKey, string payload, bool mutatesGameFiles, int maxAttempts = 3)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(kind);
        ArgumentException.ThrowIfNullOrWhiteSpace(idempotencyKey);
        ArgumentNullException.ThrowIfNull(payload);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(payload.Length, MaxPayloadChars, nameof(payload));
        ArgumentOutOfRangeException.ThrowIfLessThan(maxAttempts, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(maxAttempts, 20);

        using var connection = _database.Open();
        using var insert = connection.CreateCommand();
        insert.CommandText = """
            INSERT INTO TaskJobs (kind, idempotency_key, payload, state, attempts, max_attempts, mutates_game_files, created_utc, updated_utc)
            VALUES ($kind, $key, $payload, 'pending', 0, $max, $mutates, $now, $now)
            ON CONFLICT (idempotency_key) DO NOTHING;
            """;
        insert.Parameters.AddWithValue("$kind", kind);
        insert.Parameters.AddWithValue("$key", idempotencyKey);
        insert.Parameters.AddWithValue("$payload", payload);
        insert.Parameters.AddWithValue("$max", maxAttempts);
        insert.Parameters.AddWithValue("$mutates", mutatesGameFiles ? 1 : 0);
        insert.Parameters.AddWithValue("$now", Now());
        var created = insert.ExecuteNonQuery() == 1;

        using var select = connection.CreateCommand();
        select.CommandText = "SELECT id FROM TaskJobs WHERE idempotency_key = $key;";
        select.Parameters.AddWithValue("$key", idempotencyKey);
        var id = Convert.ToInt64(select.ExecuteScalar(), CultureInfo.InvariantCulture);

        return new EnqueueResult(id, created);
    }

    public TaskJob? TryClaimNext()
    {
        using var connection = _database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE TaskJobs
               SET state = 'running', attempts = attempts + 1, updated_utc = $now
             WHERE id = (SELECT id FROM TaskJobs WHERE state = 'pending' ORDER BY id LIMIT 1)
            RETURNING id, kind, idempotency_key, payload, state, attempts, max_attempts, mutates_game_files, last_error;
            """;
        command.Parameters.AddWithValue("$now", Now());
        using var reader = command.ExecuteReader();
        return reader.Read() ? ReadJob(reader) : null;
    }

    public void Complete(long id) =>
        RequireOneRow(id, "UPDATE TaskJobs SET state = 'completed', last_error = NULL, updated_utc = $now WHERE id = $id AND state = 'running';");

    public void Fail(long id, string error)
    {
        ArgumentNullException.ThrowIfNull(error);
        var trimmed = error.Length > MaxErrorChars ? error[..MaxErrorChars] : error;

        using var connection = _database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE TaskJobs
               SET state = CASE WHEN attempts >= max_attempts THEN 'failed' ELSE 'pending' END,
                   last_error = $error, updated_utc = $now
             WHERE id = $id AND state = 'running';
            """;
        command.Parameters.AddWithValue("$id", id);
        command.Parameters.AddWithValue("$error", trimmed);
        command.Parameters.AddWithValue("$now", Now());
        if (command.ExecuteNonQuery() != 1)
        {
            throw new InvalidOperationException($"Task {id} is not running.");
        }
    }

    public bool Cancel(long id)
    {
        using var connection = _database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "UPDATE TaskJobs SET state = 'cancelled', updated_utc = $now WHERE id = $id AND state IN ('pending','waiting');";
        command.Parameters.AddWithValue("$id", id);
        command.Parameters.AddWithValue("$now", Now());
        return command.ExecuteNonQuery() == 1;
    }

    public TaskJob? Get(long id)
    {
        using var connection = _database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT id, kind, idempotency_key, payload, state, attempts, max_attempts, mutates_game_files, last_error FROM TaskJobs WHERE id = $id;";
        command.Parameters.AddWithValue("$id", id);
        using var reader = command.ExecuteReader();
        return reader.Read() ? ReadJob(reader) : null;
    }

    /// <summary>
    /// Run once at startup. A job still marked running was interrupted by a crash or power loss.
    /// Jobs that may have changed game files are never retried blindly: they become recovery-blocked.
    /// </summary>
    public ReconcileResult ReconcileAfterRestart()
    {
        using var connection = _database.Open();
        using var tx = connection.BeginTransaction();

        var blocked = Update(connection, tx, """
            UPDATE TaskJobs SET state = 'recovery_blocked', last_error = 'Interrupted while changing game files; recovery required.', updated_utc = $now
             WHERE state = 'running' AND mutates_game_files = 1;
            """);
        var failed = Update(connection, tx, """
            UPDATE TaskJobs SET state = 'failed', last_error = 'Interrupted; attempt limit reached.', updated_utc = $now
             WHERE state = 'running' AND attempts >= max_attempts;
            """);
        var requeued = Update(connection, tx, """
            UPDATE TaskJobs SET state = 'pending', updated_utc = $now
             WHERE state = 'running';
            """);

        tx.Commit();
        return new ReconcileResult(requeued, failed, blocked);
    }

    private int Update(SqliteConnection connection, SqliteTransaction tx, string sql)
    {
        using var command = connection.CreateCommand();
        command.Transaction = tx;
        command.CommandText = sql;
        command.Parameters.AddWithValue("$now", Now());
        return command.ExecuteNonQuery();
    }

    private void RequireOneRow(long id, string sql)
    {
        using var connection = _database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.Parameters.AddWithValue("$id", id);
        command.Parameters.AddWithValue("$now", Now());
        if (command.ExecuteNonQuery() != 1)
        {
            throw new InvalidOperationException($"Task {id} is not running.");
        }
    }

    private string Now() => _time.GetUtcNow().UtcDateTime.ToString("O", CultureInfo.InvariantCulture);

    private static TaskJob ReadJob(SqliteDataReader r) => new(
        r.GetInt64(0),
        r.GetString(1),
        r.GetString(2),
        r.GetString(3),
        ParseState(r.GetString(4)),
        r.GetInt32(5),
        r.GetInt32(6),
        r.GetInt32(7) == 1,
        r.IsDBNull(8) ? null : r.GetString(8));

    private static TaskState ParseState(string value) => value switch
    {
        "pending" => TaskState.Pending,
        "running" => TaskState.Running,
        "waiting" => TaskState.Waiting,
        "failed" => TaskState.Failed,
        "cancelled" => TaskState.Cancelled,
        "completed" => TaskState.Completed,
        "recovery_blocked" => TaskState.RecoveryBlocked,
        _ => throw new InvalidOperationException($"Unknown task state '{value}'."),
    };
}
