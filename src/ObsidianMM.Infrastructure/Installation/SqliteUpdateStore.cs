using System.Globalization;
using ObsidianMM.Core.Updates;
using ObsidianMM.Infrastructure.Database;

namespace ObsidianMM.Infrastructure.Installation;

/// <summary>
/// Provider links (ProviderLinks), pins (ModVersions.pinned), compatibility evidence (CompatibilityEvidence) and the
/// update-check setting (Settings). One provider file maps to the newest version registered from it.
/// </summary>
public sealed class SqliteUpdateStore(ObsidianDatabase database, TimeProvider? time = null) : IProviderLinkStore, ICompatibilityStore, IUpdateSettingsStore
{
    private readonly TimeProvider _time = time ?? TimeProvider.System;
    private readonly SettingsTable _settings = new(database, time);

    // ───────────────────────────── Links and pins ─────────────────────────────

    public (ProviderFileRef File, string? VersionLabel)? ForArchive(string archiveSha256)
    {
        using var connection = database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT target_key, version_label FROM DownloadJobs
             WHERE archive_sha256 = $s AND state = 'completed' AND target_key IS NOT NULL
             ORDER BY id DESC LIMIT 1;
            """;
        command.Parameters.AddWithValue("$s", archiveSha256);
        using var reader = command.ExecuteReader();
        if (!reader.Read() || ProviderFileRef.FromKey(reader.GetString(0)) is not { } file)
        {
            return null;
        }

        return (file, reader.IsDBNull(1) ? null : reader.GetString(1));
    }

    public void Link(long modVersionId, ProviderFileRef file, string? versionLabel)
    {
        ArgumentNullException.ThrowIfNull(file);
        using var connection = database.Open();
        using var tx = connection.BeginTransaction();
        using (var link = connection.CreateCommand())
        {
            link.Transaction = tx;
            link.CommandText = """
                INSERT INTO ProviderLinks (provider, provider_game_id, provider_mod_id, provider_file_id, mod_version_id, archive_id)
                VALUES ($p, $g, $m, $f, $v, (SELECT archive_id FROM ModVersions WHERE id = $v))
                ON CONFLICT (provider, provider_game_id, provider_mod_id, provider_file_id)
                DO UPDATE SET mod_version_id = excluded.mod_version_id, archive_id = excluded.archive_id;
                """;
            link.Parameters.AddWithValue("$p", file.Provider);
            link.Parameters.AddWithValue("$g", file.GameDomain);
            link.Parameters.AddWithValue("$m", file.ModId.ToString(CultureInfo.InvariantCulture));
            link.Parameters.AddWithValue("$f", file.FileId.ToString(CultureInfo.InvariantCulture));
            link.Parameters.AddWithValue("$v", modVersionId);
            link.ExecuteNonQuery();
        }

        if (versionLabel is not null)
        {
            using var label = connection.CreateCommand();
            label.Transaction = tx;
            label.CommandText = "UPDATE ModVersions SET version_label = $l WHERE id = $v;";
            label.Parameters.AddWithValue("$l", versionLabel.Length > 64 ? versionLabel[..64] : versionLabel);
            label.Parameters.AddWithValue("$v", modVersionId);
            label.ExecuteNonQuery();
        }

        tx.Commit();
    }

    public ProviderFileRef? ForVersion(long modVersionId)
    {
        using var connection = database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT provider, provider_game_id, provider_mod_id, provider_file_id FROM ProviderLinks
             WHERE mod_version_id = $v ORDER BY id DESC LIMIT 1;
            """;
        command.Parameters.AddWithValue("$v", modVersionId);
        using var reader = command.ExecuteReader();
        return reader.Read() ? Ref(reader.GetString(0), reader.GetString(1), reader.GetString(2), reader.GetString(3)) : null;
    }

    public IReadOnlyList<LinkedVersion> ListLinked(long installationId)
    {
        using var connection = database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT m.id, v.id, m.name, pm.enabled, v.pinned, v.version_label,
                   l.provider, l.provider_game_id, l.provider_mod_id, l.provider_file_id
              FROM Profiles p
              JOIN ProfileMods pm ON pm.profile_id = p.id
              JOIN ModVersions v ON v.id = pm.mod_version_id
              JOIN Mods m ON m.id = v.mod_id
              JOIN ProviderLinks l ON l.mod_version_id = v.id
             WHERE p.installation_id = $i AND p.is_active = 1
             ORDER BY m.id, v.id;
            """;
        command.Parameters.AddWithValue("$i", installationId);
        using var reader = command.ExecuteReader();
        var list = new List<LinkedVersion>();
        while (reader.Read())
        {
            if (Ref(reader.GetString(6), reader.GetString(7), reader.GetString(8), reader.GetString(9)) is { } source)
            {
                list.Add(new LinkedVersion(reader.GetInt64(0), reader.GetInt64(1), reader.GetString(2), reader.GetInt64(3) == 1,
                    reader.GetInt64(4) == 1, reader.IsDBNull(5) ? null : reader.GetString(5), source));
            }
        }

        return list;
    }

    public void SetPinned(long modVersionId, bool pinned)
    {
        using var connection = database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "UPDATE ModVersions SET pinned = $p WHERE id = $v;";
        command.Parameters.AddWithValue("$p", pinned ? 1 : 0);
        command.Parameters.AddWithValue("$v", modVersionId);
        if (command.ExecuteNonQuery() != 1)
        {
            throw new InvalidOperationException("Unknown mod version.");
        }
    }

    // ───────────────────────────── Compatibility ─────────────────────────────

    public void Record(long modVersionId, long installationId, string? gameBuild, CompatibilityState state, string source)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(source);
        using var connection = database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO CompatibilityEvidence (mod_version_id, installation_id, game_build, state, source, recorded_utc)
            VALUES ($v, $i, $b, $s, $src, $now);
            """;
        command.Parameters.AddWithValue("$v", modVersionId);
        command.Parameters.AddWithValue("$i", installationId);
        command.Parameters.AddWithValue("$b", (object?)gameBuild ?? DBNull.Value);
        command.Parameters.AddWithValue("$s", StateName(state));
        command.Parameters.AddWithValue("$src", source);
        command.Parameters.AddWithValue("$now", Format(_time.GetUtcNow()));
        command.ExecuteNonQuery();
    }

    public IReadOnlyList<ConfirmedVersion> ListForBuild(long installationId, string gameBuild)
    {
        using var connection = database.Open();
        using var command = connection.CreateCommand();
        // Uninstalling a version deletes its notes (SqliteModRepository.RemoveInstalled), so this covers versions still in My Mods.
        command.CommandText = """
            SELECT e.mod_version_id, m.name, v.version_label, e.state
              FROM CompatibilityEvidence e
              JOIN ModVersions v ON v.id = e.mod_version_id
              JOIN Mods m ON m.id = v.mod_id
             WHERE e.installation_id = $i AND e.game_build = $b
               AND e.id = (SELECT MAX(id) FROM CompatibilityEvidence x
                            WHERE x.mod_version_id = e.mod_version_id AND x.installation_id = $i AND x.game_build = $b)
             ORDER BY e.id;
            """;
        command.Parameters.AddWithValue("$i", installationId);
        command.Parameters.AddWithValue("$b", gameBuild);
        using var reader = command.ExecuteReader();
        var list = new List<ConfirmedVersion>();
        while (reader.Read())
        {
            list.Add(new ConfirmedVersion(reader.GetInt64(0), reader.GetString(1), reader.IsDBNull(2) ? null : reader.GetString(2), ParseState(reader.GetString(3))));
        }

        return list;
    }

    public IReadOnlyList<CompatibilityRecord> ListLatest(long installationId)
    {
        using var connection = database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT e.mod_version_id, e.game_build, e.state, e.source, e.recorded_utc, e.invalidated_utc
              FROM CompatibilityEvidence e
             WHERE e.installation_id = $i
               AND e.id = (SELECT MAX(id) FROM CompatibilityEvidence x WHERE x.mod_version_id = e.mod_version_id AND x.installation_id = $i);
            """;
        command.Parameters.AddWithValue("$i", installationId);
        using var reader = command.ExecuteReader();
        var list = new List<CompatibilityRecord>();
        while (reader.Read())
        {
            list.Add(new CompatibilityRecord(reader.GetInt64(0), reader.IsDBNull(1) ? null : reader.GetString(1), ParseState(reader.GetString(2)),
                reader.GetString(3), Parse(reader.GetString(4)), !reader.IsDBNull(5)));
        }

        return list;
    }

    public int InvalidateOtherBuilds(long installationId, string? currentBuild)
    {
        // An unknown build is not an observation: nothing changes. A note whose own build is unknown was never tied to a
        // build, so a build change can't make it out of date; it is kept as it is (and never confirms anything).
        if (!CompatibilityEvidence.IsKnownBuild(currentBuild))
        {
            return 0;
        }

        using var connection = database.Open();
        connection.CreateFunction<string?, bool>("known_compatibility_build", CompatibilityEvidence.IsKnownBuild, isDeterministic: true);
        using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE CompatibilityEvidence SET invalidated_utc = $now
             WHERE installation_id = $i AND invalidated_utc IS NULL
               AND known_compatibility_build(game_build) AND game_build <> $b;
            """;
        command.Parameters.AddWithValue("$i", installationId);
        command.Parameters.AddWithValue("$b", currentBuild);
        command.Parameters.AddWithValue("$now", Format(_time.GetUtcNow()));
        return command.ExecuteNonQuery();
    }

    // ───────────────────────────── Settings ─────────────────────────────

    public bool AutomaticChecks
    {
        get => _settings.Get(SettingKeys.AutomaticUpdateChecks) == "1";
        set => _settings.Set(SettingKeys.AutomaticUpdateChecks, value ? "1" : "0");
    }

    public DateTimeOffset? LastCheckedUtc
    {
        get => _settings.Get(SettingKeys.UpdatesLastChecked) is { } v && DateTimeOffset.TryParse(v, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var d) ? d : null;
        set => _settings.Set(SettingKeys.UpdatesLastChecked, value is { } t ? Sql.Timestamp(t) : null);
    }

    private static ProviderFileRef? Ref(string provider, string game, string mod, string file) =>
        long.TryParse(mod, NumberStyles.None, CultureInfo.InvariantCulture, out var m) && long.TryParse(file, NumberStyles.None, CultureInfo.InvariantCulture, out var f)
            ? new ProviderFileRef(provider, game, m, f)
            : null;

    private static string StateName(CompatibilityState state) => state switch
    {
        CompatibilityState.Tested => "tested",
        CompatibilityState.Incompatible => "incompatible",
        CompatibilityState.ReviewRequired => "review_required",
        _ => "unknown",
    };

    private static CompatibilityState ParseState(string state) => state switch
    {
        "tested" => CompatibilityState.Tested,
        "incompatible" => CompatibilityState.Incompatible,
        "review_required" => CompatibilityState.ReviewRequired,
        _ => CompatibilityState.Unknown,
    };

    private static string Format(DateTimeOffset value) => value.ToString("O", CultureInfo.InvariantCulture);

    private static DateTimeOffset Parse(string value) => DateTimeOffset.Parse(value, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);
}
