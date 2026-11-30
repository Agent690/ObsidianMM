using System.Collections.ObjectModel;
using System.Collections.Specialized;
using CommunityToolkit.Mvvm.ComponentModel;

namespace ObsidianMM.Desktop.ViewModels;

/// <summary>States from docs/SMART_MOD_ENGINE.md (persistent queue).</summary>
public enum TaskState
{
    Pending,
    Running,
    Waiting,
    Failed,
    Cancelled,
    Completed,
    RecoveryBlocked,
}

public sealed class TaskItemViewModel(string title, TaskState state) : ObservableObject
{
    private TaskState _state = state;

    public string Title { get; } = title;

    public TaskState State
    {
        get => _state;
        set => SetProperty(ref _state, value);
    }
}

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

    private void OnTasksChanged(object? sender, NotifyCollectionChangedEventArgs e) =>
        OnPropertyChanged(nameof(HasTasks));
}
