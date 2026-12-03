namespace ObsidianMM.Core.Appearance;

/// <summary>
/// The theme chosen for one game, by game id (the adapter id, such as "wukong"). A game without one uses the shared
/// theme in <see cref="AppearanceSettings"/>; every other appearance setting is shared by all games.
/// </summary>
public interface IGameThemeStore
{
    /// <summary>The theme id saved for the game, or null when it uses the shared theme.</summary>
    string? Load(string gameId);

    /// <summary>Saves the game's theme; null forgets it, so the game uses the shared theme again.</summary>
    void Save(string gameId, string? themeId);
}
