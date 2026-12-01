using Microsoft.Data.Sqlite;

namespace ObsidianMM.Infrastructure.Database;

/// <summary>
/// Reads and writes the key/value Settings table. Keys come from <see cref="SettingKeys"/>. Writing <c>null</c> removes the
/// key, so a missing key always means "not set" and each feature applies its own safe default.
/// </summary>
internal sealed class SettingsTable(ObsidianDatabase database, TimeProvider? time = null)
{
    private readonly TimeProvider _time = time ?? TimeProvider.System;

    public string? Get(string key)
    {
        using var connection = database.Open();
        return Get(connection, null, key);
    }

    public void Set(string key, string? value)
    {
        using var connection = database.Open();
        Set(connection, null, key, value, _time.GetUtcNow());
    }

    public static string? Get(SqliteConnection connection, SqliteTransaction? tx, string key) =>
        Sql.Scalar(connection, tx, "SELECT value FROM Settings WHERE key = $k;", ("$k", key)) as string;

    /// <summary>Writes one key inside the caller's connection and transaction; <c>null</c> removes it.</summary>
    public static void Set(SqliteConnection connection, SqliteTransaction? tx, string key, string? value, DateTimeOffset now)
    {
        if (value is null)
        {
            Sql.Execute(connection, tx, "DELETE FROM Settings WHERE key = $k;", ("$k", key));
            return;
        }

        Sql.Execute(connection, tx, """
            INSERT INTO Settings (key, value, updated_utc) VALUES ($k, $v, $now)
            ON CONFLICT (key) DO UPDATE SET value = excluded.value, updated_utc = excluded.updated_utc;
            """, ("$k", key), ("$v", value), ("$now", Sql.Timestamp(now)));
    }
}
