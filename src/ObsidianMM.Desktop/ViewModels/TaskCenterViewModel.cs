using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ObsidianMM.Core.Downloads;
using ObsidianMM.Core.Tasks;
using ObsidianMM.Desktop.Controls;

namespace ObsidianMM.Desktop.ViewModels;

/// <summary>The Task Center's tabs (Obsidian Glass V2, U11).</summary>
public enum TaskGroup
{
    /// <summary>Running now.</summary>
    Active,

    /// <summary>Waiting to start or to continue.</summary>
    Queued,

    Completed,

    /// <summary>Failed, cancelled or stopped by a restart: each can be retried where its source allows it.</summary>
    Failed,
}

/// <summary>One tab of the Task Center: its group and its title with the count ("Queued 2").</summary>
public sealed record TaskGroupTab(TaskGroup Group, string Title);

/// <summary>
/// One task: a download from the queue or a change being applied on My Mods. Cancel and retry are the source's own
/// commands; a task without them offers neither. Nothing offers a pause, because no source has one.
/// </summary>
public sealed class TaskItemViewModel : ObservableObject
{
    private TaskState _state;
    private string _detail;

    public TaskItemViewModel(string title, TaskState state, string stateText = "", string detail = "",
        IRelayCommand? cancelCommand = null, IRelayCommand? retryCommand = null)
    {
        Title = title;
        _state = state;
        StateText = stateText.Length > 0 ? stateText : state.ToString();
        _detail = detail;
        CancelCommand = cancelCommand;
        RetryCommand = retryCommand;
    }

    public string Title { get; }

    public TaskState State
    {
        get => _state;
        set
        {
            if (SetProperty(ref _state, value))
            {
                OnPropertyChanged(nameof(Group));
                OnPropertyChanged(nameof(Kind));
            }
        }
    }

    public TaskGroup Group => GroupOf(State);

    /// <summary>The status pill's kind: icon and colour with the state's words.</summary>
    public StatusKind Kind => State switch
    {
        TaskState.Completed => StatusKind.Success,
        TaskState.Failed or TaskState.RecoveryBlocked => StatusKind.Error,
        TaskState.Waiting or TaskState.Cancelled => StatusKind.Warning,
        _ => StatusKind.Neutral,
    };

    /// <summary>The state in the source's own words ("Downloading", "Waiting", "Needs restart").</summary>
    public string StateText { get; }

    /// <summary>Progress or the reason it stopped.</summary>
    public string Detail
    {
        get => _detail;
        set => SetProperty(ref _detail, value);
    }

    public IRelayCommand? CancelCommand { get; }

    public IRelayCommand? RetryCommand { get; }

    public bool CanCancel => CancelCommand?.CanExecute(null) == true;

    public bool CanRetry => RetryCommand?.CanExecute(null) == true;

    public static TaskGroup GroupOf(TaskState state) => state switch
    {
        TaskState.Running => TaskGroup.Active,
        TaskState.Pending or TaskState.Waiting => TaskGroup.Queued,
        TaskState.Completed => TaskGroup.Completed,
        _ => TaskGroup.Failed,
    };
}

/// <summary>
/// Task Center (Obsidian Glass V2, U11): a drawer from the top bar's Tasks button, closed by default, with Active,
/// Queued, Completed and Failed tabs. Real tasks only: the download queue and a change being applied on My Mods.
/// </summary>
public sealed class TaskCenterViewModel : ObservableObject
{
    private static readonly TaskGroup[] Groups = [TaskGroup.Active, TaskGroup.Queued, TaskGroup.Completed, TaskGroup.Failed];

    private readonly List<(DownloadQueueRow Row, TaskItemViewModel Item)> _downloadItems = [];
    private DownloadsViewModel? _downloads;
    private MyModsViewModel? _myMods;
    private TaskGroupTab? _selectedTab;
    private bool _isOpen;

    public TaskCenterViewModel()
    {
        Tasks.CollectionChanged += OnTasksChanged;
        OpenCommand = new RelayCommand(() => IsOpen = true);
        CloseCommand = new RelayCommand(() => IsOpen = false);
        Tabs = new ObservableCollection<TaskGroupTab>(Groups.Select(g => new TaskGroupTab(g, TabTitle(g, 0))));
        _selectedTab = Tabs[0];
    }

    public ObservableCollection<TaskItemViewModel> Tasks { get; } = [];

    public bool HasTasks => Tasks.Count > 0;

    public string EmptyMessage => "No background tasks. Downloads and changes being applied appear here while they run.";

    public ObservableCollection<TaskGroupTab> Tabs { get; }

    public TaskGroupTab? SelectedTab
    {
        get => _selectedTab;
        set
        {
            // The segmented control clears its selection while its items are replaced; keep the group.
            if (value is not null && SetProperty(ref _selectedTab, value))
            {
                RefreshVisible();
            }
        }
    }

    /// <summary>The tasks of the chosen tab, newest source order kept.</summary>
    public ObservableCollection<TaskItemViewModel> VisibleTasks { get; } = [];

    public bool HasVisibleTasks => VisibleTasks.Count > 0;

    public string EmptyTabText => (SelectedTab?.Group ?? TaskGroup.Active) switch
    {
        TaskGroup.Active => "Nothing is running.",
        TaskGroup.Queued => "Nothing is waiting.",
        TaskGroup.Completed => "Nothing has finished yet.",
        _ => "Nothing has failed.",
    };

    /// <summary>Tasks running now; the top bar's Tasks button and the status bar show it.</summary>
    public int ActiveCount => Tasks.Count(t => t.State == TaskState.Running);

    public bool IsOpen
    {
        get => _isOpen;
        set => SetProperty(ref _isOpen, value);
    }

    public IRelayCommand OpenCommand { get; }

    public IRelayCommand CloseCommand { get; }

    /// <summary>Follows the download queue and the My Mods busy flag from now on.</summary>
    public void Attach(DownloadsViewModel? downloads, MyModsViewModel myMods)
    {
        ArgumentNullException.ThrowIfNull(myMods);
        _downloads = downloads;
        _myMods = myMods;
        if (downloads is not null)
        {
            downloads.Queue.CollectionChanged += (_, _) => Rebuild();
        }

        myMods.Context.BusyChanged += (_, _) => Rebuild();
        Rebuild();
    }

    private static string TabTitle(TaskGroup group, int count) =>
        string.Create(CultureInfo.CurrentCulture, $"{group} {count}");

    private static TaskState StateOf(DownloadState state) => state switch
    {
        DownloadState.Pending => TaskState.Pending,
        DownloadState.Running => TaskState.Running,
        DownloadState.Waiting => TaskState.Waiting,
        DownloadState.Failed => TaskState.Failed,
        DownloadState.Cancelled => TaskState.Cancelled,
        DownloadState.RecoveryBlocked => TaskState.RecoveryBlocked,
        _ => TaskState.Completed,
    };

    private void Rebuild()
    {
        foreach (var (row, _) in _downloadItems)
        {
            row.PropertyChanged -= OnDownloadRowChanged;
        }

        _downloadItems.Clear();
        Tasks.Clear();

        if (_myMods?.Context.IsBusy == true)
        {
            Tasks.Add(new TaskItemViewModel("Applying a change on My Mods", TaskState.Running, "Running",
                "The plan on My Mods shows each step. Wait until it finishes."));
        }

        foreach (var row in _downloads?.Queue ?? [])
        {
            var item = new TaskItemViewModel(row.Name, StateOf(row.Job.State), row.State, row.Detail, row.CancelCommand, row.RetryCommand);
            row.PropertyChanged += OnDownloadRowChanged;
            _downloadItems.Add((row, item));
            Tasks.Add(item);
        }

        var selected = SelectedTab?.Group ?? TaskGroup.Active;
        for (var i = 0; i < Groups.Length; i++)
        {
            Tabs[i] = new TaskGroupTab(Groups[i], TabTitle(Groups[i], Tasks.Count(t => t.Group == Groups[i])));
        }

        _selectedTab = Tabs.First(t => t.Group == selected);
        OnPropertyChanged(nameof(SelectedTab));
        OnPropertyChanged(nameof(ActiveCount));
        RefreshVisible();
    }

    private void OnDownloadRowChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(DownloadQueueRow.Detail) && _downloadItems.FirstOrDefault(d => ReferenceEquals(d.Row, sender)) is { Item: { } item, Row: { } row })
        {
            item.Detail = row.Detail;
        }
    }

    private void RefreshVisible()
    {
        VisibleTasks.Clear();
        var group = SelectedTab?.Group ?? TaskGroup.Active;
        foreach (var task in Tasks.Where(t => t.Group == group))
        {
            VisibleTasks.Add(task);
        }

        OnPropertyChanged(nameof(HasVisibleTasks));
        OnPropertyChanged(nameof(EmptyTabText));
    }

    private void OnTasksChanged(object? sender, NotifyCollectionChangedEventArgs e) =>
        OnPropertyChanged(nameof(HasTasks));
}
