using System.Xml.Linq;

namespace ObsidianMM.Integration.Tests;

public sealed class FrameworkProfileXamlTests
{
    private static readonly XNamespace Wpf = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";

    [Fact]
    public void Framework_install_consent_has_a_required_badge_and_keeps_its_own_binding()
    {
        var view = ReadView("MyModsView.xaml");
        var consent = Assert.Single(view.Descendants(Wpf + "Border"), element =>
            (string?)element.Attribute("Visibility") == "{Binding CodeConsentRequired, Converter={StaticResource BoolToVisibility}}");
        Assert.Contains(consent.Descendants(Wpf + "ContentControl"), element =>
            (string?)element.Attribute("Style") == "{StaticResource RequiredBadge}");
        Assert.Contains(consent.Descendants(Wpf + "CheckBox"), element =>
            (string?)element.Attribute("IsChecked") == "{Binding CodeConsent, Mode=TwoWay}");
    }

    [Fact]
    public void Profiles_show_active_state_and_use_the_existing_switch_preview_command()
    {
        var view = ReadView("ProfilesView.xaml");
        Assert.Contains(view.Descendants(), element =>
            (string?)element.Attribute("Text") == "Active" &&
            (string?)element.Attribute("Visibility") == "{Binding IsActive, Converter={StaticResource BoolToVisibility}}");
        Assert.Contains(view.Descendants(Wpf + "Button"), element =>
            (string?)element.Attribute("Content") == "Preview switch" && (string?)element.Attribute("Command") == "{Binding SwitchCommand}");
        Assert.Contains(view.Descendants(Wpf + "Button"), element =>
            (string?)element.Attribute("Content") == "Delete" && (string?)element.Attribute("Style") == "{StaticResource DangerButton}");
    }

    [Theory]
    [InlineData("ProfilesView.xaml")]
    [InlineData("BackupsView.xaml")]
    [InlineData("DownloadsView.xaml")]
    public void Row_buttons_have_an_explicit_automation_name(string name)
    {
        var rows = ReadView(name).Descendants(Wpf + "ItemsControl.ItemTemplate");
        var buttons = rows.SelectMany(row => row.Descendants(Wpf + "Button")).ToArray();
        Assert.NotEmpty(buttons);
        Assert.All(buttons, button => Assert.False(string.IsNullOrWhiteSpace(
            (string?)button.Attribute("AutomationProperties.Name")), $"Missing automation name: {button.Attribute("Content")}"));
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
