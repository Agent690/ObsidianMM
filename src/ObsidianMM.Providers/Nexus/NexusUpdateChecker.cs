using ObsidianMM.Core.Storage;
using ObsidianMM.Core.Updates;

namespace ObsidianMM.Providers.Nexus;

/// <summary>
/// Checks Nexus Mods for newer files of installed mods (Phase 14). Runs only when the user clicks "Check for updates" or
/// has turned on automatic checks (at most once a day). Only enabled, unpinned versions are checked, one request per mod,
/// using the author's own "replaced by" chain. Nothing is downloaded or installed here.
/// </summary>
public sealed class NexusUpdateChecker(NexusApiClient api, ISecretStore secrets, IProviderLinkStore links, IUpdateSettingsStore settings, TimeProvider? time = null)
{
    private const int MaxChain = 50;
    private static readonly string[] OldCategories = ["OLD_VERSION", "ARCHIVED", "DELETED"];

    private readonly TimeProvider _time = time ?? TimeProvider.System;

    public async Task<IReadOnlyList<UpdateCheckResult>> CheckAsync(long installationId, CancellationToken cancellationToken)
    {
        if (!secrets.TryGet(NexusService.ApiKeySecret, out var key))
        {
            throw new NexusAuthException("Connect your Nexus Mods account to check for updates.");
        }

        var results = new List<UpdateCheckResult>();
        var stopped = false;
        foreach (var version in links.ListLinked(installationId).Where(l => l.Enabled && l.Source.Provider == ProviderFileRef.Nexus))
        {
            if (version.Pinned)
            {
                results.Add(new UpdateCheckResult(version, UpdateStatus.Pinned, "Pinned: not checked."));
                continue;
            }

            if (stopped)
            {
                results.Add(new UpdateCheckResult(version, UpdateStatus.CheckFailed, "Not checked: the request limit was reached."));
                continue;
            }

            try
            {
                var list = await api.GetFileListAsync(key, version.Source.GameDomain, version.Source.ModId, cancellationToken).ConfigureAwait(false);
                results.Add(Evaluate(version, list));
            }
            catch (NexusRateLimitedException ex)
            {
                stopped = true;
                results.Add(new UpdateCheckResult(version, UpdateStatus.CheckFailed, ex.Message));
            }
            catch (NexusApiException ex)
            {
                results.Add(new UpdateCheckResult(version, UpdateStatus.CheckFailed, ex.Message));
            }
        }

        settings.LastCheckedUtc = _time.GetUtcNow();
        return results;
    }

    /// <summary>Follows the author's replacement chain from the installed file to the newest one. Pure; no network.</summary>
    public static UpdateCheckResult Evaluate(LinkedVersion version, NexusFileList list)
    {
        ArgumentNullException.ThrowIfNull(version);
        ArgumentNullException.ThrowIfNull(list);
        var next = list.Updates.GroupBy(u => u.OldFileId).ToDictionary(g => g.Key, g => g.Max(u => u.NewFileId));
        var current = version.Source.FileId;
        var seen = new HashSet<long> { current };
        for (var i = 0; i < MaxChain && next.TryGetValue(current, out var newer) && seen.Add(newer); i++)
        {
            current = newer;
        }

        var installed = list.Files.FirstOrDefault(f => f.FileId == version.Source.FileId);
        if (current != version.Source.FileId && list.Files.FirstOrDefault(f => f.FileId == current) is { } latest
            && !OldCategories.Contains(latest.Category ?? string.Empty, StringComparer.OrdinalIgnoreCase))
        {
            return new UpdateCheckResult(version, UpdateStatus.UpdateAvailable,
                $"Update available: {version.VersionLabel ?? "installed"} → {latest.Version ?? latest.Name}.")
            {
                NewFileId = latest.FileId,
                NewVersion = latest.Version,
                NewFileName = latest.FileName,
            };
        }

        if (installed is null || OldCategories.Contains(installed.Category ?? string.Empty, StringComparer.OrdinalIgnoreCase))
        {
            return new UpdateCheckResult(version, UpdateStatus.Outdated,
                "The installed file is marked old or was removed on Nexus Mods, and no direct replacement is listed. Check the mod page.");
        }

        return new UpdateCheckResult(version, UpdateStatus.UpToDate, "Up to date.");
    }
}
