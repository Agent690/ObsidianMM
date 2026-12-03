using ObsidianMM.Core.Installation;
using ObsidianMM.Infrastructure.Database;

namespace ObsidianMM.Infrastructure.Installation;

/// <summary>
/// Keeps each game's My Mods filter and sort in the Settings table (<see cref="SettingKeys.ModListViewPrefix"/> plus the
/// installation id), as "filter;sort". Display only; nothing else reads it.
/// </summary>
public sealed class SqliteModListViewStore(ObsidianDatabase database, TimeProvider? time = null) : IModListViewStore
{
    private readonly SettingsTable _settings = new(database, time);

    public ModListView? Load(long installationId) =>
        _settings.Get(Key(installationId))?.Split(';') is [var filter, var sort] ? new ModListView(filter, sort) : null;

    public void Save(long installationId, ModListView view)
    {
        ArgumentNullException.ThrowIfNull(view);
        _settings.Set(Key(installationId), view.Filter + ";" + view.Sort);
    }

    private static string Key(long installationId) =>
        SettingKeys.ModListViewPrefix + installationId.ToString(System.Globalization.CultureInfo.InvariantCulture);
}
