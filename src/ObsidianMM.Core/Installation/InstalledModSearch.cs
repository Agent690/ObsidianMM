namespace ObsidianMM.Core.Installation;

/// <summary>
/// Search across installed mods (S09): every word of the query must appear, ignoring case, in the mod's name, its version
/// label or the archive file name it was installed from. An empty query matches every mod.
/// </summary>
public static class InstalledModSearch
{
    public static bool Matches(InstalledMod mod, string? query)
    {
        ArgumentNullException.ThrowIfNull(mod);
        if (string.IsNullOrWhiteSpace(query))
        {
            return true;
        }

        foreach (var word in query.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
        {
            if (!Contains(mod.Name, word) && !Contains(mod.VersionLabel, word) && !Contains(mod.OriginalFileName, word))
            {
                return false;
            }
        }

        return true;
    }

    private static bool Contains(string? text, string word) => text is not null && text.Contains(word, StringComparison.OrdinalIgnoreCase);
}
