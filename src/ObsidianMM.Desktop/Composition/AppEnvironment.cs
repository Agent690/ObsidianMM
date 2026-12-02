using ObsidianMM.Core.Archives;
using ObsidianMM.Core.Games;
using ObsidianMM.Core.Storage;

namespace ObsidianMM.Desktop.Composition;

/// <summary>How the app is composed for this run.</summary>
/// <param name="Paths">State and library folders.</param>
/// <param name="SettingsDirectory">Folder for appearance.json.</param>
/// <param name="Detectors">Game detectors. Empty for CI checks so nothing on the runner is scanned.</param>
/// <param name="Scanner">Malware scanner for staged archives. A no-op scanner for CI checks.</param>
internal sealed record AppEnvironment(StoragePaths Paths, string SettingsDirectory, IReadOnlyList<IGameDetector> Detectors, IMalwareScanner Scanner)
{
    /// <summary>Whether the Nexus page may read or change the per-user nxm:// handler. Off for CI checks.</summary>
    public bool ManageProtocol { get; init; }

    public bool UseArchiveWorker { get; init; }

    /// <summary>The user's local application data folder, used to find save games. A scratch folder in CI checks.</summary>
    public string LocalAppData { get; init; } = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
}
