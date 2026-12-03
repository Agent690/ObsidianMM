namespace ObsidianMM.Integration.Tests;

/// <summary>Obsidian Glass V2, U11: the Task Center drawer and its Tasks button in MainWindow.xaml.</summary>
public class TaskCenterXamlTests
{
    [Theory]
    [InlineData("Command=\"{Binding Tasks.OpenCommand}\"")]
    [InlineData("Text=\"{Binding TasksButtonText}\"")]
    [InlineData("Visibility=\"{Binding Tasks.IsOpen, Converter={StaticResource BoolToVisibility}}\"")]
    [InlineData("AutomationProperties.Name=\"Task Center\"")]
    [InlineData("ItemsSource=\"{Binding Tabs}\"")]
    [InlineData("SelectedItem=\"{Binding SelectedTab, Mode=TwoWay}\"")]
    [InlineData("ItemsSource=\"{Binding VisibleTasks}\"")]
    [InlineData("Command=\"{Binding CancelCommand}\"")]
    [InlineData("Command=\"{Binding RetryCommand}\"")]
    [InlineData("Text=\"{Binding EmptyTabText}\"")]
    public void The_task_center_is_in_the_window(string markup) =>
        Assert.Contains(markup, File.ReadAllText(Path.Combine(FindRepositoryRoot(), "src", "ObsidianMM.Desktop", "MainWindow.xaml")),
            StringComparison.Ordinal);

    [Fact]
    public void The_task_center_offers_no_pause_because_the_queue_has_none() =>
        Assert.DoesNotContain("Pause", File.ReadAllText(Path.Combine(FindRepositoryRoot(), "src", "ObsidianMM.Desktop", "MainWindow.xaml")),
            StringComparison.Ordinal);

    private static string FindRepositoryRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "ObsidianMM.slnx")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        throw new InvalidOperationException("Repository root not found.");
    }
}
