using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ObsidianMM.Core.Diagnostics;
using ObsidianMM.Core.Text;
using ObsidianMM.Deployment;

namespace ObsidianMM.Desktop.ViewModels;

public sealed class SnapshotRow
{
    public SnapshotRow(SaveSnapshot snapshot, BackupsViewModel owner)
    {
        Snapshot = snapshot;
        PinCommand = new RelayCommand(() => owner.TogglePin(this), () => !owner.IsBusy);
        RestoreCommand = new AsyncRelayCommand(() => owner.PreviewRestoreAsync(this), () => !owner.IsBusy);
        DeleteCommand = new RelayCommand(() => owner.RequestDelete(this), () => !snapshot.Pinned && !owner.IsBusy);
    }

    public SaveSnapshot Snapshot { get; }

    public string Label => Snapshot.Label;

    public string CreatedText => Snapshot.CreatedUtc.ToLocalTime().ToString("g", CultureInfo.CurrentCulture);

    public string KindText => Snapshot.Kind switch
    {
        SnapshotKind.BeforeRestore => "Before a restore",
        SnapshotKind.BeforeLaunch => "Before launch",
        _ => "Manual backup",
    };

    public string SizeText => string.Create(CultureInfo.CurrentCulture,
        $"{Snapshot.FileCount} file(s) · {ByteSize.Format(Snapshot.TotalBytes)}");

    public string Details => $"{CreatedText} · {SizeText} · {KindText}"
        + (Snapshot.Pinned ? " · Pinned: never removed automatically" : string.Empty);

    public string PinText => Snapshot.Pinned ? "Unpin" : "Pin";

    public IRelayCommand PinCommand { get; }

    public IAsyncRelayCommand RestoreCommand { get; }

    public IRelayCommand DeleteCommand { get; }
}

/// <summary>
/// Backups page (Phase 17): verified save snapshots, pins, retention and restore. A restore always shows what changes,
/// takes a snapshot of the current saves first, and needs the game closed.
/// </summary>
public sealed class BackupsViewModel : ObservableObject
{
    private readonly IActiveGame _activeGame;
    private readonly ISaveBackups _saves;
    private readonly MyModsContext? _context;
    private string _status = string.Empty;
    private string _locationsText = string.Empty;
    private string _label = string.Empty;
    private SaveRestorePreview? _preview;
    private SnapshotRow? _pendingDelete;
    private bool _busy;

    public BackupsViewModel(IActiveGame activeGame, ISaveBackups saves, MyModsContext? context = null)
    {
        _activeGame = activeGame ?? throw new ArgumentNullException(nameof(activeGame));
        _saves = saves ?? throw new ArgumentNullException(nameof(saves));
        _context = context;
        BackUpCommand = new AsyncRelayCommand(BackUpAsync, () => _activeGame.ActiveInstallation is not null && !IsBusy);
        ConfirmRestoreCommand = new AsyncRelayCommand(RestoreAsync, () => !IsBusy && _preview is { CanRestore: true } preview
            && (!preview.ChangesNothing || preview.ResolvesPendingRestore));
        CancelRestoreCommand = new RelayCommand(ClearPreview, () => _preview is not null);
        ConfirmDeleteCommand = new RelayCommand(Delete, () => _pendingDelete is not null && !IsBusy);
        CancelDeleteCommand = new RelayCommand(ClearDelete);
        activeGame.ActiveGameChanged += (_, _) =>
        {
            ClearPreview();
            Refresh();
        };

        if (_context is not null)
        {
            _context.BusyChanged += (_, _) => RaiseCommands();
        }

        Refresh();
    }

    internal bool IsBusy => _busy || _context?.IsBusy == true;

    public ObservableCollection<SnapshotRow> Snapshots { get; } = [];

    public ObservableCollection<string> PreviewLines { get; } = [];

    public bool HasSnapshots => Snapshots.Count > 0;

    public bool HasStaleLatestSnapshot => Snapshots.FirstOrDefault()?.Snapshot.IsStale(DateTimeOffset.UtcNow) == true;

    /// <summary>Original Glass kit (08_Backups.png): the timeline heading carries the real number of snapshots.</summary>
    public string SnapshotsTitle => Snapshots.Count == 0
        ? "Snapshot timeline"
        : string.Create(CultureInfo.CurrentCulture, $"Snapshot timeline · {Snapshots.Count:N0}");

    public bool HasPreview => _preview is not null;

    /// <summary>U05: which saves change, what was checked, and that the current saves are kept first.</summary>
    public SafetyConfirmation? RestoreConfirmation => _preview is null
        ? null
        : SafetyConfirmation.ForRestore(PreviewTitle, _preview.Replaced.Count, _preview.Added.Count, _preview.Removed.Count,
            _preview.Problems, _preview.ResolvesPendingRestore);

    public string RestoreActionText => _preview?.ResolvesPendingRestore == true ? "Return to pre-restore saves" : "Restore these saves";

    public bool HasPendingDelete => _pendingDelete is not null;

    public string DeletePrompt => _pendingDelete is { } row
        ? $"Permanently delete \"{row.Label}\" ({row.Snapshot.FileCount} backed-up files)? Your current saves will be kept."
        : string.Empty;

    public string PreviewTitle => _preview is null ? string.Empty
        : _preview.ResolvesPendingRestore ? $"Recover from \"{_preview.Snapshot.Label}\"?"
        : $"Restore \"{_preview.Snapshot.Label}\"?";

    public string Label
    {
        get => _label;
        set => SetProperty(ref _label, value);
    }

    public string StatusText
    {
        get => _status;
        private set
        {
            if (SetProperty(ref _status, value))
            {
                OnPropertyChanged(nameof(HasStatus));
            }
        }
    }

    public bool HasStatus => StatusText.Length > 0;

    public string LocationsText
    {
        get => _locationsText;
        private set => SetProperty(ref _locationsText, value);
    }

    public string RetentionText => $"The newest {_saves.KeepUnpinned} unpinned snapshots are kept; older ones are removed only after a new snapshot is verified. Pinned snapshots are never removed automatically.";

    public bool BackupBeforeLaunch
    {
        get => _saves.BackupBeforeLaunch;
        set
        {
            if (_saves.BackupBeforeLaunch != value)
            {
                _saves.BackupBeforeLaunch = value;
                OnPropertyChanged();
            }
        }
    }

    public IAsyncRelayCommand BackUpCommand { get; }

    public IAsyncRelayCommand ConfirmRestoreCommand { get; }

    public IRelayCommand CancelRestoreCommand { get; }

    public IRelayCommand ConfirmDeleteCommand { get; }

    public IRelayCommand CancelDeleteCommand { get; }

    public void Refresh()
    {
        ClearDelete();
        Snapshots.Clear();
        var installation = _activeGame.ActiveInstallation;
        if (installation is null)
        {
            LocationsText = "Choose a game on the Games page first.";
        }
        else
        {
            foreach (var snapshot in _saves.List(installation).OrderByDescending(snapshot => snapshot.CreatedUtc).ThenByDescending(snapshot => snapshot.Id))
            {
                Snapshots.Add(new SnapshotRow(snapshot, this));
            }

            var roots = _saves.Roots(installation);
            var measuredBytes = roots.Any(root => root.Exists) ? _saves.CurrentBytes(installation) : 0;
            LocationsText = roots.Count == 0
                ? "ObsidianMM has no configured save folders for this game."
                : "Possible save folders: " + string.Join("; ", roots.Select(r => $"{r.Description} — {(r.Exists ? "folder detected" : "folder not detected")}"))
                    + (measuredBytes > 0 ? $". Measured in detected folders: {ByteSize.Format(measuredBytes)}." : ".")
                    + " A detected folder may be empty or may not contain your active saves. Snapshots cover files found in these folders.";
        }

        OnPropertyChanged(nameof(HasSnapshots));
        OnPropertyChanged(nameof(HasStaleLatestSnapshot));
        OnPropertyChanged(nameof(SnapshotsTitle));
        BackUpCommand.NotifyCanExecuteChanged();
    }

    private async Task BackUpAsync()
    {
        var installation = _activeGame.ActiveInstallation;
        if (installation is null || IsBusy)
        {
            return;
        }

        SetBusy(true);
        try
        {
            var label = Label.Trim().Length > 0 ? Label : "Save backup";
            var snapshot = await _saves.CreateAsync(installation, label, SnapshotKind.Manual, CancellationToken.None).ConfigureAwait(true);
            Label = string.Empty;
            StatusText = string.Create(CultureInfo.CurrentCulture, $"Backed up {snapshot.FileCount} save file(s) ({ByteSize.Format(snapshot.TotalBytes)}); every copy was verified.");
        }
        catch (SaveBackupException ex)
        {
            StatusText = ex.Message;
        }
        finally
        {
            SetBusy(false);
            Refresh();
        }
    }

    internal async Task PreviewRestoreAsync(SnapshotRow row)
    {
        var installation = _activeGame.ActiveInstallation;
        if (installation is null || IsBusy)
        {
            return;
        }

        ClearDelete();
        SetBusy(true);
        try
        {
            _preview = await _saves.PreviewRestoreAsync(installation, row.Snapshot.Id, CancellationToken.None).ConfigureAwait(true);
            PreviewLines.Clear();
            foreach (var problem in _preview.Problems)
            {
                PreviewLines.Add("Blocked: " + problem);
            }

            if (_preview.ChangesNothing && _preview.CanRestore)
            {
                PreviewLines.Add("Your saves already match this snapshot. Nothing would change.");
            }

            foreach (var (label, items) in new[] { ("Replace", _preview.Replaced), ("Add", _preview.Added), ("Remove", _preview.Removed) })
            {
                foreach (var item in items.Take(30))
                {
                    PreviewLines.Add($"{label}: {item}");
                }

                if (items.Count > 30)
                {
                    PreviewLines.Add(string.Create(CultureInfo.CurrentCulture, $"{label}: … and {items.Count - 30} more"));
                }
            }

            foreach (var note in _preview.Notes)
            {
                PreviewLines.Add(note);
            }

            StatusText = string.Empty;
        }
        catch (SaveBackupException ex)
        {
            StatusText = ex.Message;
            _preview = null;
        }
        finally
        {
            SetBusy(false);
            RaisePreview();
        }
    }

    private async Task RestoreAsync()
    {
        var installation = _activeGame.ActiveInstallation;
        var approved = _preview;
        if (IsBusy || installation is null || approved is not { CanRestore: true }
            || (approved.ChangesNothing && !approved.ResolvesPendingRestore))
        {
            return;
        }

        SetBusy(true);
        try
        {
            var result = await _saves.RestoreAsync(installation, approved, CancellationToken.None).ConfigureAwait(true);
            StatusText = result.Message;
        }
        catch (SaveBackupException ex)
        {
            StatusText = ex.Message;
        }
        finally
        {
            SetBusy(false);
            ClearPreview();
            Refresh();
        }
    }

    internal void TogglePin(SnapshotRow row)
    {
        if (IsBusy)
        {
            return;
        }

        try
        {
            _saves.SetPinned(row.Snapshot.Id, !row.Snapshot.Pinned);
            StatusText = row.Snapshot.Pinned ? $"\"{row.Label}\" is no longer pinned." : $"\"{row.Label}\" is pinned and will never be removed automatically.";
        }
        catch (SaveBackupException ex)
        {
            StatusText = ex.Message;
        }

        Refresh();
    }

    internal void RequestDelete(SnapshotRow row)
    {
        if (IsBusy || row.Snapshot.Pinned || row.Snapshot.InstallationId != _activeGame.ActiveInstallation?.Id)
        {
            return;
        }

        ClearPreview();
        _pendingDelete = row;
        RaiseDeleteChanged();
    }

    private void ClearDelete()
    {
        _pendingDelete = null;
        RaiseDeleteChanged();
    }

    private void RaiseDeleteChanged()
    {
        OnPropertyChanged(nameof(HasPendingDelete));
        OnPropertyChanged(nameof(DeletePrompt));
        ConfirmDeleteCommand.NotifyCanExecuteChanged();
    }

    private void Delete()
    {
        if (IsBusy || _pendingDelete is not { } row || row.Snapshot.InstallationId != _activeGame.ActiveInstallation?.Id)
        {
            return;
        }

        try
        {
            _saves.Delete(row.Snapshot.Id);
            StatusText = $"Deleted the save snapshot \"{row.Label}\". Your current saves were not touched.";
        }
        catch (SaveBackupException ex)
        {
            StatusText = ex.Message;
        }

        Refresh();
    }

    private void ClearPreview()
    {
        _preview = null;
        PreviewLines.Clear();
        RaisePreview();
    }

    private void RaisePreview()
    {
        OnPropertyChanged(nameof(HasPreview));
        OnPropertyChanged(nameof(PreviewTitle));
        OnPropertyChanged(nameof(RestoreConfirmation));
        OnPropertyChanged(nameof(RestoreActionText));
        ConfirmRestoreCommand.NotifyCanExecuteChanged();
        CancelRestoreCommand.NotifyCanExecuteChanged();
    }

    private void SetBusy(bool busy)
    {
        _busy = busy;
        if (_context is null)
        {
            RaiseCommands();
        }
        else
        {
            _context.IsBusy = busy;
        }
    }

    private void RaiseCommands()
    {
        BackUpCommand.NotifyCanExecuteChanged();
        ConfirmRestoreCommand.NotifyCanExecuteChanged();
        ConfirmDeleteCommand.NotifyCanExecuteChanged();
        foreach (var row in Snapshots)
        {
            row.PinCommand.NotifyCanExecuteChanged();
            row.RestoreCommand.NotifyCanExecuteChanged();
            row.DeleteCommand.NotifyCanExecuteChanged();
        }
    }
}
