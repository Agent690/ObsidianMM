using System.Collections.ObjectModel;
using System.Collections.Specialized;
using CommunityToolkit.Mvvm.ComponentModel;
using ObsidianMM.Core.Tasks;

namespace ObsidianMM.Desktop.ViewModels;

public sealed class TaskItemViewModel(string title, TaskState state) : ObservableObject
{
    private TaskState _state = state;

    public string Title { get; } = title;

    public TaskState State
    {
        get => _state;
        set => SetProperty(ref _state, value);
    }

    // U11 placeholders until the implementation (tests first).
    public TaskGroup Group => TaskGroup.Active;

    public string StateText => string.Empty;

    public string Detail => string.Empty;

    public bool CanCancel => false;

    public bool CanRetry => false;

    public CommunityToolkit.Mvvm.Input.IRelayCommand? CancelCommand => null;

    public CommunityToolkit.Mvvm.Input.IRelayCommand? RetryCommand => null;
}

/// <summary>The Task Center's tabs.</summary>
public enum TaskGroup
{
    Active,
    Queued,
    Completed,
    Failed,
}

/// <summary>One tab of the Task Center: its group and its title with the count.</summary>
public sealed record TaskGroupTab(TaskGroup Group, string Title);

/// <summary>
/// Task panel shown in the right rail. The persistent task engine arrives with storage (Phase 04)
/// and deployment (Phase 07); until then the list is genuinely empty, never filled with sample data.
/// </summary>
public sealed class TaskCenterViewModel : ObservableObject
{
    public TaskCenterViewModel()
    {
        Tasks.CollectionChanged += OnTasksChanged;
    }

    public ObservableCollection<TaskItemViewModel> Tasks { get; } = [];

    public bool HasTasks => Tasks.Count > 0;

    public string EmptyMessage => "No background tasks. Installs, downloads and backups will appear here once they exist.";

    // U11 placeholders until the implementation (tests first).
    public IReadOnlyList<TaskGroupTab> Tabs { get; } = [];

    public TaskGroupTab? SelectedTab { get; set; }

    public ObservableCollection<TaskItemViewModel> VisibleTasks { get; } = [];

    public bool HasVisibleTasks => false;

    public string EmptyTabText => string.Empty;

    public int ActiveCount => 0;

    public bool IsOpen => false;

    public CommunityToolkit.Mvvm.Input.IRelayCommand OpenCommand { get; } = new CommunityToolkit.Mvvm.Input.RelayCommand(() => { });

    public CommunityToolkit.Mvvm.Input.IRelayCommand CloseCommand { get; } = new CommunityToolkit.Mvvm.Input.RelayCommand(() => { });

    public void Attach(DownloadsViewModel? downloads, MyModsViewModel myMods)
    {
    }

    private void OnTasksChanged(object? sender, NotifyCollectionChangedEventArgs e) =>
        OnPropertyChanged(nameof(HasTasks));
}
