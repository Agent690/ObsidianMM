using ObsidianMM.Core.Installation;
using ObsidianMM.Infrastructure.Database;

namespace ObsidianMM.Infrastructure.Installation;

/// <summary>Placeholder until the list view is remembered: saves nothing.</summary>
public sealed class SqliteModListViewStore(ObsidianDatabase database) : IModListViewStore
{
    public ModListView? Load(long installationId)
    {
        _ = database;
        return null;
    }

    public void Save(long installationId, ModListView view)
    {
    }
}
