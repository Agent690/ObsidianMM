namespace ObsidianMM.Core.Installation;

/// <summary>
/// How the My Mods list of one game was last shown: the filter and the sort, by name. Display only; it never changes
/// which mods are installed or their load order.
/// </summary>
public sealed record ModListView(string Filter, string Sort);

/// <summary>Remembers <see cref="ModListView"/> per game installation between runs.</summary>
public interface IModListViewStore
{
    /// <summary>The saved view, or null when none is saved or it can't be read.</summary>
    ModListView? Load(long installationId);

    void Save(long installationId, ModListView view);
}
