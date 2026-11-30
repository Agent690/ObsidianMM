using System.Reflection;

namespace ObsidianMM.Core;

/// <summary>
/// Product identity shared by every layer. Contains no I/O.
/// </summary>
public static class AppInfo
{
    public const string Name = "ObsidianMM";

    public const string FullName = "Obsidian Mod Manager";

    public const string License = "GPL-3.0-or-later";

    /// <summary>
    /// Informational version without the source-revision suffix that the SDK appends after '+'.
    /// </summary>
    public static string Version { get; } = ReadVersion();

    private static string ReadVersion()
    {
        var raw = typeof(AppInfo).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?
            .InformationalVersion;

        if (string.IsNullOrWhiteSpace(raw))
        {
            return "0.0.0-unknown";
        }

        var plus = raw.IndexOf('+', StringComparison.Ordinal);
        return plus >= 0 ? raw[..plus] : raw;
    }
}
