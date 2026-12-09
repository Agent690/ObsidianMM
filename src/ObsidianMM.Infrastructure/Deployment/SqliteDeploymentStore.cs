using System.Globalization;
using Microsoft.Data.Sqlite;
using ObsidianMM.Core.Deployment;
using ObsidianMM.Infrastructure.Database;

namespace ObsidianMM.Infrastructure.Deployment;

/// <summary>Deployment ownership (FileOwners) and transaction state (Transactions) in SQLite.</summary>
public sealed class SqliteDeploymentStore(ObsidianDatabase database, TimeProvider? time = null) : IDeploymentStore
{
    private readonly TimeProvider _time = time ?? TimeProvider.System;

    public IReadOnlyList<FileOwner> GetOwners(long installationId, string relativePath)
    {
        using var connection = database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT mod_file_id, sha256 FROM FileOwners WHERE installation_id = $i AND normalized_path = $p ORDER BY mod_file_id;";
        command.Parameters.AddWithValue("$i", installationId);
        command.Parameters.AddWithValue("$p", relativePath);
        using var reader = command.ExecuteReader();
        var owners = new List<FileOwner>();
        while (reader.Read())
        {
            owners.Add(new FileOwner(reader.GetInt64(0), reader.GetString(1)));
        }

        return owners;
    }

    public IReadOnlyList<(string RelativePath, FileOwner Owner)> GetOwnedPaths(long installationId, IReadOnlyCollection<long> modFileIds)
    {
        ArgumentNullException.ThrowIfNull(modFileIds);
        if (modFileIds.Count == 0)
        {
            return [];
        }

        using var connection = database.Open();
        using var command = connection.CreateCommand();
        var names = modFileIds.Select((_, i) => string.Create(CultureInfo.InvariantCulture, $"$m{i}")).ToList();
        command.CommandText = $"SELECT normalized_path, mod_file_id, sha256 FROM FileOwners WHERE installation_id = $i AND mod_file_id IN ({string.Join(", ", names)}) ORDER BY normalized_path, mod_file_id;";
        command.Parameters.AddWithValue("$i", installationId);
        var index = 0;
        foreach (var id in modFileIds)
        {
            command.Parameters.AddWithValue(names[index++], id);
        }

        using var reader = command.ExecuteReader();
        var result = new List<(string, FileOwner)>();
        while (reader.Read())
        {
            result.Add((reader.GetString(0), new FileOwner(reader.GetInt64(1), reader.GetString(2))));
        }

        return result;
    }

    public long BeginTransaction(long installationId, PlanKind kind, string planHash)
    {
        using var connection = database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO Transactions (installation_id, kind, state, plan_hash, started_utc)
            VALUES ($i, $k, 'running', $h, $now)
            RETURNING id;
            """;
        command.Parameters.AddWithValue("$i", installationId);
        command.Parameters.AddWithValue("$k", kind.ToString().ToLowerInvariant());
        command.Parameters.AddWithValue("$h", planHash);
        command.Parameters.AddWithValue("$now", Now());
        return Convert.ToInt64(command.ExecuteScalar(), CultureInfo.InvariantCulture);
    }

    public void Commit(long transactionId, long installationId, IReadOnlyList<(string RelativePath, FileOwner Owner)> added, IReadOnlyList<(string RelativePath, long ModFileId)> removed,
        EnabledChange? enabled = null)
    {
        ArgumentNullException.ThrowIfNull(added);
        ArgumentNullException.ThrowIfNull(removed);

        using var connection = database.Open();
        using var tx = connection.BeginTransaction();
        var now = Now();

        // Removals first, so a step that hands a path from one owner row to a fresh one cannot collide.
        foreach (var (path, modFileId) in removed)
        {
            using var delete = connection.CreateCommand();
            delete.Transaction = tx;
            delete.CommandText = "DELETE FROM FileOwners WHERE installation_id = $i AND normalized_path = $p AND mod_file_id = $m;";
            delete.Parameters.AddWithValue("$i", installationId);
            delete.Parameters.AddWithValue("$p", path);
            delete.Parameters.AddWithValue("$m", modFileId);
            if (delete.ExecuteNonQuery() != 1)
            {
                throw new InvalidOperationException($"Ownership of {path} by mod file {modFileId} was not found.");
            }
        }

        foreach (var (path, owner) in added)
        {
            using var insert = connection.CreateCommand();
            insert.Transaction = tx;
            insert.CommandText = """
                INSERT INTO FileOwners (installation_id, normalized_path, mod_file_id, sha256, deployed_utc)
                VALUES ($i, $p, $m, $s, $now);
                """;
            insert.Parameters.AddWithValue("$i", installationId);
            insert.Parameters.AddWithValue("$p", path);
            insert.Parameters.AddWithValue("$m", owner.ModFileId);
            insert.Parameters.AddWithValue("$s", owner.Sha256);
            insert.Parameters.AddWithValue("$now", now);
            insert.ExecuteNonQuery();
        }

        using (var mark = connection.CreateCommand())
        {
            mark.Transaction = tx;
            mark.CommandText = "UPDATE Transactions SET state = 'committed', finished_utc = $now WHERE id = $id AND state = 'running';";
            mark.Parameters.AddWithValue("$now", now);
            mark.Parameters.AddWithValue("$id", transactionId);
            if (mark.ExecuteNonQuery() != 1)
            {
                throw new InvalidOperationException($"Transaction {transactionId} is not running.");
            }
        }

        if (enabled is not null)
        {
            // Same statement as SqliteModRepository.SetEnabled, inside this transaction (BUG-032).
            using var state = connection.CreateCommand();
            state.Transaction = tx;
            state.CommandText = """
                UPDATE ProfileMods SET enabled = $e
                 WHERE mod_version_id = $v
                   AND profile_id = (SELECT id FROM Profiles WHERE installation_id = $i AND is_active = 1);
                """;
            state.Parameters.AddWithValue("$e", enabled.Enabled ? 1 : 0);
            state.Parameters.AddWithValue("$v", enabled.ModVersionId);
            state.Parameters.AddWithValue("$i", installationId);
            if (state.ExecuteNonQuery() != 1)
            {
                throw new InvalidOperationException("This mod is not installed in this game.");
            }
        }

        tx.Commit();
    }

    public void SetState(long transactionId, TransactionState state)
    {
        using var connection = database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "UPDATE Transactions SET state = $s, finished_utc = $now WHERE id = $id;";
        command.Parameters.AddWithValue("$s", ToDb(state));
        command.Parameters.AddWithValue("$now", Now());
        command.Parameters.AddWithValue("$id", transactionId);
        command.ExecuteNonQuery();
    }

    public TransactionState? GetState(long transactionId)
    {
        using var connection = database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT state FROM Transactions WHERE id = $id;";
        command.Parameters.AddWithValue("$id", transactionId);
        return command.ExecuteScalar() is string s ? FromDb(s) : null;
    }

    public string? GetPlanHash(long transactionId)
    {
        using var connection = database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT plan_hash FROM Transactions WHERE id = $id;";
        command.Parameters.AddWithValue("$id", transactionId);
        return command.ExecuteScalar() as string;
    }

    public IReadOnlyList<long> GetRunningTransactionIds()
    {
        using var connection = database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT id FROM Transactions WHERE state = 'running' ORDER BY id;";
        using var reader = command.ExecuteReader();
        var ids = new List<long>();
        while (reader.Read())
        {
            ids.Add(reader.GetInt64(0));
        }

        return ids;
    }

    public long? GetInstallationId(long transactionId)
    {
        using var connection = database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT installation_id FROM Transactions WHERE id = $id;";
        command.Parameters.AddWithValue("$id", transactionId);
        return command.ExecuteScalar() is long id ? id : null;
    }

    public bool HasBlockedTransactions(long installationId)
    {
        using var connection = database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT EXISTS (SELECT 1 FROM Transactions WHERE installation_id = $i AND state IN ('running', 'recovery_blocked'));";
        command.Parameters.AddWithValue("$i", installationId);
        return Convert.ToInt64(command.ExecuteScalar(), CultureInfo.InvariantCulture) == 1;
    }

    private static string ToDb(TransactionState state) => state switch
    {
        TransactionState.Running => "running",
        TransactionState.Committed => "committed",
        TransactionState.RolledBack => "rolled_back",
        TransactionState.RecoveryBlocked => "recovery_blocked",
        _ => throw new ArgumentOutOfRangeException(nameof(state)),
    };

    private static TransactionState FromDb(string value) => value switch
    {
        "running" or "planned" => TransactionState.Running,
        "committed" => TransactionState.Committed,
        "rolled_back" => TransactionState.RolledBack,
        "recovery_blocked" => TransactionState.RecoveryBlocked,
        _ => throw new InvalidOperationException($"Unknown transaction state '{value}'."),
    };

    private string Now() => _time.GetUtcNow().UtcDateTime.ToString("O", CultureInfo.InvariantCulture);
}
