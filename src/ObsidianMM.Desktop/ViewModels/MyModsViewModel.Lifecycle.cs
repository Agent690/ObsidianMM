using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ObsidianMM.Core.Deployment;
using ObsidianMM.Core.Diagnostics;
using ObsidianMM.Core.Games;
using ObsidianMM.Core.Installation;
using ObsidianMM.Core.Lifecycle;
using ObsidianMM.Core.Updates;
using ObsidianMM.Deployment;

namespace ObsidianMM.Desktop.ViewModels;

/// <summary>Version, pin, compatibility and update details for one row (Phase 14).</summary>
public sealed record InstalledRowInfo(
    string? CompatibilityText,
    bool CanMarkWorks,
    UpdateCheckResult? Update,
    long? SwitchFromVersionId,
    LinkedVersion? Linked);

/// <summary>One installed mod version in the list, with its own actions.</summary>
public sealed class InstalledModRow : ObservableObject
{
    private bool _isSelected;

    public InstalledModRow(InstalledMod mod, Func<LifecycleAction, long, Task> act, InstalledRowInfo? info = null, MyModsViewModel? owner = null)
    {
        Mod = mod;
        Info = info ?? new InstalledRowInfo(null, false, null, null, null);
        ToggleCommand = new AsyncRelayCommand(() => act(mod.Enabled ? LifecycleAction.Disable : LifecycleAction.Enable, mod.ModVersionId));
        UninstallCommand = new AsyncRelayCommand(() => act(LifecycleAction.Uninstall, mod.ModVersionId));
        ReinstallCommand = new AsyncRelayCommand(() => act(LifecycleAction.Reinstall, mod.ModVersionId));
        RepairCommand = new AsyncRelayCommand(() => act(LifecycleAction.Repair, mod.ModVersionId));
        PinCommand = new RelayCommand(() => owner?.TogglePin(this), () => owner is not null);
        WorksCommand = new RelayCommand(() => owner?.MarkWorks(this), () => owner is not null && Info.CanMarkWorks);
        SwitchCommand = new AsyncRelayCommand(() => owner?.SwitchToAsync(this) ?? Task.CompletedTask, () => owner is not null && Info.SwitchFromVersionId is not null);
        GetUpdateCommand = new RelayCommand(() => owner?.GetUpdate(this), () => owner is not null && Info.Update?.Status == UpdateStatus.UpdateAvailable);
        OpenPageCommand = new RelayCommand(() => owner?.OpenPage(this), () => owner is not null && Info.Linked is not null);
    }

    public InstalledMod Mod { get; }

    public InstalledRowInfo Info { get; }

    public string Name => Mod.Name + (Mod.VersionLabel is { Length: > 0 } v ? " " + v : string.Empty);

    public string Details => string.Create(CultureInfo.CurrentCulture,
        $"{(Mod.Enabled ? "Enabled" : "Disabled")}{(Mod.Pinned ? " · Pinned" : string.Empty)} · {Mod.FileCount} file(s) · {Mod.OriginalFileName}");

    public string? CompatibilityText => Info.CompatibilityText;

    public bool HasCompatibilityText => !string.IsNullOrEmpty(Info.CompatibilityText);

    public string? UpdateText => Info.Update?.Message;

    public bool HasUpdateText => Info.Update is { Status: not UpdateStatus.UpToDate };

    public bool HasUpdate => Info.Update?.Status == UpdateStatus.UpdateAvailable;

    public bool CanSwitch => Info.SwitchFromVersionId is not null;

    public bool CanMarkWorks => Info.CanMarkWorks;

    public bool HasPage => Info.Linked is not null;

    public string PinText => Mod.Pinned ? "Unpin" : "Pin";

    public bool IsEnabled => Mod.Enabled;

    public string ToggleText => Mod.Enabled ? "Disable" : "Enable";

    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }

    public IAsyncRelayCommand ToggleCommand { get; }

    public IAsyncRelayCommand UninstallCommand { get; }

    public IAsyncRelayCommand ReinstallCommand { get; }

    public IAsyncRelayCommand RepairCommand { get; }

    public IRelayCommand PinCommand { get; }

    public IRelayCommand WorksCommand { get; }

    public IAsyncRelayCommand SwitchCommand { get; }

    public IRelayCommand GetUpdateCommand { get; }

    public IRelayCommand OpenPageCommand { get; }
}

/// <summary>
/// Installed mods (Phase 10): enable, disable, uninstall, reinstall, repair, bulk actions, Vanilla Mode and undo.
/// Every action first shows its exact plan; nothing changes until Apply. The list only shows mods ObsidianMM manages.
/// </summary>
public sealed partial class MyModsViewModel
{
    private readonly IModLifecycle? _lifecycle;
    private LifecyclePlan? _pending;
    private long? _shownInstallationId;
    private string _pendingTitle = string.Empty;
    private string _lifecycleStatus = string.Empty;
    private bool _isVanilla;
    private string _undoText = string.Empty;

    public ObservableCollection<InstalledModRow> InstalledMods { get; } = [];

    public ObservableCollection<string> PendingLines { get; } = [];

    public ObservableCollection<string> PendingBlockers { get; } = [];

    public ObservableCollection<string> ResultLines { get; } = [];

    public ObservableCollection<string> IntegrityLines { get; } = [];

    public IAsyncRelayCommand EnableSelectedCommand { get; private set; } = null!;

    public IAsyncRelayCommand DisableSelectedCommand { get; private set; } = null!;

    public IAsyncRelayCommand UninstallSelectedCommand { get; private set; } = null!;

    public IRelayCommand CheckFilesCommand { get; private set; } = null!;

    public IAsyncRelayCommand RepairAllCommand { get; private set; } = null!;

    public IAsyncRelayCommand VanillaCommand { get; private set; } = null!;

    public IAsyncRelayCommand UndoCommand { get; private set; } = null!;

    public IAsyncRelayCommand ApplyPendingCommand { get; private set; } = null!;

    public IRelayCommand CancelPendingCommand { get; private set; } = null!;

    public bool LifecycleAvailable => _lifecycle is not null && _activeGame.ActiveInstallation is not null;

    public bool HasInstalledMods => InstalledMods.Count > 0;

    public bool HasPending => _pending is not null;

    public bool CanApplyPending => _pending?.CanApply == true && !IsBusy;

    public bool HasPendingBlockers => PendingBlockers.Count > 0;

    public bool HasResults => ResultLines.Count > 0;

    public bool HasIntegrityLines => IntegrityLines.Count > 0;

    public string PendingTitle
    {
        get => _pendingTitle;
        private set => SetProperty(ref _pendingTitle, value);
    }

    public string LifecycleStatus
    {
        get => _lifecycleStatus;
        private set
        {
            if (SetProperty(ref _lifecycleStatus, value))
            {
                OnPropertyChanged(nameof(HasLifecycleStatus));
            }
        }
    }

    public bool HasLifecycleStatus => LifecycleStatus.Length > 0;

    public bool IsVanilla
    {
        get => _isVanilla;
        private set
        {
            if (SetProperty(ref _isVanilla, value))
            {
                OnPropertyChanged(nameof(VanillaButtonText));
            }
        }
    }

    public string VanillaButtonText => IsVanilla ? "Leave Vanilla Mode" : "Vanilla Mode";

    public string UndoText
    {
        get => _undoText;
        private set
        {
            if (SetProperty(ref _undoText, value))
            {
                OnPropertyChanged(nameof(CanUndo));
            }
        }
    }

    public bool CanUndo => UndoText.Length > 0;

    private void InitializeLifecycle()
    {
        bool Ready() => _lifecycle is not null && _activeGame.ActiveInstallation is not null && !IsBusy && _pending is null;
        bool AnySelected() => Ready() && InstalledMods.Any(m => m.IsSelected);

        EnableSelectedCommand = new AsyncRelayCommand(() => PlanSelectedAsync(LifecycleAction.Enable), AnySelected);
        DisableSelectedCommand = new AsyncRelayCommand(() => PlanSelectedAsync(LifecycleAction.Disable), AnySelected);
        UninstallSelectedCommand = new AsyncRelayCommand(() => PlanSelectedAsync(LifecycleAction.Uninstall), AnySelected);
        CheckFilesCommand = new RelayCommand(CheckFiles, Ready);
        RepairAllCommand = new AsyncRelayCommand(
            () => PlanAsync(g => _lifecycle!.PlanAsync(g, LifecycleAction.Repair, InstalledMods.Select(m => m.Mod.ModVersionId).ToList(), CancellationToken.None)),
            Ready);
        VanillaCommand = new AsyncRelayCommand(() => PlanAsync(g => _lifecycle!.PlanVanillaAsync(g, !IsVanilla, CancellationToken.None)), Ready);
        UndoCommand = new AsyncRelayCommand(() => PlanAsync(g => _lifecycle!.PlanUndoAsync(g, CancellationToken.None)), () => Ready() && CanUndo);
        ApplyPendingCommand = new AsyncRelayCommand(ApplyPendingAsync, () => CanApplyPending);
        CancelPendingCommand = new RelayCommand(CancelPending, () => _pending is not null && !IsBusy);

        if (_activeGame is INotifyPropertyChanged observable)
        {
            observable.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName is "ActiveGameName" or nameof(IActiveGame.ActiveInstallation))
                {
                    if (_activeGame.ActiveInstallation?.Id != _shownInstallationId)
                    {
                        _shownInstallationId = _activeGame.ActiveInstallation?.Id;
                        ClearPerGameState();
                    }

                    RefreshVerification();
                    RefreshInstalled();
                }
            };
        }

        _shownInstallationId = _activeGame.ActiveInstallation?.Id;
        RefreshInstalled();
    }

    /// <summary>
    /// Everything on this page that belongs to one game is dropped when another game is chosen: a pending change plan or an
    /// install preview built for the old game's folder can no longer be applied, and old results are not shown under the new name.
    /// </summary>
    private void ClearPerGameState()
    {
        CancelPending();
        DiscardPreview();
        ResultLines.Clear();
        IntegrityLines.Clear();
        LifecycleStatus = string.Empty;
        OnPropertyChanged(nameof(HasResults));
        OnPropertyChanged(nameof(HasIntegrityLines));

        _verificationPreview = null;
        VerificationApproved = false;
        VerificationLines.Clear();
        VerificationBlockers.Clear();
        VerificationSteps.Clear();
        VerificationResult = string.Empty;
        OnPropertyChanged(nameof(HasVerificationPreview));
        OnPropertyChanged(nameof(HasVerificationBlockers));
        OnPropertyChanged(nameof(HasVerificationSteps));
        RaiseVerificationCommands();

        ReclassifyForActiveGame();
    }

    private LifecycleGame? CurrentGame()
    {
        var installation = _activeGame.ActiveInstallation;
        return installation is null
            ? null
            : new LifecycleGame(installation.Id, installation.RootPath, ResolveProfile(installation))
            {
                FrameworksAllowed = _verificationStatus?.AllowsFrameworks == true,
            };
    }

    /// <summary>Raised after the installed list was reloaded (for the Frameworks page).</summary>
    public event EventHandler? InstalledRefreshed;

    /// <summary>The active installation's verification status, or null before it is known.</summary>
    internal VerificationStatus? CurrentVerification => _verificationStatus;

    /// <summary>The active game as the lifecycle sees it (with the verified profile), or null without a game.</summary>
    internal LifecycleGame? CurrentLifecycleGame => CurrentGame();

    /// <summary>Reloads the installed list, Vanilla Mode state and the undo label for the active game.</summary>
    public void RefreshInstalled()
    {
        InstalledMods.Clear();
        var game = CurrentGame();
        if (_lifecycle is not null && game is not null)
        {
            var installedList = _lifecycle.ListInstalled(game);
            var infos = BuildRowInfos(game.InstallationId, installedList);
            foreach (var mod in installedList)
            {
                var row = new InstalledModRow(mod, PlanOneAsync, infos.GetValueOrDefault(mod.ModVersionId), this);
                row.PropertyChanged += (_, e) =>
                {
                    if (e.PropertyName == nameof(InstalledModRow.IsSelected))
                    {
                        RaiseLifecycleCommands();
                    }
                };
                InstalledMods.Add(row);
            }

            IsVanilla = _lifecycle.IsVanilla(game);
            UndoText = _lifecycle.LastUndoable(game) is { } last ? "Undo " + Describe(last.Kind) : string.Empty;
        }
        else
        {
            IsVanilla = false;
            UndoText = string.Empty;
        }

        OnPropertyChanged(nameof(HasInstalledMods));
        OnPropertyChanged(nameof(LifecycleAvailable));
        RaiseLifecycleCommands();
        InstalledRefreshed?.Invoke(this, EventArgs.Empty);
    }

    private static string Describe(HistoryKind kind) => kind switch
    {
        HistoryKind.Install => "install",
        HistoryKind.Enable => "enable",
        HistoryKind.Disable => "disable",
        HistoryKind.Uninstall => "uninstall",
        HistoryKind.VanillaOn => "Vanilla Mode",
        HistoryKind.Switch => "version switch",
        HistoryKind.Profile => "profile switch",
        _ => "leaving Vanilla Mode",
    };

    private Task PlanOneAsync(LifecycleAction action, long versionId) =>
        PlanAsync(g => _lifecycle!.PlanAsync(g, action, [versionId], CancellationToken.None));

    private Task PlanSelectedAsync(LifecycleAction action) =>
        PlanAsync(g => _lifecycle!.PlanAsync(g, action, InstalledMods.Where(m => m.IsSelected).Select(m => m.Mod.ModVersionId).ToList(), CancellationToken.None));

    /// <summary>Builds a plan and shows it. Nothing in the game folder changes until <see cref="ApplyPendingCommand"/>.</summary>
    public async Task PlanAsync(Func<LifecycleGame, Task<LifecyclePlan>> build)
    {
        ArgumentNullException.ThrowIfNull(build);
        var game = CurrentGame();
        if (_lifecycle is null || game is null)
        {
            return;
        }

        CancelPending();
        ResultLines.Clear();
        OnPropertyChanged(nameof(HasResults));
        IsBusy = true;
        RaiseLifecycleCommands();
        try
        {
            ShowPending(await Task.Run(() => build(game)).ConfigureAwait(true));
        }
        catch (Exception ex) when (ex is InvalidOperationException or IOException or UnauthorizedAccessException or DeploymentRefusedException)
        {
            LifecycleStatus = ex.Message;
        }
        finally
        {
            IsBusy = false;
            RaiseLifecycleCommands();
        }
    }

    private void ShowPending(LifecyclePlan plan)
    {
        _pending = plan;
        PendingTitle = plan.Title;
        PendingLines.Clear();
        PendingBlockers.Clear();
        foreach (var blocker in plan.Blockers)
        {
            PendingBlockers.Add(blocker);
        }

        foreach (var change in plan.Changes)
        {
            PendingLines.Add(change.Mod.Name + (change.Skip is { } skip ? " — skipped: " + skip : change.Refusal is { } refusal ? " — cannot: " + refusal : string.Empty));
            foreach (var step in change.Plan?.Steps ?? [])
            {
                PendingLines.Add("    " + (step.Action switch
                {
                    StepAction.Add => "Add  ",
                    StepAction.AddOwner => "Share  ",
                    StepAction.Remove => "Remove  ",
                    StepAction.RemoveOwner => "Keep (still used by another mod)  ",
                    _ => "Restore  ",
                }) + step.RelativePath);
            }

            if (change.Action == LifecycleAction.Uninstall && change.CanApply)
            {
                PendingLines.Add("    Remove registration");
            }

            foreach (var note in change.Notes)
            {
                PendingLines.Add("    " + note);
            }
        }

        foreach (var restore in plan.Restores)
        {
            PendingLines.Add(restore.ModName + (restore.WasEnabled ? " — register again and deploy from the library" : " — register again (disabled)"));
        }

        if (plan.VanillaAfter == true && plan.Changes.Count == 0)
        {
            PendingLines.Add("No mods are enabled. Vanilla Mode will just be switched on.");
        }

        LifecycleStatus = plan.CanApply ? "Review the plan, then apply it." : "This cannot be applied.";
        RaiseLifecycleCommands();
    }

    private async Task ApplyPendingAsync()
    {
        var plan = _pending;
        if (_lifecycle is null || plan is null || !plan.CanApply)
        {
            return;
        }

        IsBusy = true;
        RaiseLifecycleCommands();
        try
        {
            var result = await Task.Run(() => _lifecycle.ApplyAsync(plan, CancellationToken.None)).ConfigureAwait(true);
            _pending = null;
            ClearPending();
            ResultLines.Clear();
            foreach (var outcome in result.Outcomes)
            {
                ResultLines.Add((outcome.Succeeded ? "Done: " : "Failed: ") + outcome.ModName + " — " + outcome.Message);
            }

            LifecycleStatus = result.AllSucceeded
                ? plan.Title + ": done."
                : plan.Title + (result.Stopped ? ": stopped early. Some mods were not changed." : ": finished with problems.");
            _log.Log(result.AllSucceeded ? LogLevel.Info : LogLevel.Warning, "lifecycle",
                LifecycleStatus + " " + string.Join("; ", result.Outcomes.Select(o => (o.Succeeded ? "ok " : "FAILED ") + o.ModName + ": " + o.Message)));
        }
        catch (Exception ex) when (ex is InvalidOperationException or IOException or DeploymentRefusedException)
        {
            _log.Error("lifecycle", plan.Title + " was refused.", ex);
            LifecycleStatus = ex.Message;
            CancelPending();
        }
        finally
        {
            IsBusy = false;
            OnPropertyChanged(nameof(HasResults));
            RefreshInstalled();
        }
    }

    private void CancelPending()
    {
        if (_pending is not null)
        {
            _lifecycle?.Discard(_pending);
            _pending = null;
            LifecycleStatus = string.Empty;
        }

        ClearPending();
    }

    private void ClearPending()
    {
        PendingLines.Clear();
        PendingBlockers.Clear();
        PendingTitle = string.Empty;
        RaiseLifecycleCommands();
    }

    private void CheckFiles()
    {
        var game = CurrentGame();
        if (_lifecycle is null || game is null)
        {
            return;
        }

        IntegrityLines.Clear();
        var checks = _lifecycle.CheckIntegrity(game);
        var bad = checks.Where(c => c.Health != FileHealth.Ok).ToList();
        foreach (var check in bad)
        {
            IntegrityLines.Add(string.Create(CultureInfo.CurrentCulture,
                $"{check.ModName}: {check.File.TargetRelativePath} is {(check.Health == FileHealth.Missing ? "missing" : "changed outside ObsidianMM")}"));
        }

        LifecycleStatus = bad.Count == 0
            ? string.Create(CultureInfo.CurrentCulture, $"Checked {checks.Count} file(s): all are exactly as installed.")
            : string.Create(CultureInfo.CurrentCulture, $"Checked {checks.Count} file(s): {bad.Count} need attention. Use Repair to review a fix.");
        OnPropertyChanged(nameof(HasIntegrityLines));
    }

    private void RaiseLifecycleCommands()
    {
        if (EnableSelectedCommand is null)
        {
            return; // Still constructing.
        }

        OnPropertyChanged(nameof(HasPending));
        OnPropertyChanged(nameof(CanApplyPending));
        OnPropertyChanged(nameof(HasPendingBlockers));
        EnableSelectedCommand.NotifyCanExecuteChanged();
        DisableSelectedCommand.NotifyCanExecuteChanged();
        UninstallSelectedCommand.NotifyCanExecuteChanged();
        CheckFilesCommand.NotifyCanExecuteChanged();
        RepairAllCommand.NotifyCanExecuteChanged();
        VanillaCommand.NotifyCanExecuteChanged();
        UndoCommand.NotifyCanExecuteChanged();
        ApplyPendingCommand.NotifyCanExecuteChanged();
        CancelPendingCommand.NotifyCanExecuteChanged();
        CheckUpdatesCommand?.NotifyCanExecuteChanged();
    }
}
