using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ObsidianMM.Core.Downloads;
using ObsidianMM.Providers.Nexus;

namespace ObsidianMM.Desktop.ViewModels;

/// <summary>One download in the queue, with the actions that make sense for its state.</summary>
public sealed class DownloadQueueRow : ObservableObject
{
    private string _detail;

    public DownloadQueueRow(DownloadJob job, string? libraryPath, DownloadsViewModel owner)
    {
        Job = job;
        LibraryPath = libraryPath;
        _detail = Describe(job, job.BytesDone);
        CancelCommand = new RelayCommand(() => owner.Cancel(job.Id), () => job.IsActive);
        RetryCommand = new RelayCommand(() => owner.Retry(job.Id),
            () => job.State is DownloadState.Failed or DownloadState.Waiting or DownloadState.Cancelled or DownloadState.RecoveryBlocked);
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

    public string Detail
    {
        get => _detail;
        private set => SetProperty(ref _detail, value);
    }

    public bool CanCancel => Job.IsActive;

    public bool CanRetry => RetryCommand.CanExecute(null);

    public bool CanCheck => LibraryPath is not null;

    public IRelayCommand CancelCommand { get; }

    public IRelayCommand RetryCommand { get; }

    public IRelayCommand CheckCommand { get; }

    public void ShowProgress(long bytes) => Detail = Describe(Job, bytes);

    private static string Describe(DownloadJob job, long bytes)
    {
        var size = job.BytesTotal is { } total and > 0
            ? string.Create(CultureInfo.CurrentCulture, $"{SizeText(bytes)} of {SizeText(total)} ({100.0 * bytes / total:0}%)")
            : SizeText(bytes);
        return job.Error is { Length: > 0 } error ? size + " · " + error : size;
    }

    internal static string SizeText(long bytes) => bytes switch
    {
        < 1024 => string.Create(CultureInfo.CurrentCulture, $"{bytes} B"),
        < 1024 * 1024 => string.Create(CultureInfo.CurrentCulture, $"{bytes / 1024.0:0} KB"),
        < 1024L * 1024 * 1024 => string.Create(CultureInfo.CurrentCulture, $"{bytes / (1024.0 * 1024):0.0} MB"),
        _ => string.Create(CultureInfo.CurrentCulture, $"{bytes / (1024.0 * 1024 * 1024):0.00} GB"),
    };
}

/// <summary>An archive found in a watched folder, already copied into the library.</summary>
public sealed class FoundArchiveRow(FoundArchive archive, string? libraryPath, DownloadsViewModel owner)
{
    public FoundArchive Archive { get; } = archive;

    public string Name => Archive.FileName;

    public string Detail => string.Create(CultureInfo.CurrentCulture,
        $"{DownloadQueueRow.SizeText(Archive.SizeBytes)} · from {Archive.FolderPath} · {Archive.FoundUtc.ToLocalTime():g}");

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
        RemoveFolderCommand = new RelayCommand<WatchedFolder>(RemoveFolder);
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

    public IAsyncRelayCommand ScanNowCommand { get; }

    public bool HasQueue => Queue.Count > 0;

    public bool HasFolders => Folders.Count > 0;

    public bool HasFound => Found.Count > 0;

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

    internal void Cancel(long jobId)
    {
        StatusText = _queue.Cancel(jobId) ? "Cancelled. The part already downloaded is kept for a later resume." : "That download is not running.";
        RefreshQueue();
    }

    internal void Retry(long jobId)
    {
        StatusText = _queue.Retry(jobId).Message;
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
            row.ShowProgress(update.BytesDone); // Progress only: no list rebuild.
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

        OnPropertyChanged(nameof(HasQueue));
    }

    private void RefreshFolders()
    {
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

    private void RemoveFolder(WatchedFolder? folder)
    {
        if (folder is null)
        {
            return;
        }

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
