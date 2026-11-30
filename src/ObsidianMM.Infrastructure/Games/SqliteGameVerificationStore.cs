using System.Globalization;
using ObsidianMM.Core.Games;
using ObsidianMM.Infrastructure.Database;

namespace ObsidianMM.Infrastructure.Games;

/// <summary>Verification checks per installation (GameVerifications table). Recording a new check revokes older ones.</summary>
public sealed class SqliteGameVerificationStore(ObsidianDatabase database, TimeProvider? time = null) : IGameVerificationStore
{
    private readonly TimeProvider _time = time ?? TimeProvider.System;

    public GameVerificationRecord Record(long installationId, string adapterId, string fingerprint, string? buildId, string backupPath, bool frameworksChecked = false)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(adapterId);
        ArgumentException.ThrowIfNullOrWhiteSpace(fingerprint);
        ArgumentException.ThrowIfNullOrWhiteSpace(backupPath);
        var now = _time.GetUtcNow();
        using var connection = database.Open();
        using var tx = connection.BeginTransaction();
        using (var revoke = connection.CreateCommand())
        {
            revoke.Transaction = tx;
            revoke.CommandText = "UPDATE GameVerifications SET revoked_utc = $now WHERE installation_id = $i AND revoked_utc IS NULL;";
            revoke.Parameters.AddWithValue("$i", installationId);
            revoke.Parameters.AddWithValue("$now", Format(now));
            revoke.ExecuteNonQuery();
        }

        using var insert = connection.CreateCommand();
        insert.Transaction = tx;
        insert.CommandText = """
            INSERT INTO GameVerifications (installation_id, adapter_id, fingerprint, build_id, backup_path, verified_utc, frameworks_checked)
            VALUES ($i, $a, $f, $b, $p, $now, $fw) RETURNING id;
            """;
        insert.Parameters.AddWithValue("$i", installationId);
        insert.Parameters.AddWithValue("$a", adapterId);
        insert.Parameters.AddWithValue("$f", fingerprint);
        insert.Parameters.AddWithValue("$b", (object?)buildId ?? DBNull.Value);
        insert.Parameters.AddWithValue("$p", backupPath);
        insert.Parameters.AddWithValue("$now", Format(now));
        insert.Parameters.AddWithValue("$fw", frameworksChecked ? 1 : 0);
        var id = Convert.ToInt64(insert.ExecuteScalar(), CultureInfo.InvariantCulture);
        tx.Commit();
        return new GameVerificationRecord(id, installationId, adapterId, fingerprint, buildId, now, backupPath, null) { FrameworksChecked = frameworksChecked };
    }

    public GameVerificationRecord? GetActive(long installationId)
    {
        using var connection = database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT id, adapter_id, fingerprint, build_id, verified_utc, backup_path, load_confirmed_utc, frameworks_checked
              FROM GameVerifications
             WHERE installation_id = $i AND revoked_utc IS NULL
             ORDER BY id DESC LIMIT 1;
            """;
        command.Parameters.AddWithValue("$i", installationId);
        using var reader = command.ExecuteReader();
        if (!reader.Read())
        {
            return null;
        }

        return new GameVerificationRecord(
            reader.GetInt64(0),
            installationId,
            reader.GetString(1),
            reader.GetString(2),
            reader.IsDBNull(3) ? null : reader.GetString(3),
            Parse(reader.GetString(4)),
            reader.GetString(5),
            reader.IsDBNull(6) ? null : Parse(reader.GetString(6)))
        {
            FrameworksChecked = reader.GetInt64(7) == 1,
        };
    }

    public void ConfirmLoad(long recordId)
    {
        using var connection = database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "UPDATE GameVerifications SET load_confirmed_utc = $now WHERE id = $id AND revoked_utc IS NULL;";
        command.Parameters.AddWithValue("$id", recordId);
        command.Parameters.AddWithValue("$now", Format(_time.GetUtcNow()));
        if (command.ExecuteNonQuery() != 1)
        {
            throw new InvalidOperationException("This verification is no longer active.");
        }
    }

    public void Revoke(long installationId)
    {
        using var connection = database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "UPDATE GameVerifications SET revoked_utc = $now WHERE installation_id = $i AND revoked_utc IS NULL;";
        command.Parameters.AddWithValue("$i", installationId);
        command.Parameters.AddWithValue("$now", Format(_time.GetUtcNow()));
        command.ExecuteNonQuery();
    }

    private static string Format(DateTimeOffset value) => value.ToString("O", CultureInfo.InvariantCulture);

    private static DateTimeOffset Parse(string value) => DateTimeOffset.Parse(value, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);
}
