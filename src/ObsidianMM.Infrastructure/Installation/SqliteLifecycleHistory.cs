using System.Globalization;
using System.Text.Json;
using ObsidianMM.Core.Lifecycle;
using ObsidianMM.Infrastructure.Database;

namespace ObsidianMM.Infrastructure.Installation;

/// <summary>
/// Undo history (LifecycleHistory table) and Vanilla Mode state (Settings table). Payloads are JSON written only by
/// ObsidianMM; anything unreadable is treated as "nothing to undo" rather than guessed at.
/// </summary>
public sealed class SqliteLifecycleHistory(ObsidianDatabase database, TimeProvider? time = null) : ILifecycleHistory
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly TimeProvider _time = time ?? TimeProvider.System;

    public long Record(long installationId, HistoryKind kind, IReadOnlyList<long> modVersionIds, IReadOnlyList<UninstalledSnapshot>? snapshots = null)
    {
        ArgumentNullException.ThrowIfNull(modVersionIds);
        var payload = JsonSerializer.Serialize(new Payload(modVersionIds.ToList(), snapshots?.ToList() ?? []), Json);
        using var connection = database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO LifecycleHistory (installation_id, kind, payload, created_utc)
            VALUES ($i, $k, $p, $now) RETURNING id;
            """;
        command.Parameters.AddWithValue("$i", installationId);
        command.Parameters.AddWithValue("$k", KindName(kind));
        command.Parameters.AddWithValue("$p", payload);
        command.Parameters.AddWithValue("$now", _time.GetUtcNow().ToString("O", CultureInfo.InvariantCulture));
        return Convert.ToInt64(command.ExecuteScalar(), CultureInfo.InvariantCulture);
    }

    public HistoryEntry? LastUndoable(long installationId)
    {
        using var connection = database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT id, kind, payload, created_utc FROM LifecycleHistory
             WHERE installation_id = $i AND undone_utc IS NULL
             ORDER BY id DESC LIMIT 1;
            """;
        command.Parameters.AddWithValue("$i", installationId);
        using var reader = command.ExecuteReader();
        if (!reader.Read())
        {
            return null;
        }

        Payload? payload;
        try
        {
            payload = JsonSerializer.Deserialize<Payload>(reader.GetString(2), Json);
        }
        catch (JsonException)
        {
            return null;
        }

        var kind = ParseKind(reader.GetString(1));
        if (payload is null || kind is null)
        {
            return null;
        }

        return new HistoryEntry(reader.GetInt64(0), installationId, kind.Value, payload.ModVersionIds ?? [], payload.Snapshots ?? [],
            DateTimeOffset.Parse(reader.GetString(3), CultureInfo.InvariantCulture));
    }

    public void MarkUndone(long entryId)
    {
        using var connection = database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "UPDATE LifecycleHistory SET undone_utc = $now WHERE id = $id AND undone_utc IS NULL;";
        command.Parameters.AddWithValue("$id", entryId);
        command.Parameters.AddWithValue("$now", _time.GetUtcNow().ToString("O", CultureInfo.InvariantCulture));
        command.ExecuteNonQuery();
    }

    public IReadOnlyList<long>? GetVanillaSet(long installationId)
    {
        using var connection = database.Open();
        if (SettingsTable.Get(connection, null, SettingKeys.VanillaSet(installationId)) is not { } value)
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<List<long>>(value, Json) ?? [];
        }
        catch (JsonException)
        {
            return []; // Damaged: Vanilla Mode stays on but nothing is re-enabled automatically.
        }
    }

    public void SetVanillaSet(long installationId, IReadOnlyList<long>? modVersionIds)
    {
        using var connection = database.Open();
        SettingsTable.Set(connection, null, SettingKeys.VanillaSet(installationId),
            modVersionIds is null ? null : JsonSerializer.Serialize(modVersionIds, Json), _time.GetUtcNow());
    }

    private static string KindName(HistoryKind kind) => kind switch
    {
        HistoryKind.Install => "install",
        HistoryKind.Enable => "enable",
        HistoryKind.Disable => "disable",
        HistoryKind.Uninstall => "uninstall",
        HistoryKind.VanillaOn => "vanilla_on",
        HistoryKind.VanillaOff => "vanilla_off",
        HistoryKind.Switch => "switch",
        HistoryKind.Profile => "profile",
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };

    private static HistoryKind? ParseKind(string name) => name switch
    {
        "install" => HistoryKind.Install,
        "enable" => HistoryKind.Enable,
        "disable" => HistoryKind.Disable,
        "uninstall" => HistoryKind.Uninstall,
        "vanilla_on" => HistoryKind.VanillaOn,
        "vanilla_off" => HistoryKind.VanillaOff,
        "switch" => HistoryKind.Switch,
        "profile" => HistoryKind.Profile,
        _ => null,
    };

    private sealed record Payload(List<long>? ModVersionIds, List<UninstalledSnapshot>? Snapshots);
}
