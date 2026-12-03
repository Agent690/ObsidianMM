using ObsidianMM.Core.Downloads;
using ObsidianMM.Core.Tasks;
using ObsidianMM.Desktop.ViewModels;
using static ObsidianMM.Desktop.Tests.DownloadsViewModelTests;

namespace ObsidianMM.Desktop.Tests;

/// <summary>
/// Obsidian Glass V2, U11: the Task Center drawer. Real tasks only: downloads from the queue and a change being applied
/// on My Mods. Cancel and retry go to the queue; nothing offers a pause, because the queue has none.
/// </summary>
public class TaskCenterTests
{
    private static DownloadJob Job(long id, DownloadState state, string? error = null) =>
        new(id, "nexus", $"nxm://blackmythwukong/mods/1/files/{id}", $"File{id}.zip", state, 2 * 1024 * 1024, 1024 * 1024,
            state == DownloadState.Completed ? new string('a', 64) : null, error, DateTimeOffset.UtcNow);

    private static (TaskCenterViewModel Tasks, FakeQueue Queue, MyModsViewModel MyMods) Create(params DownloadJob[] jobs)
    {
        var queue = new FakeQueue(jobs);
        var downloads = new DownloadsViewModel(queue, new FakeFolders(), null, new FakeFolderPicker());
        var myMods = TestShell.CreateMyMods();
        var tasks = new TaskCenterViewModel();
        tasks.Attach(downloads, myMods);
        return (tasks, queue, myMods);
    }

    private static (TaskCenterViewModel Tasks, FakeQueue Queue, MyModsViewModel MyMods) CreateAllStates() => Create(
        Job(1, DownloadState.Running),
        Job(2, DownloadState.Pending),
        Job(3, DownloadState.Waiting, "Link expired."),
        Job(4, DownloadState.Completed),
        Job(5, DownloadState.Failed, "The server stopped answering."),
        Job(6, DownloadState.Cancelled));

    [Fact]
    public void Downloads_are_grouped_into_active_queued_completed_and_failed()
    {
        var (tasks, _, _) = CreateAllStates();

        Assert.Equal(new[] { TaskGroup.Active, TaskGroup.Queued, TaskGroup.Completed, TaskGroup.Failed }, tasks.Tabs.Select(t => t.Group));
        Assert.Equal(new[] { "Active 1", "Queued 2", "Completed 1", "Failed 2" }, tasks.Tabs.Select(t => t.Title));
        Assert.Equal(1, tasks.ActiveCount);
        Assert.Equal(TaskGroup.Active, tasks.SelectedTab!.Group);
        Assert.Equal(new[] { "File1.zip" }, tasks.VisibleTasks.Select(t => t.Title));
    }

    [Fact]
    public void Choosing_a_tab_shows_its_tasks_with_their_state_and_reason()
    {
        var (tasks, _, _) = CreateAllStates();

        tasks.SelectedTab = tasks.Tabs.Single(t => t.Group == TaskGroup.Failed);

        Assert.Equal(new[] { "File5.zip", "File6.zip" }, tasks.VisibleTasks.Select(t => t.Title));
        var failed = tasks.VisibleTasks[0];
        Assert.Equal("Failed", failed.StateText);
        Assert.Contains("The server stopped answering.", failed.Detail, StringComparison.Ordinal);
        Assert.Equal("Cancelled", tasks.VisibleTasks[1].StateText);
    }

    [Fact]
    public void Cancel_and_retry_go_to_the_download_queue_and_only_where_they_apply()
    {
        var (tasks, queue, _) = CreateAllStates();
        var running = tasks.Tasks.Single(t => t.Title == "File1.zip");
        var failed = tasks.Tasks.Single(t => t.Title == "File5.zip");
        var done = tasks.Tasks.Single(t => t.Title == "File4.zip");

        Assert.True(running.CanCancel);
        Assert.False(running.CanRetry);
        running.CancelCommand!.Execute(null);
        Assert.Equal(1, queue.Cancelled);

        Assert.True(failed.CanRetry);
        failed.RetryCommand!.Execute(null);
        Assert.Equal(1, queue.Retried);

        Assert.False(done.CanCancel);
        Assert.False(done.CanRetry);
    }

    [Fact]
    public void A_change_being_applied_on_my_mods_is_an_active_task_while_it_runs()
    {
        var (tasks, _, myMods) = Create();
        Assert.Equal(0, tasks.ActiveCount);

        myMods.Context.IsBusy = true;

        var change = Assert.Single(tasks.Tasks);
        Assert.Equal(TaskState.Running, change.State);
        Assert.Equal(TaskGroup.Active, change.Group);
        Assert.Equal("Applying a change on My Mods", change.Title);
        Assert.False(change.CanCancel);
        Assert.Equal(1, tasks.ActiveCount);

        myMods.Context.IsBusy = false;
        Assert.Empty(tasks.Tasks);
    }

    [Fact]
    public void Each_tab_says_when_it_is_empty()
    {
        var (tasks, _, _) = Create();

        Assert.Equal("Nothing is running.", tasks.EmptyTabText);
        tasks.SelectedTab = tasks.Tabs.Single(t => t.Group == TaskGroup.Failed);
        Assert.Equal("Nothing has failed.", tasks.EmptyTabText);
        Assert.False(tasks.HasVisibleTasks);
    }

    [Fact]
    public void The_drawer_is_closed_until_opened_and_the_tasks_button_shows_the_running_count()
    {
        var queue = new FakeQueue(Job(1, DownloadState.Running));
        var downloads = new DownloadsViewModel(queue, new FakeFolders(), null, new FakeFolderPicker());
        var shell = new ShellViewModel(new TaskCenterViewModel(), new AppearanceViewModel(new FakeSettingsStore(), new FakeThemeApplier()),
            TestShell.CreateGames(), TestShell.CreateMyMods(), downloads: downloads);

        Assert.False(shell.Tasks.IsOpen);
        Assert.Equal("Tasks 1", shell.TasksButtonText);
        Assert.Equal("1 task running", shell.StatusTasksText);

        shell.OpenGameSwitcherCommand.Execute(null);
        shell.Tasks.OpenCommand.Execute(null);
        Assert.True(shell.Tasks.IsOpen);
        Assert.False(shell.IsGameSwitcherOpen);

        shell.CloseDropDownsCommand.Execute(null);
        Assert.False(shell.Tasks.IsOpen);
    }

    [Fact]
    public void Without_running_tasks_the_button_just_says_tasks()
    {
        var shell = TestShell.Create();

        Assert.Equal("Tasks", shell.TasksButtonText);
    }
}
