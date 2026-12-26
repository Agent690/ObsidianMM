using System.Globalization;
using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ObsidianMM.Core.Compatibility;
using ObsidianMM.Core.Installation;
using ObsidianMM.Core.Lifecycle;
using ObsidianMM.Core.Updates;
using ObsidianMM.Desktop.Controls;

namespace ObsidianMM.Desktop.ViewModels;

/// <summary>Version, pin, compatibility and update details for one row (Phase 14).</summary>
/// <param name="ShownBuild">The game build the row was built for (A03a): an owner note is recorded only while it is still current.</param>
/// <param name="ShownInstallationId">The installation the row was built for (A03a).</param>
public sealed record InstalledRowInfo(
    string? CompatibilityText,
    bool CanMarkWorks,
    UpdateCheckResult? Update,
    long? SwitchFromVersionId,
    LinkedVersion? Linked,
    ModCompatibility? Compatibility = null,
    string? ShownBuild = null,
    long? ShownInstallationId = null);

/// <summary>One compatibility check as a line on screen: a status pill, what was found and what to do.</summary>
public sealed class CompatibilityLine(CompatibilityCheck check)
{
    public CompatibilityCheck Check { get; } = check;

    public string Text => Check.Text;

    public string? Fix => Check.Fix;

    public bool HasFix => !string.IsNullOrEmpty(Check.Fix);

    public StatusKind Kind => InstalledModRow.KindOf(Check.Level);

    public string Label => InstalledModRow.LabelOf(Check.Level);
}

/// <summary>One installed mod version in the list, with its own actions.</summary>
public sealed class InstalledModRow : ObservableObject
{
    private bool _isSelected;

    public InstalledModRow(InstalledMod mod, Func<LifecycleAction, long, Task> act, InstalledRowInfo? info = null, InstalledModsViewModel? owner = null)
    {
        Mod = mod;
        Info = info ?? new InstalledRowInfo(null, false, null, null, null);
        ToggleCommand = new AsyncRelayCommand(() => act(mod.Enabled ? LifecycleAction.Disable : LifecycleAction.Enable, mod.ModVersionId));
        UninstallCommand = new AsyncRelayCommand(() => act(LifecycleAction.Uninstall, mod.ModVersionId));
        ReinstallCommand = new AsyncRelayCommand(() => act(LifecycleAction.Reinstall, mod.ModVersionId));
        RepairCommand = new AsyncRelayCommand(() => act(LifecycleAction.Repair, mod.ModVersionId));
        PinCommand = new RelayCommand(() => owner?.TogglePin(this), () => owner is not null);
        WorksCommand = new RelayCommand(() => owner?.MarkWorks(this), () => owner is not null && Info.CanMarkWorks);
        BrokenCommand = new RelayCommand(() => owner?.MarkBroken(this), () => owner is not null && Info.CanMarkWorks);
        SwitchCommand = new AsyncRelayCommand(() => owner?.SwitchToAsync(this) ?? Task.CompletedTask, () => owner is not null && Info.SwitchFromVersionId is not null);
        GetUpdateCommand = new RelayCommand(() => owner?.GetUpdate(this), () => owner is not null && Info.Update?.Status == UpdateStatus.UpdateAvailable);
        OpenPageCommand = new RelayCommand(() => owner?.OpenPage(this), () => owner is not null && Info.Linked is not null);
        ShowDetailsCommand = new RelayCommand(() => owner?.ShowDetails(this), () => owner is not null);
    }

    /// <summary>Opens the details pane for this mod (read only).</summary>
    public IRelayCommand ShowDetailsCommand { get; }

    public string VersionText => Mod.VersionLabel is { Length: > 0 } v ? v : "Not known";

    public string StatusText => (Mod.Enabled ? "Enabled" : "Disabled") + (Mod.Pinned ? ", pinned to this version" : string.Empty);

    public InstalledMod Mod { get; }

    public InstalledRowInfo Info { get; }

    public string Name => Mod.Name + (Mod.VersionLabel is { Length: > 0 } v ? " " + v : string.Empty);

    public string Details => string.Create(CultureInfo.CurrentCulture,
        $"{(Mod.Enabled ? "Enabled" : "Disabled")}{(Mod.Pinned ? " · Pinned" : string.Empty)} · {Mod.FileCount} file(s) · {Mod.OriginalFileName}");

    /// <summary>The compatibility check's worst finding for this mod, or the "It works in game" note without a checker.</summary>
    public string? CompatibilityText => Info.Compatibility?.Summary ?? Info.CompatibilityText;

    public bool HasCompatibilityText => !string.IsNullOrEmpty(CompatibilityText);

    public StatusKind CompatibilityKind => KindOf(Info.Compatibility?.Level ?? CompatibilityLevel.Unknown);

    public string CompatibilityLabel => Info.Compatibility is { } c ? LabelOf(c.Level) : string.Empty;

    public bool HasCompatibilityLevel => Info.Compatibility is not null;

    /// <summary>Records that this version doesn't work on the current game build (evidence only; nothing is disabled).</summary>
    public IRelayCommand BrokenCommand { get; }

    internal static StatusKind KindOf(CompatibilityLevel level) => level switch
    {
        CompatibilityLevel.Ok => StatusKind.Success,
        CompatibilityLevel.Warning => StatusKind.Warning,
        CompatibilityLevel.Blocked => StatusKind.Error,
        _ => StatusKind.Neutral,
    };

    internal static string LabelOf(CompatibilityLevel level) => level switch
    {
        CompatibilityLevel.Ok => "OK",
        CompatibilityLevel.Warning => "Warning",
        CompatibilityLevel.Blocked => "Blocked",
        _ => "Not confirmed",
    };

    public string? UpdateText => Info.Update?.Message;

    public bool HasUpdateText => Info.Update is { Status: not UpdateStatus.UpToDate };

    public bool HasUpdate => Info.Update?.Status == UpdateStatus.UpdateAvailable;

    public bool CanSwitch => Info.SwitchFromVersionId is not null;

    public bool CanMarkWorks => Info.CanMarkWorks;

    public bool HasPage => Info.Linked is not null;

    public string PinText => Mod.Pinned ? "Unpin" : "Pin";

    public bool IsEnabled => Mod.Enabled;

    public string ToggleText => Mod.Enabled ? "Disable" : "Enable";

    /// <summary>What the row's on/off switch will prepare (Design V2): "Turn off Cool 1.2". Nothing changes until Apply.</summary>
    public string SwitchName => (Mod.Enabled ? "Turn off " : "Turn on ") + Name;

    /// <summary>
    /// The one action that fits this row, or none (Design V2: one action per row, the rest in the ⋯ menu): switching to
    /// this version, then getting an update, then "Why?" for a compatibility problem, which opens the details.
    /// </summary>
    private (string Text, ICommand? Command) RowAction =>
        Info.SwitchFromVersionId is not null ? ("Switch to this version", SwitchCommand)
        : Info.Update?.Status == UpdateStatus.UpdateAvailable ? ("Get update", GetUpdateCommand)
        : NeedsReview ? ("Why?", ShowDetailsCommand)
        : (string.Empty, null);

    public bool HasRowAction => RowAction.Command is not null;

    /// <summary>The compatibility check found a warning or a block for this mod (Design V2 "Needs review").</summary>
    public bool NeedsReview => Info.Compatibility?.Level is CompatibilityLevel.Warning or CompatibilityLevel.Blocked;

    public string RowActionText => RowAction.Text;

    /// <summary>The action with the mod's name, for screen readers ("Why? Cool").</summary>
    public string RowActionName => HasRowAction ? RowActionText + " " + Name : string.Empty;

    public ICommand? RowActionCommand => RowAction.Command;

    public string MoreActionsName => "More actions for " + Name;

    /// <summary>For the details cover tile (Original Glass kit; no mod artwork is shown, so the initials stand in).</summary>
    public string Initials => GameInitials.Of(Mod.Name);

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
