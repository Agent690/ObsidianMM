using System.Globalization;
using Microsoft.Data.Sqlite;
using ObsidianMM.Core.Games;
using ObsidianMM.Infrastructure.Database;

namespace ObsidianMM.Infrastructure.Games;

/// <summary>Stores confirmed installs (Installations) and the latest scan's candidates (DetectionCandidates).</summary>
public sealed class SqliteGameRepository(ObsidianDatabase database, TimeProvider? time = null) : IGameRepository
{
    private readonly TimeProvider _time = time ?? TimeProvider.System;

    public IReadOnlyList<KnownInstallation> ListInstallations()
    {
        using var connection = database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT i.id, g.adapter_id, i.root_path, i.store, i.build_id
              FROM Installations i JOIN Games g ON g.id = i.game_id
             ORDER BY i.id;
            """;
        using var reader = command.ExecuteReader();
        var list = new List<KnownInstallation>();
        while (reader.Read())
        {
            list.Add(new KnownInstallation(
                reader.GetInt64(0),
                reader.GetString(1),
                reader.GetString(2),
                ParseStore(reader.GetString(3)),
                reader.IsDBNull(4) ? null : reader.GetString(4)));
        }

        return list;
    }

    /// <summary>Adds a confirmed install. Throws <see cref="InvalidOperationException"/> if the folder is already registered (any letter case).</summary>
    public KnownInstallation AddInstallation(GameProfile profile, string rootPath, DetectionSource source, string? buildId)
    {
        ArgumentNullException.ThrowIfNull(profile);
        ArgumentException.ThrowIfNullOrWhiteSpace(rootPath);

        using var connection = database.Open();
        using var tx = connection.BeginTransaction();

        var gameId = EnsureGame(connection, tx, profile);

        using var insert = connection.CreateCommand();
        insert.Transaction = tx;
        insert.CommandText = """
            INSERT INTO Installations (game_id, root_path, store, build_id, verified_utc, created_utc)
            VALUES ($game, $root, $store, $build, $now, $now)
            RETURNING id;
            """;
        insert.Parameters.AddWithValue("$game", gameId);
        insert.Parameters.AddWithValue("$root", rootPath);
        insert.Parameters.AddWithValue("$store", StoreName(source));
        insert.Parameters.AddWithValue("$build", (object?)buildId ?? DBNull.Value);
        insert.Parameters.AddWithValue("$now", Now());

        long id;
        try
        {
            id = Convert.ToInt64(insert.ExecuteScalar(), CultureInfo.InvariantCulture);
        }
        catch (SqliteException ex) when (ex.SqliteErrorCode == 19) // SQLITE_CONSTRAINT
        {
            throw new InvalidOperationException("This game folder is already added.", ex);
        }

        tx.Commit();
        return new KnownInstallation(id, profile.AdapterId, rootPath, source, buildId);
    }

    public void UpdateRoot(long installationId, string newRootPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(newRootPath);
        using var connection = database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "UPDATE Installations SET root_path = $root, verified_utc = $now WHERE id = $id;";
        command.Parameters.AddWithValue("$root", newRootPath);
        command.Parameters.AddWithValue("$now", Now());
        command.Parameters.AddWithValue("$id", installationId);
        if (command.ExecuteNonQuery() != 1)
        {
            throw new InvalidOperationException($"Installation {installationId} does not exist.");
        }
    }

    public void RecordCandidates(IEnumerable<GameCandidate> candidates)
    {
        ArgumentNullException.ThrowIfNull(candidates);
        using var connection = database.Open();
        using var tx = connection.BeginTransaction();

        foreach (var c in candidates)
        {
            using var command = connection.CreateCommand();
            command.Transaction = tx;
            command.CommandText = """
                INSERT INTO DetectionCandidates (adapter_id, candidate_path, source, state, detected_utc)
                VALUES ($adapter, $path, $source, $state, $now)
                ON CONFLICT (adapter_id, candidate_path) DO UPDATE SET state = excluded.state, detected_utc = excluded.detected_utc;
                """;
            command.Parameters.AddWithValue("$adapter", c.AdapterId);
            command.Parameters.AddWithValue("$path", c.RootPath);
            command.Parameters.AddWithValue("$source", StoreName(c.Sources.Count > 0 ? c.Sources[0] : DetectionSource.Manual));
            command.Parameters.AddWithValue("$state", c.Validation.IsValid ? "verified" : "rejected");
            command.Parameters.AddWithValue("$now", Now());
            command.ExecuteNonQuery();
        }

        tx.Commit();
    }

    private static long EnsureGame(SqliteConnection connection, SqliteTransaction tx, GameProfile profile)
    {
        using var upsert = connection.CreateCommand();
        upsert.Transaction = tx;
        upsert.CommandText = """
            INSERT INTO Games (adapter_id, display_name) VALUES ($adapter, $name)
            ON CONFLICT (adapter_id) DO UPDATE SET display_name = excluded.display_name;
            SELECT id FROM Games WHERE adapter_id = $adapter;
            """;
        upsert.Parameters.AddWithValue("$adapter", profile.AdapterId);
        upsert.Parameters.AddWithValue("$name", profile.DisplayName);
        return Convert.ToInt64(upsert.ExecuteScalar(), CultureInfo.InvariantCulture);
    }

    private static string StoreName(DetectionSource source) => source switch
    {
        DetectionSource.Steam => "steam",
        DetectionSource.Epic => "epic",
        _ => "manual",
    };

    private static DetectionSource ParseStore(string value) => value switch
    {
        "steam" => DetectionSource.Steam,
        "epic" => DetectionSource.Epic,
        _ => DetectionSource.Manual,
    };

    private string Now() => _time.GetUtcNow().UtcDateTime.ToString("O", CultureInfo.InvariantCulture);
}
