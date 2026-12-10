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

    [Fact]
    public void Profiles_prioritize_creation_or_return_without_highlighting_every_switch()
    {
        var view = ReadView("ProfilesView.xaml");
        var buttons = view.Descendants(Wpf + "Button").ToArray();
        XElement Action(string command) => Assert.Single(buttons, button => (string?)button.Attribute("Command") == $"{{Binding {command}}}");

        Assert.Equal("{StaticResource SubtleButton}", (string?)Action("SwitchCommand").Attribute("Style"));
        var create = Action("CreateCommand");
        Assert.Equal("{StaticResource PrimaryButton}", (string?)create.Attribute("Style"));

        var xaml = (XNamespace)"http://schemas.microsoft.com/winfx/2006/xaml";
        var name = (string?)create.Attribute(xaml + "Name");
        Assert.NotNull(name);
        var trigger = Assert.Single(view.Descendants(Wpf + "DataTrigger"), element =>
            (string?)element.Attribute("Binding") == "{Binding InTestProfile}" && (string?)element.Attribute("Value") == "True");
        Assert.Contains(trigger.Elements(Wpf + "Setter"), setter => (string?)setter.Attribute("TargetName") == name
            && (string?)setter.Attribute("Property") == "Style" && (string?)setter.Attribute("Value") == "{StaticResource SubtleButton}");

        var previewReturn = Action("ReturnCommand");
        Assert.Equal("{StaticResource PrimaryButton}", (string?)previewReturn.Attribute("Style"));
        Assert.Contains(previewReturn.Ancestors(), parent =>
            (string?)parent.Attribute("Visibility") == "{Binding InTestProfile, Converter={StaticResource BoolToVisibility}}");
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
