using System.Globalization;
using ObsidianMM.Core.Profiles;
using ObsidianMM.Infrastructure.Database;
using static ObsidianMM.Infrastructure.Database.Sql;

namespace ObsidianMM.Infrastructure.Installation;

/// <summary>
/// Profiles (Profiles, ProfileMods), Last Known Good (RestorePoints, RestorePointMods) and declared relationships between
/// mods (Dependencies). The active profile's rows are the live state; <see cref="SqliteModRepository"/> keeps them in step.
/// </summary>
public sealed class SqliteProfileStore(ObsidianDatabase database, TimeProvider? time = null) : IProfileStore, IModRelationStore
{
    public const int MaxNameLength = 60;
    public const int MaxProfiles = 50;

    private readonly TimeProvider _time = time ?? TimeProvider.System;

    // ───────────────────────────── Profiles ─────────────────────────────

    public IReadOnlyList<ModProfile> List(long installationId)
    {
        using var connection = database.Open();
        using (var tx = connection.BeginTransaction())
        {
            SqliteModRepository.EnsureActiveProfile(connection, tx, installationId, Now());
            tx.Commit();
        }

        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT p.id, p.name, p.is_test, p.is_active, p.return_profile_id,
                   (SELECT COUNT(*) FROM ProfileMods pm WHERE pm.profile_id = p.id AND pm.enabled = 1),
                   (SELECT COUNT(*) FROM ProfileMods pm WHERE pm.profile_id = p.id)
              FROM Profiles p WHERE p.installation_id = $i ORDER BY p.id;
            """;
        command.Parameters.AddWithValue("$i", installationId);
        using var reader = command.ExecuteReader();
        var list = new List<ModProfile>();
        while (reader.Read())
        {
            list.Add(new ModProfile(reader.GetInt64(0), installationId, reader.GetString(1), reader.GetInt64(2) == 1, reader.GetInt64(3) == 1,
                reader.IsDBNull(4) ? null : reader.GetInt64(4), reader.GetInt32(5), reader.GetInt32(6)));
        }

        return list;
    }

    public ModProfile GetActive(long installationId) => List(installationId).Single(p => p.IsActive);

    public ModProfile Create(long installationId, string name, bool isTest, bool copyActive)
    {
        var clean = CleanName(name);
        using var connection = database.Open();
        using var tx = connection.BeginTransaction();
        var active = SqliteModRepository.EnsureActiveProfile(connection, tx, installationId, Now());
        if (Id(Scalar(connection, tx, "SELECT COUNT(*) FROM Profiles WHERE installation_id = $i;", ("$i", installationId))) >= MaxProfiles)
        {
            throw new InvalidOperationException($"A game can have at most {MaxProfiles} profiles.");
        }

        if (Scalar(connection, tx, "SELECT id FROM Profiles WHERE installation_id = $i AND name = $n;", ("$i", installationId), ("$n", clean)) is not null)
        {
            throw new InvalidOperationException($"There is already a profile called \"{clean}\".");
        }

        var id = Id(Scalar(connection, tx, """
            INSERT INTO Profiles (installation_id, name, is_test, created_utc, is_active) VALUES ($i, $n, $t, $now, 0) RETURNING id;
            """, ("$i", installationId), ("$n", clean), ("$t", isTest ? 1 : 0), ("$now", Now())));
        Execute(connection, tx, $"""
            INSERT INTO ProfileMods (profile_id, mod_version_id, enabled, sort_order)
            SELECT $p, mod_version_id, {(copyActive ? "enabled" : "0")}, sort_order FROM ProfileMods WHERE profile_id = $a;
            """, ("$p", id), ("$a", active));
        tx.Commit();
        return List(installationId).Single(p => p.Id == id);
    }

    public void Rename(long profileId, string name)
    {
        var clean = CleanName(name);
        using var connection = database.Open();
        using var tx = connection.BeginTransaction();
        var installation = Scalar(connection, tx, "SELECT installation_id FROM Profiles WHERE id = $p;", ("$p", profileId))
            ?? throw new InvalidOperationException("This profile no longer exists.");
        if (Scalar(connection, tx, "SELECT id FROM Profiles WHERE installation_id = $i AND name = $n AND id <> $p;",
            ("$i", installation), ("$n", clean), ("$p", profileId)) is not null)
        {
            throw new InvalidOperationException($"There is already a profile called \"{clean}\".");
        }

        Execute(connection, tx, "UPDATE Profiles SET name = $n WHERE id = $p;", ("$n", clean), ("$p", profileId));
        tx.Commit();
    }

    public void Delete(long profileId)
    {
        using var connection = database.Open();
        using var tx = connection.BeginTransaction();
        using (var command = connection.CreateCommand())
        {
            command.Transaction = tx;
            command.CommandText = "SELECT is_active, installation_id FROM Profiles WHERE id = $p;";
            command.Parameters.AddWithValue("$p", profileId);
            using var reader = command.ExecuteReader();
            if (!reader.Read())
            {
                return;
            }

            if (reader.GetInt64(0) == 1)
            {
                throw new InvalidOperationException("The active profile cannot be deleted. Switch to another profile first.");
            }
        }

        Execute(connection, tx, "UPDATE Profiles SET return_profile_id = NULL WHERE return_profile_id = $p;", ("$p", profileId));
        Execute(connection, tx, "UPDATE RestorePoints SET profile_id = NULL WHERE profile_id = $p;", ("$p", profileId));
        Execute(connection, tx, "DELETE FROM ProfileMods WHERE profile_id = $p;", ("$p", profileId));
        Execute(connection, tx, "DELETE FROM Profiles WHERE id = $p;", ("$p", profileId));
        tx.Commit();
    }

    public IReadOnlyDictionary<long, bool> GetStates(long profileId)
    {
        using var connection = database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT mod_version_id, enabled FROM ProfileMods WHERE profile_id = $p;";
        command.Parameters.AddWithValue("$p", profileId);
        using var reader = command.ExecuteReader();
        var states = new Dictionary<long, bool>();
        while (reader.Read())
        {
            states[reader.GetInt64(0)] = reader.GetInt64(1) == 1;
        }

        return states;
    }

    public void SetWanted(long profileId, long modVersionId, bool enabled)
    {
        using var connection = database.Open();
        using var tx = connection.BeginTransaction();
        if (Scalar(connection, tx, "SELECT is_active FROM Profiles WHERE id = $p;", ("$p", profileId)) is not { } active)
        {
            throw new InvalidOperationException("This profile no longer exists.");
        }

        if (Id(active) == 1)
        {
            throw new InvalidOperationException("Change the active profile on My Mods, so the game folder is changed with a preview.");
        }

        Execute(connection, tx, "UPDATE ProfileMods SET enabled = $e WHERE profile_id = $p AND mod_version_id = $v;",
            ("$e", enabled ? 1 : 0), ("$p", profileId), ("$v", modVersionId));
        tx.Commit();
    }

    public void CompleteSwitch(long installationId, long fromProfileId, long toProfileId, IReadOnlyDictionary<long, bool> fromWanted,
        IReadOnlyDictionary<long, bool> actual, long? returnProfileId)
    {
        ArgumentNullException.ThrowIfNull(fromWanted);
        ArgumentNullException.ThrowIfNull(actual);
        using var connection = database.Open();
        using var tx = connection.BeginTransaction();
        foreach (var (version, enabled) in fromWanted)
        {
            Execute(connection, tx, "UPDATE ProfileMods SET enabled = $e WHERE profile_id = $p AND mod_version_id = $v;",
                ("$e", enabled ? 1 : 0), ("$p", fromProfileId), ("$v", version));
        }

        foreach (var (version, enabled) in actual)
        {
            Execute(connection, tx, "UPDATE ProfileMods SET enabled = $e WHERE profile_id = $p AND mod_version_id = $v;",
                ("$e", enabled ? 1 : 0), ("$p", toProfileId), ("$v", version));
        }

        Execute(connection, tx, "UPDATE Profiles SET is_active = 0, return_profile_id = NULL WHERE installation_id = $i;", ("$i", installationId));
        Execute(connection, tx, "UPDATE Profiles SET is_active = 1, return_profile_id = $r WHERE id = $p AND installation_id = $i;",
            ("$p", toProfileId), ("$i", installationId), ("$r", (object?)returnProfileId ?? DBNull.Value));
        tx.Commit();
    }

    // ───────────────────────────── Last Known Good ─────────────────────────────

    public RestorePoint MarkLastKnownGood(long installationId, string label)
    {
        using var connection = database.Open();
        using var tx = connection.BeginTransaction();
        var active = SqliteModRepository.EnsureActiveProfile(connection, tx, installationId, Now());
        Execute(connection, tx, "UPDATE RestorePoints SET last_known_good = 0 WHERE installation_id = $i;", ("$i", installationId));
        var id = Id(Scalar(connection, tx, """
            INSERT INTO RestorePoints (installation_id, profile_id, label, last_known_good, created_utc, confirmed_utc)
            VALUES ($i, $p, $l, 1, $now, $now) RETURNING id;
            """, ("$i", installationId), ("$p", active), ("$l", CleanName(label)), ("$now", Now())));
        Execute(connection, tx, """
            INSERT INTO RestorePointMods (restore_point_id, mod_version_id, mod_name, enabled, archive_sha256)
            SELECT $r, pm.mod_version_id, m.name, pm.enabled, a.sha256
              FROM ProfileMods pm
              JOIN ModVersions v ON v.id = pm.mod_version_id
              JOIN Mods m ON m.id = v.mod_id
              JOIN Archives a ON a.id = v.archive_id
             WHERE pm.profile_id = $p AND m.name <> 'ObsidianMM verification probe';
            """, ("$r", id), ("$p", active));
        tx.Commit();
        return GetLastKnownGood(installationId)!;
    }

    public RestorePoint? GetLastKnownGood(long installationId)
    {
        using var connection = database.Open();
        long id;
        string label;
        DateTimeOffset confirmed;
        string? profile;
        using (var command = connection.CreateCommand())
        {
            command.CommandText = """
                SELECT r.id, r.label, r.confirmed_utc, p.name FROM RestorePoints r LEFT JOIN Profiles p ON p.id = r.profile_id
                 WHERE r.installation_id = $i AND r.last_known_good = 1 AND r.confirmed_utc IS NOT NULL
                 ORDER BY r.id DESC LIMIT 1;
                """;
            command.Parameters.AddWithValue("$i", installationId);
            using var reader = command.ExecuteReader();
            if (!reader.Read())
            {
                return null;
            }

            (id, label, confirmed, profile) = (reader.GetInt64(0), reader.GetString(1),
                DateTimeOffset.Parse(reader.GetString(2), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind), reader.IsDBNull(3) ? null : reader.GetString(3));
        }

        using var mods = connection.CreateCommand();
        mods.CommandText = "SELECT mod_version_id, mod_name, enabled, archive_sha256 FROM RestorePointMods WHERE restore_point_id = $r ORDER BY mod_version_id;";
        mods.Parameters.AddWithValue("$r", id);
        using var modReader = mods.ExecuteReader();
        var list = new List<RestorePointMod>();
        while (modReader.Read())
        {
            list.Add(new RestorePointMod(modReader.GetInt64(0), modReader.GetString(1), modReader.GetInt64(2) == 1, modReader.GetString(3)));
        }

        return new RestorePoint(id, installationId, label, confirmed, profile, list);
    }

    // ───────────────────────────── Declared relationships (Dependencies) ─────────────────────────────

    IReadOnlyList<ModRelation> IModRelationStore.List(long installationId)
    {
        using var connection = database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT DISTINCT v.mod_id, d.depends_on_mod_id, d.kind
              FROM Dependencies d
              JOIN ModVersions v ON v.id = d.mod_version_id
             WHERE EXISTS (SELECT 1 FROM ProfileMods pm JOIN Profiles p ON p.id = pm.profile_id
                            WHERE p.installation_id = $i AND pm.mod_version_id = d.mod_version_id)
             ORDER BY v.mod_id, d.depends_on_mod_id;
            """;
        command.Parameters.AddWithValue("$i", installationId);
        using var reader = command.ExecuteReader();
        var list = new List<ModRelation>();
        while (reader.Read())
        {
            list.Add(new ModRelation(reader.GetInt64(0), reader.GetInt64(1), reader.GetString(2) == "requires" ? ModRelationKind.Requires : ModRelationKind.Incompatible));
        }

        return list;
    }

    public void Add(long installationId, long modId, long otherModId, ModRelationKind kind)
    {
        if (modId == otherModId)
        {
            throw new InvalidOperationException("A mod cannot depend on or conflict with itself.");
        }

        var existing = ((IModRelationStore)this).List(installationId);
        if (kind == ModRelationKind.Requires && ModGraph.CycleIfAdded(existing, modId, otherModId) is { } cycle)
        {
            throw new InvalidOperationException("This would make a cycle of requirements (" + string.Join(" → ", cycle.Select(Name)) + "), so it was not added.");
        }

        if (existing.Any(r => r.Kind != kind && Same(r, modId, otherModId)))
        {
            throw new InvalidOperationException("These two mods already have the opposite relationship. Remove it first.");
        }

        using var connection = database.Open();
        using var tx = connection.BeginTransaction();
        var anchor = Scalar(connection, tx, """
            SELECT v.id FROM ModVersions v JOIN ProfileMods pm ON pm.mod_version_id = v.id JOIN Profiles p ON p.id = pm.profile_id
             WHERE v.mod_id = $m AND p.installation_id = $i ORDER BY v.id DESC LIMIT 1;
            """, ("$m", modId), ("$i", installationId)) ?? throw new InvalidOperationException("This mod is not installed in this game.");
        Execute(connection, tx, """
            INSERT INTO Dependencies (mod_version_id, depends_on_mod_id, kind) VALUES ($v, $o, $k)
            ON CONFLICT (mod_version_id, depends_on_mod_id, kind) DO NOTHING;
            """, ("$v", anchor), ("$o", otherModId), ("$k", Kind(kind)));
        tx.Commit();

        string Name(long id)
        {
            using var c = database.Open();
            using var command = c.CreateCommand();
            command.CommandText = "SELECT name FROM Mods WHERE id = $m;";
            command.Parameters.AddWithValue("$m", id);
            return command.ExecuteScalar() as string ?? $"mod {id}";
        }
    }

    public void Remove(long installationId, long modId, long otherModId, ModRelationKind kind)
    {
        using var connection = database.Open();
        using var tx = connection.BeginTransaction();
        Execute(connection, tx, """
            DELETE FROM Dependencies
             WHERE depends_on_mod_id = $o AND kind = $k AND mod_version_id IN (SELECT id FROM ModVersions WHERE mod_id = $m);
            """, ("$o", otherModId), ("$k", Kind(kind)), ("$m", modId));
        if (kind == ModRelationKind.Incompatible)
        {
            Execute(connection, tx, """
                DELETE FROM Dependencies
                 WHERE depends_on_mod_id = $m AND kind = $k AND mod_version_id IN (SELECT id FROM ModVersions WHERE mod_id = $o);
                """, ("$o", otherModId), ("$k", Kind(kind)), ("$m", modId));
        }

        tx.Commit();
    }

    // ───────────────────────────── Helpers ─────────────────────────────

    private static bool Same(ModRelation r, long a, long b) => (r.ModId == a && r.OtherModId == b) || (r.ModId == b && r.OtherModId == a);

    private static string Kind(ModRelationKind kind) => kind == ModRelationKind.Requires ? "requires" : "incompatible";

    /// <summary>Trims, removes control characters and limits the length. Empty names are refused.</summary>
    public static string CleanName(string name)
    {
        var clean = new string((name ?? string.Empty).Where(c => !char.IsControl(c)).ToArray()).Trim();
        if (clean.Length == 0)
        {
            throw new InvalidOperationException("Give the profile a name.");
        }

        return clean.Length > MaxNameLength ? clean[..MaxNameLength].TrimEnd() : clean;
    }

    private string Now() => _time.GetUtcNow().ToString("O", CultureInfo.InvariantCulture);
}
