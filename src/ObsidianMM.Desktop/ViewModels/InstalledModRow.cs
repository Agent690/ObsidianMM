using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ObsidianMM.Core.Installation;
using ObsidianMM.Core.Lifecycle;
using ObsidianMM.Core.Updates;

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

    public string? CompatibilityText => Info.CompatibilityText;

    public bool HasCompatibilityText => !string.IsNullOrEmpty(Info.CompatibilityText);

    // Compatibility check: placeholders until the implementation (tests first).
    public ObsidianMM.Desktop.Controls.StatusKind CompatibilityKind => ObsidianMM.Desktop.Controls.StatusKind.Neutral;

    public string CompatibilityLabel => string.Empty;

    public bool HasCompatibilityLevel => false;

    public IRelayCommand BrokenCommand { get; } = new RelayCommand(() => { }, () => false);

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
