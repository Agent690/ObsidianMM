using System.Xml.Linq;

namespace ObsidianMM.Integration.Tests;

public sealed class BackupsDiagnosticsXamlTests
{
    private static readonly XNamespace Wpf = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";

    [Fact]
    public void Restore_actions_are_outside_the_scrolling_preview()
    {
        var preview = Assert.Single(ReadView("BackupsView.xaml").Descendants(Wpf + "Border"), element =>
            (string?)element.Attribute("AutomationProperties.Name") == "Restore preview");
        Assert.Equal("Bottom", (string?)preview.Attribute("DockPanel.Dock"));
        var confirm = Assert.Single(preview.Descendants(Wpf + "Button"), element =>
            (string?)element.Attribute("Command") == "{Binding ConfirmRestoreCommand}");
        Assert.DoesNotContain(confirm.Ancestors().TakeWhile(element => element != preview), element => element.Name == Wpf + "ScrollViewer");
    }

    [Fact]
    public void The_launch_status_line_takes_no_space_until_it_has_text()
    {
        // BUG-023: the always-visible, empty status line left a blank band under the Check and launch buttons.
        var status = Assert.Single(ReadView("DiagnosticsView.xaml").Descendants(Wpf + "TextBlock"), element =>
            (string?)element.Attribute("Text") == "{Binding LaunchStatus}");

        Assert.Equal("{Binding HasLaunchStatus, Converter={StaticResource BoolToVisibility}}", (string?)status.Attribute("Visibility"));
    }

    [Fact]
    public void Diagnostics_uses_severity_groups_and_preserves_recovery_and_export()
    {
        var view = ReadView("DiagnosticsView.xaml");
        Assert.Contains(view.Descendants(Wpf + "ItemsControl"), element =>
            (string?)element.Attribute("ItemsSource") == "{Binding FindingGroups}");
        Assert.Contains(view.Descendants(Wpf + "Button"), element =>
            (string?)element.Attribute("Command") == "{Binding RetryRecoveryCommand}");
        Assert.Contains(view.Descendants(Wpf + "Button"), element =>
            (string?)element.Attribute("Command") == "{Binding ExportReportCommand}");
    }

    private static XDocument ReadView(string name)
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            var path = Path.Combine(folder.FullName, "src", "ObsidianMM.Desktop", "Views", name);
            if (File.Exists(path))
            {
                return XDocument.Load(path);
            }
        }

        throw new InvalidOperationException($"{name} was not found.");
    }
}
