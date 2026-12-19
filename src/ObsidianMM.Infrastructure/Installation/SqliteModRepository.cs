using System.Globalization;
using Microsoft.Data.Sqlite;
using ObsidianMM.Core.Classification;
using ObsidianMM.Core.Installation;
using ObsidianMM.Core.Lifecycle;
using ObsidianMM.Core.Storage;
using ObsidianMM.Infrastructure.Database;
using static ObsidianMM.Infrastructure.Database.Sql;

namespace ObsidianMM.Infrastructure.Installation;

/// <summary>
/// Mods, versions and files in the database. A version is "pending" while it has no profile entry: it was registered
/// for a preview and is either installed (profile entry added) or discarded. Pending versions never own game files.
/// </summary>
public sealed class SqliteModRepository(ObsidianDatabase database, TimeProvider? time = null) : IModRepository
{
    public const string DefaultProfileName = "Default";

    private readonly TimeProvider _time = time ?? TimeProvider.System;

    public RegisteredVersion RegisterPending(long installationId, string modName, StoredArchive archive, string originalFileName, IReadOnlyList<TargetFile> files, long? existingModId = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(modName);
        ArgumentNullException.ThrowIfNull(archive);
        ArgumentException.ThrowIfNullOrWhiteSpace(originalFileName);
        ArgumentNullException.ThrowIfNull(files);
        if (files.Count == 0)
        {
            throw new ArgumentException("A mod version needs at least one file.", nameof(files));
        }

        var now = Now();
        using var connection = database.Open();
        using var tx = connection.BeginTransaction();

        var gameId = Convert.ToInt64(
            Scalar(connection, tx, "SELECT game_id FROM Installations WHERE id = $id;", ("$id", installationId))
            ?? throw new InvalidOperationException("Unknown installation."),
            CultureInfo.InvariantCulture);

        Execute(connection, tx, """
            INSERT INTO Archives (sha256, size_bytes, stored_relative_path, original_file_name, imported_utc)
            VALUES ($sha, $size, $path, $name, $now)
            ON CONFLICT (sha256) DO NOTHING;
            """, ("$sha", archive.Sha256), ("$size", archive.SizeBytes), ("$path", archive.RelativePath), ("$name", originalFileName), ("$now", now));
        var archiveId = Id(Scalar(connection, tx, "SELECT id FROM Archives WHERE sha256 = $sha;", ("$sha", archive.Sha256)));

        long modId;
        if (existingModId is { } existing)
        {
            var owner = Scalar(connection, tx, "SELECT game_id FROM Mods WHERE id = $m;", ("$m", existing));
            if (owner is null || Id(owner) != gameId)
            {
                throw new InvalidOperationException("That mod does not belong to this game.");
            }

            if (Scalar(connection, tx, "SELECT id FROM ModVersions WHERE mod_id = $m AND archive_id = $a;",
                ("$m", existing), ("$a", archiveId)) is not null)
            {
                throw new InvalidOperationException("This exact archive is already registered for this mod.");
            }

            modId = existing;
        }
        else
        {
            modId = Id(Scalar(connection, tx, "INSERT INTO Mods (game_id, name, created_utc) VALUES ($game, $name, $now) RETURNING id;",
                ("$game", gameId), ("$name", modName), ("$now", now)));
        }

        var versionId = Id(Scalar(connection, tx, "INSERT INTO ModVersions (mod_id, archive_id, created_utc) VALUES ($mod, $archive, $now) RETURNING id;",
            ("$mod", modId), ("$archive", archiveId), ("$now", now)));

        var ids = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
        foreach (var file in files)
        {
            ids[file.TargetRelativePath] = Id(Scalar(connection, tx, """
                INSERT INTO ModFiles (mod_version_id, relative_path, size_bytes, sha256)
                VALUES ($version, $path, $size, $sha) RETURNING id;
                """, ("$version", versionId), ("$path", file.TargetRelativePath), ("$size", file.SizeBytes), ("$sha", file.Sha256)));
        }

        tx.Commit();
        return new RegisteredVersion(modId, versionId, ids);
    }

    public void MarkInstalled(long installationId, long modVersionId)
    {
        using var connection = database.Open();
        using var tx = connection.BeginTransaction();
        var id = EnsureActiveProfile(connection, tx, installationId, Now());
        var order = Id(Scalar(connection, tx, "SELECT COALESCE(MAX(sort_order), 0) + 1 FROM ProfileMods WHERE profile_id = $p;", ("$p", id)));
        Execute(connection, tx, """
            INSERT INTO ProfileMods (profile_id, mod_version_id, enabled, sort_order) VALUES ($p, $v, 1, $o)
            ON CONFLICT (profile_id, mod_version_id) DO UPDATE SET enabled = 1;
            """, ("$p", id), ("$v", modVersionId), ("$o", order));

        // Every other profile gets the new mod too, disabled: it is installed, but those setups did not choose it.
        Execute(connection, tx, """
            INSERT INTO ProfileMods (profile_id, mod_version_id, enabled, sort_order)
            SELECT id, $v, 0, $o FROM Profiles WHERE installation_id = $i AND id <> $p
            ON CONFLICT (profile_id, mod_version_id) DO NOTHING;
            """, ("$p", id), ("$v", modVersionId), ("$o", order), ("$i", installationId));
        tx.Commit();
    }

    public void DiscardPending(long modVersionId)
    {
        using var connection = database.Open();
        using var tx = connection.BeginTransaction();
        if (!Discard(connection, tx, modVersionId))
        {
            throw new InvalidOperationException("This mod version is installed or still owns game files and cannot be discarded.");
        }

        tx.Commit();
    }

    public int CleanupOrphans()
    {
        using var connection = database.Open();
        using var tx = connection.BeginTransaction();
        var pending = new List<long>();
        using (var command = connection.CreateCommand())
        {
            command.Transaction = tx;
            command.CommandText = """
                SELECT v.id FROM ModVersions v
                 WHERE NOT EXISTS (SELECT 1 FROM ProfileMods pm WHERE pm.mod_version_id = v.id);
                """;
            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                pending.Add(reader.GetInt64(0));
            }
        }

        var removed = pending.Count(id => Discard(connection, tx, id));
        tx.Commit();
        return removed;
    }

    public IReadOnlyList<InstalledMod> ListInstalled(long installationId)
    {
        using var connection = database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT m.id, v.id, m.name, a.sha256, a.original_file_name, pm.enabled,
                   (SELECT COUNT(*) FROM ModFiles f WHERE f.mod_version_id = v.id), v.version_label, v.pinned
              FROM Profiles p
              JOIN ProfileMods pm ON pm.profile_id = p.id
              JOIN ModVersions v ON v.id = pm.mod_version_id
              JOIN Mods m ON m.id = v.mod_id
              JOIN Archives a ON a.id = v.archive_id
             WHERE p.installation_id = $i AND p.is_active = 1
             ORDER BY pm.sort_order, v.id;
            """;
        command.Parameters.AddWithValue("$i", installationId);
        using var reader = command.ExecuteReader();
        var list = new List<InstalledMod>();
        while (reader.Read())
        {
            // BUG-045: names stored by earlier builds kept the whole Nexus file name; show them tidy, store them as they are.
            list.Add(new InstalledMod(reader.GetInt64(0), reader.GetInt64(1), ModNames.Tidy(reader.GetString(2)), reader.GetString(3),
                reader.GetString(4), reader.GetInt64(5) == 1, reader.GetInt32(6))
            {
                VersionLabel = reader.IsDBNull(7) ? null : reader.GetString(7),
                Pinned = reader.GetInt64(8) == 1,
            });
        }

        return list;
    }

    public IReadOnlyList<ModFileRecord> GetFiles(long modVersionId)
    {
        using var connection = database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT id, relative_path, sha256, size_bytes FROM ModFiles WHERE mod_version_id = $v ORDER BY id;";
        command.Parameters.AddWithValue("$v", modVersionId);
        using var reader = command.ExecuteReader();
        var list = new List<ModFileRecord>();
        while (reader.Read())
        {
            list.Add(new ModFileRecord(reader.GetInt64(0), reader.GetString(1), reader.GetString(2), reader.GetInt64(3)));
        }

        return list;
    }

    public IReadOnlyDictionary<long, IReadOnlyList<ModFileRecord>> GetInstalledFiles(long installationId)
    {
        using var connection = database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT f.mod_version_id, f.id, f.relative_path, f.sha256, f.size_bytes
              FROM Profiles p
              JOIN ProfileMods pm ON pm.profile_id = p.id
              JOIN ModFiles f ON f.mod_version_id = pm.mod_version_id
             WHERE p.installation_id = $i AND p.is_active = 1
             ORDER BY f.mod_version_id, f.id;
            """;
        command.Parameters.AddWithValue("$i", installationId);
        using var reader = command.ExecuteReader();
        var byVersion = new Dictionary<long, List<ModFileRecord>>();
        while (reader.Read())
        {
            var versionId = reader.GetInt64(0);
            if (!byVersion.TryGetValue(versionId, out var files))
            {
                byVersion[versionId] = files = [];
            }

            files.Add(new ModFileRecord(reader.GetInt64(1), reader.GetString(2), reader.GetString(3), reader.GetInt64(4)));
        }

        return byVersion.ToDictionary(kv => kv.Key, kv => (IReadOnlyList<ModFileRecord>)kv.Value);
    }

    public StoredArchive GetArchive(long modVersionId)
    {
        using var connection = database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT a.sha256, a.size_bytes, a.stored_relative_path
              FROM ModVersions v JOIN Archives a ON a.id = v.archive_id
             WHERE v.id = $v;
            """;
        command.Parameters.AddWithValue("$v", modVersionId);
        using var reader = command.ExecuteReader();
        return reader.Read()
            ? new StoredArchive(reader.GetString(0), reader.GetInt64(1), reader.GetString(2))
            : throw new InvalidOperationException("Unknown mod version.");
    }

    public void SetEnabled(long installationId, long modVersionId, bool enabled)
    {
        using var connection = database.Open();
        using var tx = connection.BeginTransaction();
        using var command = connection.CreateCommand();
        command.Transaction = tx;
        command.CommandText = """
            UPDATE ProfileMods SET enabled = $e
             WHERE mod_version_id = $v
               AND profile_id = (SELECT id FROM Profiles WHERE installation_id = $i AND is_active = 1);
            """;
        command.Parameters.AddWithValue("$e", enabled ? 1 : 0);
        command.Parameters.AddWithValue("$v", modVersionId);
        command.Parameters.AddWithValue("$i", installationId);
        if (command.ExecuteNonQuery() != 1)
        {
            throw new InvalidOperationException("This mod is not installed in this game.");
        }

        tx.Commit();
    }

    public UninstalledSnapshot RemoveInstalled(long installationId, long modVersionId)
    {
        using var connection = database.Open();
        using var tx = connection.BeginTransaction();

        UninstalledSnapshot snapshot;
        using (var command = connection.CreateCommand())
        {
            command.Transaction = tx;
            command.CommandText = """
                SELECT m.name, a.sha256, a.size_bytes, a.stored_relative_path, a.original_file_name, pm.enabled, pm.sort_order
                  FROM ProfileMods pm
                  JOIN Profiles p ON p.id = pm.profile_id
                  JOIN ModVersions v ON v.id = pm.mod_version_id
                  JOIN Mods m ON m.id = v.mod_id
                  JOIN Archives a ON a.id = v.archive_id
                 WHERE p.installation_id = $i AND p.is_active = 1 AND v.id = $v;
                """;
            command.Parameters.AddWithValue("$i", installationId);
            command.Parameters.AddWithValue("$v", modVersionId);
            using var reader = command.ExecuteReader();
            if (!reader.Read())
            {
                throw new InvalidOperationException("This mod is not installed in this game.");
            }

            snapshot = new UninstalledSnapshot(reader.GetString(0), new StoredArchive(reader.GetString(1), reader.GetInt64(2), reader.GetString(3)),
                reader.GetString(4), [], reader.GetInt64(5) == 1)
            {
                SortOrder = reader.IsDBNull(6) ? null : reader.GetInt64(6),
            };
        }

        var files = new List<ModFileRecord>();
        using (var command = connection.CreateCommand())
        {
            command.Transaction = tx;
            command.CommandText = "SELECT id, relative_path, sha256, size_bytes FROM ModFiles WHERE mod_version_id = $v ORDER BY id;";
            command.Parameters.AddWithValue("$v", modVersionId);
            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                files.Add(new ModFileRecord(reader.GetInt64(0), reader.GetString(1), reader.GetString(2), reader.GetInt64(3)));
            }
        }

        string? versionLabel = null;
        Core.Updates.ProviderFileRef? source = null;
        using (var command = connection.CreateCommand())
        {
            command.Transaction = tx;
            command.CommandText = """
                SELECT v.version_label, l.provider, l.provider_game_id, l.provider_mod_id, l.provider_file_id
                  FROM ModVersions v LEFT JOIN ProviderLinks l ON l.mod_version_id = v.id
                 WHERE v.id = $v;
                """;
            command.Parameters.AddWithValue("$v", modVersionId);
            using var reader = command.ExecuteReader();
            if (reader.Read())
            {
                versionLabel = reader.IsDBNull(0) ? null : reader.GetString(0);
                if (!reader.IsDBNull(1))
                {
                    source = Core.Updates.ProviderFileRef.FromKey(string.Join(':', reader.GetString(1), reader.GetString(2), reader.GetString(3), reader.GetString(4)));
                }
            }
        }

        // BUG-049: keep this installation's compatibility notes so undo can write them back.
        var evidence = new List<UninstalledEvidence>();
        using (var command = connection.CreateCommand())
        {
            command.Transaction = tx;
            command.CommandText = """
                SELECT game_build, state, source, recorded_utc, invalidated_utc FROM CompatibilityEvidence
                 WHERE mod_version_id = $v AND installation_id = $i ORDER BY id;
                """;
            command.Parameters.AddWithValue("$v", modVersionId);
            command.Parameters.AddWithValue("$i", installationId);
            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                evidence.Add(new UninstalledEvidence(reader.IsDBNull(0) ? null : reader.GetString(0), reader.GetString(1), reader.GetString(2),
                    reader.GetString(3), reader.IsDBNull(4) ? null : reader.GetString(4)));
            }
        }

        // The provider link and compatibility notes belong to this registration; the snapshot keeps what undo needs.
        Execute(connection, tx, "UPDATE ProviderLinks SET mod_version_id = NULL WHERE mod_version_id = $v;", ("$v", modVersionId));
        Execute(connection, tx, "DELETE FROM CompatibilityEvidence WHERE mod_version_id = $v;", ("$v", modVersionId));

        // Declared relationships belong to the mod: keep them on another installed version, or drop them with the last one.
        Execute(connection, tx, """
            UPDATE Dependencies SET mod_version_id = (
                SELECT o.id FROM ModVersions o JOIN ModVersions v ON v.id = $v
                 WHERE o.mod_id = v.mod_id AND o.id <> $v ORDER BY o.id DESC LIMIT 1)
             WHERE mod_version_id = $v
               AND EXISTS (SELECT 1 FROM ModVersions o JOIN ModVersions v ON v.id = $v WHERE o.mod_id = v.mod_id AND o.id <> $v);
            """, ("$v", modVersionId));
        Execute(connection, tx, "DELETE FROM Dependencies WHERE mod_version_id = $v;", ("$v", modVersionId));
        Execute(connection, tx, """
            DELETE FROM ProfileMods WHERE mod_version_id = $v
               AND profile_id IN (SELECT id FROM Profiles WHERE installation_id = $i);
            """, ("$v", modVersionId), ("$i", installationId));
        if (!Discard(connection, tx, modVersionId))
        {
            throw new InvalidOperationException("This mod still has files in the game folder. Disable it first.");
        }

        tx.Commit();
        return snapshot with { Files = files, Source = source, VersionLabel = versionLabel, Evidence = evidence };
    }

    public void RestoreDetails(long installationId, long modVersionId, UninstalledSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        using var connection = database.Open();
        using var tx = connection.BeginTransaction();
        if (snapshot.SortOrder is { } order)
        {
            Execute(connection, tx, """
                UPDATE ProfileMods SET sort_order = $o
                 WHERE mod_version_id = $v AND profile_id IN (SELECT id FROM Profiles WHERE installation_id = $i AND is_active = 1);
                """, ("$o", order), ("$v", modVersionId), ("$i", installationId));
        }

        foreach (var note in snapshot.Evidence ?? [])
        {
            Execute(connection, tx, """
                INSERT INTO CompatibilityEvidence (mod_version_id, installation_id, game_build, state, source, recorded_utc, invalidated_utc)
                VALUES ($v, $i, $b, $s, $src, $at, $inv);
                """, ("$v", modVersionId), ("$i", installationId), ("$b", note.GameBuild), ("$s", note.State), ("$src", note.Source),
                ("$at", note.RecordedUtc), ("$inv", note.InvalidatedUtc));
        }

        tx.Commit();
    }

    /// <summary>The installation's active profile, created as "Default" if the installation has no profile yet.</summary>
    internal static long EnsureActiveProfile(SqliteConnection connection, SqliteTransaction tx, long installationId, string now)
    {
        var active = Scalar(connection, tx, "SELECT id FROM Profiles WHERE installation_id = $i AND is_active = 1;", ("$i", installationId));
        if (active is not null)
        {
            return Id(active);
        }

        var existing = Scalar(connection, tx, "SELECT id FROM Profiles WHERE installation_id = $i ORDER BY id LIMIT 1;", ("$i", installationId));
        if (existing is not null)
        {
            Execute(connection, tx, "UPDATE Profiles SET is_active = 1 WHERE id = $p;", ("$p", existing));
            return Id(existing);
        }

        return Id(Scalar(connection, tx, "INSERT INTO Profiles (installation_id, name, created_utc, is_active) VALUES ($i, $n, $now, 1) RETURNING id;",
            ("$i", installationId), ("$n", DefaultProfileName), ("$now", now)));
    }

    /// <summary>Deletes a version that has no profile entry and owns no files; true if it is gone. Returns false (and changes nothing) otherwise.</summary>
    private static bool Discard(SqliteConnection connection, SqliteTransaction tx, long versionId)
    {
        var modId = Scalar(connection, tx, "SELECT mod_id FROM ModVersions WHERE id = $v;", ("$v", versionId));
        if (modId is null)
        {
            return true; // already gone: discarding is idempotent
        }

        var blocked = Id(Scalar(connection, tx, """
            SELECT (SELECT COUNT(*) FROM ProfileMods WHERE mod_version_id = $v)
                 + (SELECT COUNT(*) FROM FileOwners o JOIN ModFiles f ON f.id = o.mod_file_id WHERE f.mod_version_id = $v)
                 + (SELECT COUNT(*) FROM CompatibilityEvidence WHERE mod_version_id = $v)
                 + (SELECT COUNT(*) FROM Dependencies WHERE mod_version_id = $v)
                 + (SELECT COUNT(*) FROM ProviderLinks WHERE mod_version_id = $v);
            """, ("$v", versionId)));
        if (blocked > 0)
        {
            return false;
        }

        Execute(connection, tx, "DELETE FROM ModFiles WHERE mod_version_id = $v;", ("$v", versionId));
        Execute(connection, tx, "DELETE FROM ModVersions WHERE id = $v;", ("$v", versionId));
        Execute(connection, tx, """
            DELETE FROM Mods WHERE id = $m
               AND NOT EXISTS (SELECT 1 FROM ModVersions WHERE mod_id = $m)
               AND NOT EXISTS (SELECT 1 FROM Dependencies WHERE depends_on_mod_id = $m);
            """, ("$m", modId));
        return true;
    }

    private string Now() => Timestamp(_time.GetUtcNow());
}
