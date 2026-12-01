using System.Globalization;
using Microsoft.Data.Sqlite;
using ObsidianMM.Core.Classification;
using ObsidianMM.Core.Installation;
using ObsidianMM.Infrastructure.Database;

namespace ObsidianMM.Infrastructure.Installation;

/// <summary>
/// Install mode and security profile (Settings table) and Smart Auto rules (AutomationRules table).
/// Unknown or damaged values fall back to the safest defaults. Revoked rules are kept for the record.
/// </summary>
public sealed class SqliteInstallSettingsStore(ObsidianDatabase database, TimeProvider? time = null) : IInstallSettingsStore
{
    private readonly TimeProvider _time = time ?? TimeProvider.System;

    public InstallSettings Load()
    {
        using var connection = database.Open();
        var settings = InstallSettings.Default;
        if (Enum.TryParse<InstallMode>(SettingsTable.Get(connection, null, SettingKeys.InstallMode), out var mode) && Enum.IsDefined(mode))
        {
            settings = settings with { Mode = mode };
        }

        if (Enum.TryParse<SecurityProfile>(SettingsTable.Get(connection, null, SettingKeys.InstallSecurity), out var security) && Enum.IsDefined(security))
        {
            settings = settings with { Security = security };
        }

        return settings;
    }

    public void Save(InstallSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        using var connection = database.Open();
        using var tx = connection.BeginTransaction();
        var now = _time.GetUtcNow();
        SettingsTable.Set(connection, tx, SettingKeys.InstallMode, settings.Mode.ToString(), now);
        SettingsTable.Set(connection, tx, SettingKeys.InstallSecurity, settings.Security.ToString(), now);
        tx.Commit();
    }

    public AutomationRule? GetRule(long installationId)
    {
        using var connection = database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT id, package_class, policy_revision, enabled FROM AutomationRules
             WHERE installation_id = $i AND revoked_utc IS NULL
             ORDER BY id DESC LIMIT 1;
            """;
        command.Parameters.AddWithValue("$i", installationId);
        using var reader = command.ExecuteReader();
        if (!reader.Read())
        {
            return null;
        }

        var kinds = reader.GetString(1)
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(k => Enum.TryParse<PackageKind>(k, out var kind) && Enum.IsDefined(kind) ? kind : PackageKind.Unknown)
            .Where(k => k != PackageKind.Unknown)
            .ToList();
        return new AutomationRule(reader.GetInt64(0), installationId, kinds, reader.GetInt32(2), reader.GetInt64(3) == 1);
    }

    public AutomationRule EnableSmartAuto(long installationId, IReadOnlyList<PackageKind> kinds)
    {
        ArgumentNullException.ThrowIfNull(kinds);
        var allowed = kinds.Distinct().Where(InstallPolicy.AutomatablePackageKinds.Contains).ToList();
        if (allowed.Count == 0 || allowed.Count != kinds.Distinct().Count())
        {
            throw new ArgumentException("Smart Auto only covers PAK and IoStore mods.", nameof(kinds));
        }

        using var connection = database.Open();
        using var tx = connection.BeginTransaction();
        Revoke(connection, tx, installationId);

        using var insert = connection.CreateCommand();
        insert.Transaction = tx;
        insert.CommandText = """
            INSERT INTO AutomationRules (installation_id, package_class, policy_revision, enabled, created_utc)
            VALUES ($i, $k, $r, 1, $now) RETURNING id;
            """;
        insert.Parameters.AddWithValue("$i", installationId);
        insert.Parameters.AddWithValue("$k", string.Join(',', allowed));
        insert.Parameters.AddWithValue("$r", InstallPolicy.RulesVersion);
        insert.Parameters.AddWithValue("$now", Now());
        var id = Convert.ToInt64(insert.ExecuteScalar(), CultureInfo.InvariantCulture);
        tx.Commit();
        return new AutomationRule(id, installationId, allowed, InstallPolicy.RulesVersion, true);
    }

    public void RevokeSmartAuto(long installationId)
    {
        using var connection = database.Open();
        using var tx = connection.BeginTransaction();
        Revoke(connection, tx, installationId);
        tx.Commit();
    }

    private void Revoke(SqliteConnection connection, SqliteTransaction tx, long installationId)
    {
        using var command = connection.CreateCommand();
        command.Transaction = tx;
        command.CommandText = "UPDATE AutomationRules SET enabled = 0, revoked_utc = $now WHERE installation_id = $i AND revoked_utc IS NULL;";
        command.Parameters.AddWithValue("$i", installationId);
        command.Parameters.AddWithValue("$now", Now());
        command.ExecuteNonQuery();
    }

    private string Now() => _time.GetUtcNow().ToString("O", CultureInfo.InvariantCulture);
}
