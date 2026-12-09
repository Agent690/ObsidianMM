namespace ObsidianMM.Games;

/// <summary>Tells whether two paths name the same folder on disk (BUG-040).</summary>
public static class FolderIdentity
{
    public static bool IsSameFolder(string first, string second)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(first);
        ArgumentException.ThrowIfNullOrWhiteSpace(second);
        return string.Equals(Normalise(first), Normalise(second), StringComparison.OrdinalIgnoreCase);
    }

    private static string Normalise(string path) => Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
}
