using ObsidianMM.Core.Updates;
using ObsidianMM.Providers.Nexus;

namespace ObsidianMM.Desktop.Updates;

/// <summary>Everything the installed-mods list needs for versions, pins, compatibility and updates.</summary>
public interface IModUpdates
{
    bool AutomaticChecks { get; set; }

    DateTimeOffset? LastCheckedUtc { get; }

    IReadOnlyList<LinkedVersion> Linked(long installationId);

    void SetPinned(long modVersionId, bool pinned);

    IReadOnlyList<CompatibilityRecord> Compatibility(long installationId, string? currentBuild);

    void RecordWorks(long modVersionId, long installationId, string? currentBuild);

    /// <summary>Records that this version does not work on the current game build. Evidence only; nothing is blocked.</summary>
    void RecordBroken(long modVersionId, long installationId, string? currentBuild);

    Task<IReadOnlyList<UpdateCheckResult>> CheckAsync(long installationId, CancellationToken cancellationToken);

    /// <summary>Queues the newer file. Accounts without Nexus Mods Premium get a clear failure and the browser instead.</summary>
    EnqueueResult GetUpdate(UpdateCheckResult result);

    Uri FilesPage(LinkedVersion version);
}

public sealed class ModUpdates(
    IProviderLinkStore links, ICompatibilityStore compatibility, IUpdateSettingsStore settings, NexusUpdateChecker checker, IDownloadQueue queue) : IModUpdates
{
    public bool AutomaticChecks
    {
        get => settings.AutomaticChecks;
        set => settings.AutomaticChecks = value;
    }

    public DateTimeOffset? LastCheckedUtc => settings.LastCheckedUtc;

    public IReadOnlyList<LinkedVersion> Linked(long installationId) => links.ListLinked(installationId);

    public void SetPinned(long modVersionId, bool pinned) => links.SetPinned(modVersionId, pinned);

    public IReadOnlyList<CompatibilityRecord> Compatibility(long installationId, string? currentBuild)
    {
        // Notes made on another game build no longer count.
        compatibility.InvalidateOtherBuilds(installationId, currentBuild);
        return compatibility.ListLatest(installationId);
    }

    public void RecordWorks(long modVersionId, long installationId, string? currentBuild) =>
        compatibility.Record(modVersionId, installationId, currentBuild, CompatibilityState.Tested, "owner");

    public void RecordBroken(long modVersionId, long installationId, string? currentBuild) =>
        compatibility.Record(modVersionId, installationId, currentBuild, CompatibilityState.Incompatible, "owner");

    public Task<IReadOnlyList<UpdateCheckResult>> CheckAsync(long installationId, CancellationToken cancellationToken) =>
        checker.CheckAsync(installationId, cancellationToken);

    public EnqueueResult GetUpdate(UpdateCheckResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        if (result is not { Status: UpdateStatus.UpdateAvailable, NewFileId: { } file })
        {
            return new EnqueueResult(EnqueueOutcome.Refused, null, "No update to download.");
        }

        var source = result.Installed.Source;
        return queue.Enqueue(new NxmLink(source.GameDomain, source.ModId, file, null, null, null));
    }

    public Uri FilesPage(LinkedVersion version)
    {
        ArgumentNullException.ThrowIfNull(version);
        return NexusService.BrowserFallback(version.Source.GameDomain, version.Source.ModId);
    }
}
