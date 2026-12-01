using System.Globalization;
using ObsidianMM.Core.Games;
using ObsidianMM.Infrastructure.Database;

namespace ObsidianMM.Infrastructure.Games;

/// <summary>The chosen game, kept in the Settings table (<see cref="SettingKeys.ActiveInstallation"/>).</summary>
public sealed class SqliteActiveGameStore(ObsidianDatabase database, TimeProvider? time = null) : IActiveGameStore
{
    private readonly SettingsTable _settings = new(database, time);

    public long? ActiveInstallationId
    {
        get => long.TryParse(_settings.Get(SettingKeys.ActiveInstallation), NumberStyles.None, CultureInfo.InvariantCulture, out var id) ? id : null;
        set => _settings.Set(SettingKeys.ActiveInstallation, value?.ToString(CultureInfo.InvariantCulture));
    }
}
