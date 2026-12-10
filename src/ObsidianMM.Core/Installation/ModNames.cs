namespace ObsidianMM.Core.Installation;

/// <summary>Placeholder (BUG-044 tests first): today's behaviour.</summary>
public static class ModNames
{
    public static string FromArchive(string fileName)
    {
        ArgumentNullException.ThrowIfNull(fileName);
        var name = Path.GetFileNameWithoutExtension(fileName).Replace('_', ' ').Trim();
        return name.Length == 0 ? "Unnamed mod" : name.Length > 120 ? name[..120] : name;
    }

    public static string Tidy(string name) => name;
}
