using System.Text.RegularExpressions;

namespace ObsidianMM.Core.Installation;

/// <summary>
/// The name a mod is shown under, made from its archive's file name (BUG-045). Nexus file names carry the mod id, the
/// version again, an upload time and sometimes a random suffix; those are dropped and the version is kept once:
/// "Wukong_Gun_Mod_0.11.1_1586_0.11.1_2026-12-01T16-09Z_DjwWjVVWX.zip" and "Wukong Gun Mod-1586-0-11-1-1733068143.zip"
/// both become "Wukong Gun Mod 0.11.1". Any other name is left as it was, with underscores read as spaces.
/// </summary>
public static partial class ModNames
{
    private const int MaxLength = 120;

    public static string FromArchive(string fileName)
    {
        ArgumentNullException.ThrowIfNull(fileName);
        return Tidy(Path.GetFileNameWithoutExtension(fileName).Replace('_', ' '));
    }

    /// <summary>
    /// Tidies a name. Also used when reading names stored by earlier builds, which kept the whole file name; what is
    /// stored is not changed.
    /// </summary>
    public static string Tidy(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        var text = name.Trim();
        if (Stamped().Match(text) is { Success: true } stamped)
        {
            text = WithVersion(stamped.Groups["name"].Value, stamped.Groups["version"].Value);
        }
        else if (Classic().Match(text) is { Success: true } classic)
        {
            text = WithVersion(classic.Groups["name"].Value, classic.Groups["version"].Value.Replace('-', '.'));
        }

        text = text.Trim();
        return text.Length == 0 ? "Unnamed mod" : text.Length > MaxLength ? text[..MaxLength] : text;
    }

    private static string WithVersion(string name, string version)
    {
        name = name.Trim().TrimEnd('-', ' ');
        return name.Split(' ').Contains(version, StringComparer.OrdinalIgnoreCase) ? name : name + " " + version;
    }

    // Name, mod id, version, upload time (2026-12-01T16-09Z) and an optional random suffix, separated by spaces.
    [GeneratedRegex(@"^(?<name>.+?) (?<id>\d{1,9}) (?<version>v?\d[\w.\-]*) \d{4}-\d{2}-\d{2}T\d{2}-\d{2}(?:-\d{2})?Z?(?: [A-Za-z0-9]{6,16})?$",
        RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 250)]
    private static partial Regex Stamped();

    // Nexus's classic download name: name-modid-version-unixtime, with the version's dots written as hyphens.
    [GeneratedRegex(@"^(?<name>.+?)-(?<id>\d{1,9})-(?<version>\d+(?:-\d+)*[a-z]?)-\d{9,11}$",
        RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 250)]
    private static partial Regex Classic();
}
