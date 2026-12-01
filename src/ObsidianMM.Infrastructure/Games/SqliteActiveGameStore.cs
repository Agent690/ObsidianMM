using System.Globalization;
using ObsidianMM.Core.Games;
using ObsidianMM.Infrastructure.Database;

namespace ObsidianMM.Infrastructure.Games;

/// <summary>The chosen game, kept in the Settings table under <c>games.active_installation</c>.</summary>
public sealed class SqliteActiveGameStore(ObsidianDatabase database, TimeProvider? time = null) : IActiveGameStore
{
    private const string Key = "games.active_installation";
    private readonly TimeProvider _time = time ?? TimeProvider.System;

    public long? ActiveInstallationId
    {
        get
        {
            using var connection = database.Open();
            using var command = connection.CreateCommand();
            command.CommandText = "SELECT value FROM Settings WHERE key = $k;";
            command.Parameters.AddWithValue("$k", Key);
            return long.TryParse(command.ExecuteScalar() as string, NumberStyles.None, CultureInfo.InvariantCulture, out var id) ? id : null;
        }

        set
        {
            using var connection = database.Open();
            using var command = connection.CreateCommand();
            if (value is null)
            {
                command.CommandText = "DELETE FROM Settings WHERE key = $k;";
                command.Parameters.AddWithValue("$k", Key);
            }
            else
            {
                command.CommandText = """
                    INSERT INTO Settings (key, value, updated_utc) VALUES ($k, $v, $now)
                    ON CONFLICT (key) DO UPDATE SET value = excluded.value, updated_utc = excluded.updated_utc;
                    """;
                command.Parameters.AddWithValue("$k", Key);
                command.Parameters.AddWithValue("$v", value.Value.ToString(CultureInfo.InvariantCulture));
                command.Parameters.AddWithValue("$now", _time.GetUtcNow().ToString("O", CultureInfo.InvariantCulture));
            }

            command.ExecuteNonQuery();
        }
    }
}
