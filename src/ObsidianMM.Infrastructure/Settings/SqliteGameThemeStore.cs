using ObsidianMM.Core.Appearance;
using ObsidianMM.Infrastructure.Database;

namespace ObsidianMM.Infrastructure.Settings;

/// <summary>
/// Keeps the theme chosen for one game in the Settings table (<see cref="SettingKeys.GameThemePrefix"/> plus the game id).
/// Appearance only; nothing else reads it.
/// </summary>
public sealed class SqliteGameThemeStore(ObsidianDatabase database, TimeProvider? time = null) : IGameThemeStore
{
    private readonly SettingsTable _settings = new(database, time);

    public string? Load(string gameId) => _settings.Get(Key(gameId)) is { Length: > 0 } id ? id : null;

    public void Save(string gameId, string? themeId) => _settings.Set(Key(gameId), themeId);

    private static string Key(string gameId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(gameId);
        return SettingKeys.GameThemePrefix + gameId;
    }
}
