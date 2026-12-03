using ObsidianMM.Core.Appearance;
using ObsidianMM.Infrastructure.Database;

namespace ObsidianMM.Infrastructure.Settings;

/// <summary>Placeholder until the implementation (tests first).</summary>
public sealed class SqliteGameThemeStore(ObsidianDatabase database) : IGameThemeStore
{
    public string? Load(string gameId) => database is null ? gameId : null;

    public void Save(string gameId, string? themeId)
    {
    }
}
