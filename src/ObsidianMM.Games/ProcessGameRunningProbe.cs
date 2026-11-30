using System.ComponentModel;
using System.Diagnostics;
using ObsidianMM.Core.Deployment;
using ObsidianMM.Core.Storage;

namespace ObsidianMM.Games;

/// <summary>
/// Reports the game as running if a process with one of the profile's names is running from inside the game folder.
/// If the process path cannot be read, it errs on the safe side and reports "running".
/// External launches between this check and a write cannot be fully prevented (THREAT_MODEL.md residual risk).
/// </summary>
public sealed class ProcessGameRunningProbe(IEnumerable<string> processNames) : IGameRunningProbe
{
    private readonly IReadOnlyList<string> _names = processNames.Distinct(StringComparer.OrdinalIgnoreCase).ToList();

    public bool IsRunning(string gameRoot)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(gameRoot);

        foreach (var name in _names)
        {
            var processes = Process.GetProcessesByName(name);
            try
            {
                foreach (var process in processes)
                {
                    try
                    {
                        var path = process.MainModule?.FileName;
                        if (path is null || PathRules.IsSameOrInside(gameRoot, path))
                        {
                            return true;
                        }
                    }
                    catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or NotSupportedException)
                    {
                        return true; // Cannot tell where it runs from: treat as running.
                    }
                }
            }
            finally
            {
                foreach (var process in processes)
                {
                    process.Dispose();
                }
            }
        }

        return false;
    }
}
