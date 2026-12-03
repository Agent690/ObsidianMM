using System.Xml.Linq;

namespace ObsidianMM.Integration.Tests;

/// <summary>Obsidian Glass V2, U05: every flow that changes game files or saves shows the same Safety Confirmation bar.</summary>
public class SafetyConfirmationXamlTests
{
    private static readonly XNamespace Presentation = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly XNamespace Xaml = "http://schemas.microsoft.com/winfx/2006/xaml";

    private static string Read(params string[] parts) =>
        File.ReadAllText(Path.Combine([FindRepositoryRoot(), "src", "ObsidianMM.Desktop", .. parts]));

    [Theory]
    [InlineData("MyModsView.xaml", "{Binding PendingConfirmation}")]
    [InlineData("MyModsView.xaml", "{Binding Install.Confirmation}")]
    [InlineData("BackupsView.xaml", "{Binding RestoreConfirmation}")]
    public void Each_flow_shows_the_safety_confirmation(string view, string binding)
    {
        var shown = XDocument.Parse(Read("Views", view)).Descendants(Presentation + "ContentControl")
            .Where(c => (string?)c.Attribute("Content") == binding).ToList();

        Assert.Single(shown);
        Assert.Equal("Safety confirmation", (string?)shown[0].Attribute("AutomationProperties.Name"));
    }

    [Fact]
    public void The_confirmation_template_shows_changes_checks_backup_and_a_refusal_banner()
    {
        var template = XDocument.Parse(Read("Themes", "Controls.xaml")).Descendants(Presentation + "DataTemplate")
            .Single(t => (string?)t.Attribute("DataType") == "{x:Type vm:SafetyConfirmation}").ToString(SaveOptions.DisableFormatting);

        Assert.Contains("Text=\"{Binding Changes}\"", template, StringComparison.Ordinal);
        Assert.Contains("Text=\"{Binding Checks}\"", template, StringComparison.Ordinal);
        Assert.Contains("Text=\"{Binding Backup}\"", template, StringComparison.Ordinal);
        Assert.Contains("<ctl:Banner Kind=\"Error\"", template, StringComparison.Ordinal);
        Assert.Contains("Cause=\"{Binding Refusal.Cause}\"", template, StringComparison.Ordinal);
        Assert.Contains("Consequence=\"{Binding Refusal.Consequence}\"", template, StringComparison.Ordinal);
        Assert.Contains("Fix=\"{Binding Refusal.Fix}\"", template, StringComparison.Ordinal);
    }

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
