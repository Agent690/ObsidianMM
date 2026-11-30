using System.Globalization;
using CommunityToolkit.Mvvm.Input;
using ObsidianMM.Core.Installation;
using ObsidianMM.Core.Updates;
using ObsidianMM.Desktop.Updates;
using ObsidianMM.Providers.Nexus;

namespace ObsidianMM.Desktop.ViewModels;

/// <summary>
/// Versions, pins, compatibility notes and updates (Phase 14). Checking is opt-in: only on click, or once a day if the
/// user turned automatic checks on. A newer file is downloaded into the queue, checked in My Mods, registered as a
/// disabled version, and then switched to with a preview; switching back is a rollback.
/// </summary>
public sealed partial class MyModsViewModel
{
    private readonly IModUpdates? _updates;
    private readonly IUrlOpener? _browser;
    private readonly Dictionary<long, UpdateCheckResult> _updateResults = [];
    private string _updateStatus = string.Empty;

    public IAsyncRelayCommand CheckUpdatesCommand { get; private set; } = null!;

    public bool UpdatesAvailable => _updates is not null;

    public bool AutomaticUpdateChecks
    {
        get => _updates?.AutomaticChecks == true;
        set
        {
            if (_updates is null || _updates.AutomaticChecks == value)
            {
                return;
            }

            _updates.AutomaticChecks = value;
            OnPropertyChanged();
        }
    }

    public string UpdateStatusText
    {
        get => _updateStatus;
        private set
        {
            if (SetProperty(ref _updateStatus, value))
            {
                OnPropertyChanged(nameof(HasUpdateStatus));
            }
        }
    }

    public bool HasUpdateStatus => UpdateStatusText.Length > 0;

    private void InitializeUpdates()
    {
        CheckUpdatesCommand = new AsyncRelayCommand(() => CheckForUpdatesAsync(automatic: false),
            () => _updates is not null && _activeGame.ActiveInstallation is not null && !IsBusy);
    }

    /// <summary>Called at startup: checks only if automatic checks are on and the last check is a day old.</summary>
    public Task MaybeCheckAutomaticallyAsync() =>
        _updates is not null && UpdateRules.ShouldCheckAutomatically(_updates.AutomaticChecks, _updates.LastCheckedUtc, DateTimeOffset.UtcNow)
            ? CheckForUpdatesAsync(automatic: true)
            : Task.CompletedTask;

    public async Task CheckForUpdatesAsync(bool automatic)
    {
        var installation = _activeGame.ActiveInstallation;
        if (_updates is null || installation is null)
        {
            return;
        }

        UpdateStatusText = "Checking Nexus Mods for updates…";
        try
        {
            var results = await Task.Run(() => _updates.CheckAsync(installation.Id, CancellationToken.None)).ConfigureAwait(true);
            _updateResults.Clear();
            foreach (var result in results)
            {
                _updateResults[result.Installed.ModVersionId] = result;
            }

            var available = results.Count(r => r.Status == UpdateStatus.UpdateAvailable);
            UpdateStatusText = results.Count == 0
                ? "No installed mods came from Nexus Mods, so there is nothing to check."
                : string.Create(CultureInfo.CurrentCulture, $"{available} update(s) available · checked {results.Count} mod(s){(automatic ? " automatically" : string.Empty)}.");
        }
        catch (NexusApiException ex)
        {
            UpdateStatusText = ex.Message;
        }

        RefreshInstalled();
    }

    private Dictionary<long, InstalledRowInfo> BuildRowInfos(long installationId, IReadOnlyList<InstalledMod> installed)
    {
        var infos = new Dictionary<long, InstalledRowInfo>();
        if (_updates is null)
        {
            return infos;
        }

        var currentBuild = _verificationStatus?.CurrentFingerprint;
        var canChange = _verificationStatus?.AllowsChanges == true;
        var linked = _updates.Linked(installationId).ToDictionary(l => l.ModVersionId);
        var compatibility = _updates.Compatibility(installationId, currentBuild).ToDictionary(c => c.ModVersionId);
        foreach (var mod in installed)
        {
            var enabledSibling = installed.FirstOrDefault(m => m.ModId == mod.ModId && m.ModVersionId != mod.ModVersionId && m.Enabled);
            string? compatText = null;
            if (mod.Enabled)
            {
                compatText = compatibility.TryGetValue(mod.ModVersionId, out var record) && !record.Invalidated
                    ? record.State switch
                    {
                        CompatibilityState.Tested => "You confirmed it works on this game build.",
                        CompatibilityState.Incompatible => "Marked as not working on this game build.",
                        _ => "Needs review on this game build.",
                    }
                    : compatibility.ContainsKey(mod.ModVersionId)
                        ? "Confirmed on an earlier game build only. Check it again after the update."
                        : "Not yet confirmed on this game build.";
            }

            infos[mod.ModVersionId] = new InstalledRowInfo(
                compatText,
                mod.Enabled && canChange && currentBuild is not null,
                _updateResults.GetValueOrDefault(mod.ModVersionId),
                !mod.Enabled && enabledSibling is not null ? enabledSibling.ModVersionId : null,
                linked.GetValueOrDefault(mod.ModVersionId));
        }

        return infos;
    }

    internal void TogglePin(InstalledModRow row)
    {
        _updates?.SetPinned(row.Mod.ModVersionId, !row.Mod.Pinned);
        LifecycleStatus = row.Mod.Pinned
            ? row.Name + " is no longer pinned."
            : row.Name + " is pinned: no updates are offered and it is not switched away from.";
        _updateResults.Remove(row.Mod.ModVersionId);
        RefreshInstalled();
    }

    internal void MarkWorks(InstalledModRow row)
    {
        var installation = _activeGame.ActiveInstallation;
        if (_updates is null || installation is null || !row.CanMarkWorks)
        {
            return;
        }

        _updates.RecordWorks(row.Mod.ModVersionId, installation.Id, _verificationStatus?.CurrentFingerprint);
        LifecycleStatus = "Recorded: " + row.Name + " works on this game build.";
        RefreshInstalled();
    }

    internal Task SwitchToAsync(InstalledModRow row)
    {
        if (_lifecycle is null || row.Info.SwitchFromVersionId is not { } from)
        {
            return Task.CompletedTask;
        }

        return PlanAsync(g => _lifecycle.PlanSwitchAsync(g, from, row.Mod.ModVersionId, CancellationToken.None));
    }

    internal void GetUpdate(InstalledModRow row)
    {
        if (_updates is null || row.Info.Update is not { } update)
        {
            return;
        }

        var result = _updates.GetUpdate(update);
        LifecycleStatus = result.Outcome switch
        {
            EnqueueOutcome.Queued or EnqueueOutcome.AlreadyQueued =>
                result.Message + " When it has downloaded, check it in My Mods; it is added as a new, disabled version you can switch to. "
                + "(Without Nexus Mods Premium, use \"Mod Manager Download\" on the mod page instead.)",
            EnqueueOutcome.AlreadyDownloaded => result.Message + " Check it from the Downloads page.",
            _ => result.Message,
        };
    }

    internal void OpenPage(InstalledModRow row)
    {
        if (_updates is not null && _browser is not null && row.Info.Linked is { } linked)
        {
            _browser.Open(_updates.FilesPage(linked));
        }
    }
}
