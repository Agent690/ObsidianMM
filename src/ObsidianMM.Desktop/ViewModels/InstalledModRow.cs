using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ObsidianMM.Core.Compatibility;
using ObsidianMM.Core.Installation;
using ObsidianMM.Core.Lifecycle;
using ObsidianMM.Core.Updates;
using ObsidianMM.Desktop.Controls;

namespace ObsidianMM.Desktop.ViewModels;

/// <summary>Version, pin, compatibility and update details for one row (Phase 14).</summary>
public sealed record InstalledRowInfo(
    string? CompatibilityText,
    bool CanMarkWorks,
    UpdateCheckResult? Update,
    long? SwitchFromVersionId,
    LinkedVersion? Linked,
    ModCompatibility? Compatibility = null);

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

    // Design V2 row parts (placeholders until the redesign lands).
    public string SwitchName => string.Empty;

    public bool HasRowAction => false;

    public string RowActionText => string.Empty;

    public string RowActionName => string.Empty;

    public System.Windows.Input.ICommand? RowActionCommand => null;

    public string MoreActionsName => string.Empty;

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
