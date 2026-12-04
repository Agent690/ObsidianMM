using ObsidianMM.Core.Compatibility;

namespace ObsidianMM.Infrastructure.Diagnostics;

/// <summary>Reads what the compatibility check needs about this PC: 64-bit Windows, its version, and free space on the game drive.</summary>
public sealed class WindowsSystemFacts : ISystemFacts
{
    public SystemFacts Read(string gameRoot)
    {
        long? free = null;
        try
        {
            free = new DriveInfo(Path.GetPathRoot(Path.GetFullPath(gameRoot))!).AvailableFreeSpace;
        }
        catch (Exception ex) when (ex is IOException or ArgumentException or UnauthorizedAccessException or NotSupportedException)
        {
            // A drive that cannot be measured is not reported.
        }

        return new SystemFacts(Environment.Is64BitOperatingSystem, Environment.OSVersion.Version, free);
    }
}
