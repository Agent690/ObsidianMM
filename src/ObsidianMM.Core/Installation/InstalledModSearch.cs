namespace ObsidianMM.Core.Installation;

/// <summary>
/// Search across installed mods (S09): every word of the query must appear, ignoring case, in the mod's name, its version
/// label or the archive file name it was installed from. An empty query matches every mod.
/// </summary>
public static class InstalledModSearch
{
    public static bool Matches(InstalledMod mod, string? query) => true; // S09 tests first: not implemented yet.
}
