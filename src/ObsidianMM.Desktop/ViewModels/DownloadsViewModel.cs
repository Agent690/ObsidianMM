using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ObsidianMM.Core.Downloads;
using ObsidianMM.Core.Tasks;
using ObsidianMM.Core.Text;
using ObsidianMM.Desktop.Controls;
using ObsidianMM.Providers.Nexus;

namespace ObsidianMM.Desktop.ViewModels;

/// <summary>One download in the queue, with the actions that make sense for its state.</summary>
public sealed class DownloadQueueRow : ObservableObject
{
    private long _bytesDone;

    public DownloadQueueRow(DownloadJob job, string? libraryPath, DownloadsViewModel owner)
    {
        Job = job;
        LibraryPath = libraryPath;
        _bytesDone = Math.Max(0, job.BytesDone);
        CancelCommand = new RelayCommand(() => owner.Cancel(job.Id), () =>
            job.State is DownloadState.Pending or DownloadState.Running
            || (job.State == DownloadState.Waiting && owner.CanCancel(job.Id)));
        RetryCommand = new RelayCommand(() => owner.Retry(job), () => owner.CanRetry(job));
        CheckCommand = new RelayCommand(() => owner.Check(libraryPath!), () => libraryPath is not null);
    }

    public DownloadJob Job { get; }

    public string? LibraryPath { get; }

    public string Name => Job.FileName.Length > 0 ? Job.FileName : Job.Source;

    public string State => Job.State switch
    {
        DownloadState.Pending => "Queued",
        DownloadState.Running => "Downloading",
        DownloadState.Waiting => "Waiting",
        DownloadState.Failed => "Failed",
        DownloadState.Cancelled => "Cancelled",
        DownloadState.RecoveryBlocked => "Needs restart",
        _ => LibraryPath is null ? "Missing from library" : "Downloaded",
    };

    public TaskState TaskState => Job.State switch
    {
        DownloadState.Pending => TaskState.Pending,
        DownloadState.Running => TaskState.Running,
        DownloadState.Waiting => TaskState.Waiting,
        DownloadState.Cancelled => TaskState.Cancelled,
        DownloadState.RecoveryBlocked => TaskState.RecoveryBlocked,
        DownloadState.Completed when LibraryPath is not null => TaskState.Completed,
        _ => TaskState.Failed,
    };

    public StatusKind Kind => TaskItemViewModel.KindOf(TaskState);

    public bool IsRunning => Job.State == DownloadState.Running;

    public bool IsProgressIndeterminate => Job.BytesTotal is not > 0;

    public double ProgressPercent => Job.BytesTotal is > 0 and { } total
        ? Math.Clamp(100.0 * _bytesDone / total, 0, 100)
        : 0;

    public string ProgressText => Job.BytesTotal is > 0 and { } total
        ? string.Create(CultureInfo.CurrentCulture, $"{ByteSize.FormatProgress(_bytesDone)} of {ByteSize.FormatProgress(total)} ({ProgressPercent:0}%)")
        : ByteSize.FormatProgress(_bytesDone);

    public string IssueText => Job.Error ?? (Job.State == DownloadState.Completed && LibraryPath is null
        ? "The saved archive could not be verified in the library."
        : string.Empty);

    public bool HasIssue => IssueText.Length > 0;

    public string Detail => HasIssue ? ProgressText + " · " + IssueText : ProgressText;

    public bool NeedsFreshLink => TaskState is TaskState.Failed or TaskState.Waiting or TaskState.Cancelled or TaskState.RecoveryBlocked
        && !CanRetry;

    public bool CanCancel => CancelCommand.CanExecute(null);

    public bool CanRetry => RetryCommand.CanExecute(null);

    public bool CanCheck => LibraryPath is not null;

    public IRelayCommand CancelCommand { get; }

    public IRelayCommand RetryCommand { get; }

    public IRelayCommand CheckCommand { get; }

    public void ShowProgress(long bytes)
    {
        if (SetProperty(ref _bytesDone, Math.Max(0, bytes), nameof(ProgressPercent)))
        {
            OnPropertyChanged(nameof(ProgressText));
            OnPropertyChanged(nameof(Detail));
        }
    }
}

/// <summary>An archive found in a watched folder, already copied into the library.</summary>
public sealed class FoundArchiveRow(FoundArchive archive, string? libraryPath, DownloadsViewModel owner)
{
    public FoundArchive Archive { get; } = archive;

    public string Name => Archive.FileName;

    public string Detail => string.Create(CultureInfo.CurrentCulture,
        $"{ByteSize.FormatProgress(Archive.SizeBytes)} · from {Archive.FolderPath} · {Archive.FoundUtc.ToLocalTime():g}");

    public bool CanCheck => libraryPath is not null;

    public IRelayCommand CheckCommand { get; } = new RelayCommand(() => owner.Check(libraryPath!), () => libraryPath is not null);

    public IRelayCommand DismissCommand { get; } = new RelayCommand(() => owner.Dismiss(archive.Id));
}

/// <summary>
/// Downloads page (Phase 13): the persistent download queue and the watched download folders. Everything here ends in
/// the library; installing always goes through My Mods (check, preview, approval).
/// </summary>
public sealed class DownloadsViewModel : ObservableObject
{
    private readonly IDownloadQueue _queue;
    private readonly IWatchedFolderStore _folders;
    private readonly IDownloadFolderScanner? _scanner;
    private readonly IFolderPicker _picker;
    private readonly Action<Action> _dispatch;
    private WatchedFolder? _pendingFolderRemoval;
    private string _statusText = string.Empty;

    public DownloadsViewModel(IDownloadQueue queue, IWatchedFolderStore folders, IDownloadFolderScanner? scanner, IFolderPicker picker,
        Action<Action>? dispatch = null)
    {
        ArgumentNullException.ThrowIfNull(queue);
        ArgumentNullException.ThrowIfNull(folders);
        ArgumentNullException.ThrowIfNull(picker);
        _queue = queue;
        _folders = folders;
        _scanner = scanner;
        _picker = picker;
        _dispatch = dispatch ?? (a => a());

        AddFolderCommand = new RelayCommand(AddFolder);
        RemoveFolderCommand = new RelayCommand<WatchedFolder>(RequestFolderRemoval);
        ConfirmRemoveFolderCommand = new RelayCommand(RemoveFolder, () => HasPendingFolderRemoval);
        CancelRemoveFolderCommand = new RelayCommand(ClearFolderRemoval);
        ScanNowCommand = new AsyncRelayCommand(ScanNowAsync, () => _scanner is not null && Folders.Count > 0);

        _queue.Changed += (_, update) => _dispatch(() => OnQueueChanged(update));
        if (_scanner is not null)
        {
            _scanner.Found += (_, report) => _dispatch(() =>
            {
                StatusText = string.Create(CultureInfo.CurrentCulture, $"Found {report.Imported} new archive(s) in your watched folders.");
                RefreshFound();
            });
        }

        Refresh();
    }

    /// <summary>Raised with a library path when the user wants to check an archive in My Mods.</summary>
    public event EventHandler<string>? ArchiveReady;

    public ObservableCollection<DownloadQueueRow> Queue { get; } = [];

    public ObservableCollection<WatchedFolder> Folders { get; } = [];

    public ObservableCollection<FoundArchiveRow> Found { get; } = [];

    public IRelayCommand AddFolderCommand { get; }

    public IRelayCommand<WatchedFolder> RemoveFolderCommand { get; }

    public IRelayCommand ConfirmRemoveFolderCommand { get; }

    public IRelayCommand CancelRemoveFolderCommand { get; }

    public bool HasPendingFolderRemoval => _pendingFolderRemoval is not null;

    public string RemoveFolderPrompt => _pendingFolderRemoval is { } folder
        ? $"Stop watching “{folder.Path}”? Existing files and library copies stay where they are."
        : string.Empty;

    public IAsyncRelayCommand ScanNowCommand { get; }

    public bool HasFolders => Folders.Count > 0;

    public bool HasFound => Found.Count > 0;

    // Original Glass kit (10_Downloads.png): section headings carry their real counts, or just the name when empty.
    public string QueueTitle => Queue.Count == 0 ? "Queue" : string.Create(CultureInfo.CurrentCulture, $"Queue · {Queue.Count:N0}");

    public string FoundTitle => Found.Count == 0 ? "Found archives" : string.Create(CultureInfo.CurrentCulture, $"Found archives · {Found.Count:N0}");

    public string StatusText
    {
        get => _statusText;
        private set
        {
            if (SetProperty(ref _statusText, value))
            {
                OnPropertyChanged(nameof(HasStatus));
            }
        }
    }

    public bool HasStatus => StatusText.Length > 0;

    public void Refresh()
    {
        RefreshQueue();
        RefreshFolders();
        RefreshFound();
    }

    internal bool CanCancel(long jobId) => _queue.CanCancel(jobId);

    internal void Cancel(long jobId)
    {
        StatusText = _queue.Cancel(jobId) ? "Cancelled. The part already downloaded is kept for a later resume." : "That download is not running.";
        RefreshQueue();
    }

    internal bool CanRetry(DownloadJob job) => _queue.CanRetry(job);

    internal void Retry(DownloadJob job)
    {
        StatusText = CanRetry(job) ? _queue.Retry(job.Id).Message : "Get a new link from the mod’s Files tab on Nexus Mods.";
        RefreshQueue();
    }

    internal void Check(string libraryPath) => ArchiveReady?.Invoke(this, libraryPath);

    internal void Dismiss(long foundId)
    {
        _folders.Dismiss(foundId);
        RefreshFound();
    }

    private void OnQueueChanged(QueueUpdate update)
    {
        var row = Queue.FirstOrDefault(r => r.Job.Id == update.Job.Id);
        if (row is not null && row.Job.State == update.Job.State && update.Job.State == DownloadState.Running)
        {
            if (row.Job.BytesTotal != update.Job.BytesTotal || row.Job.FileName != update.Job.FileName || row.Job.Error != update.Job.Error)
            {
                // The provider can learn the file name and size after a job starts.
                Queue[Queue.IndexOf(row)] = new DownloadQueueRow(update.Job with { BytesDone = update.BytesDone }, null, this);
            }
            else
            {
                row.ShowProgress(update.BytesDone);
            }
            return;
        }

        RefreshQueue();
    }

    private void RefreshQueue()
    {
        Queue.Clear();
        foreach (var job in _queue.Recent(30))
        {
            Queue.Add(new DownloadQueueRow(job, _queue.LibraryPathFor(job), this));
        }

        OnPropertyChanged(nameof(QueueTitle));
    }

    private void RefreshFolders()
    {
        ClearFolderRemoval();
        Folders.Clear();
        foreach (var folder in _folders.ListFolders())
        {
            Folders.Add(folder);
        }

        OnPropertyChanged(nameof(HasFolders));
        ScanNowCommand.NotifyCanExecuteChanged();
    }

    private void RefreshFound()
    {
        Found.Clear();
        foreach (var archive in _folders.ListFound(30))
        {
            Found.Add(new FoundArchiveRow(archive, _scanner?.LibraryPathFor(archive), this));
        }

        OnPropertyChanged(nameof(HasFound));
        OnPropertyChanged(nameof(FoundTitle));
    }

    private void AddFolder()
    {
        var path = _picker.PickFolder("Choose a folder to watch for downloaded mods");
        if (string.IsNullOrWhiteSpace(path))
        {
            return;
        }

        try
        {
            var folder = _folders.AddFolder(path);
            StatusText = "Watching " + folder.Path + ". Finished .zip, .7z and .rar files there are copied into the library (your files are not moved).";
            _scanner?.Restart();
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or IOException)
        {
            StatusText = ex.Message;
        }

        RefreshFolders();
    }

    private void RequestFolderRemoval(WatchedFolder? folder)
    {
        if (folder is not null && Folders.Contains(folder))
        {
            SetPendingFolderRemoval(folder);
        }
    }

    private void ClearFolderRemoval() => SetPendingFolderRemoval(null);

    private void SetPendingFolderRemoval(WatchedFolder? folder)
    {
        if (SetProperty(ref _pendingFolderRemoval, folder, nameof(HasPendingFolderRemoval)))
        {
            OnPropertyChanged(nameof(RemoveFolderPrompt));
            ConfirmRemoveFolderCommand.NotifyCanExecuteChanged();
        }
    }

    private void RemoveFolder()
    {
        if (_pendingFolderRemoval is not { } folder)
        {
            return;
        }

        ClearFolderRemoval();
        _folders.RemoveFolder(folder.Id);
        _scanner?.Restart();
        StatusText = "Stopped watching " + folder.Path + ".";
        RefreshFolders();
    }

    private async Task ScanNowAsync()
    {
        if (_scanner is null)
        {
            return;
        }

        try
        {
            var report = await _scanner.ReconcileAsync().ConfigureAwait(true);
            StatusText = report.Unstable > 0
                ? string.Create(CultureInfo.CurrentCulture, $"{report.Imported} new, {report.Unstable} still being written; they are picked up when finished.")
                : string.Create(CultureInfo.CurrentCulture, $"{report.Imported} new, {report.Duplicates} already known.");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            StatusText = ex.Message;
        }

        RefreshFound();
    }
}
