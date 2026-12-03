using System.Xml.Linq;

namespace ObsidianMM.Integration.Tests;

public sealed class SettingsSectionsXamlTests
{
    private static readonly XNamespace Wpf = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";

    [Fact]
    public void Interface_detail_has_one_choice_and_keeps_the_existing_preferences()
    {
        var view = ReadView();
        var detail = Assert.Single(view.Descendants(Wpf + "ComboBox")
            .Where(element => (string?)element.Attribute("AutomationProperties.Name") == "Interface detail"));
        Assert.Equal("{Binding DisplayDetail, Mode=TwoWay}", (string?)detail.Attribute("SelectedItem"));
        Assert.Contains(view.Descendants(Wpf + "Slider"), element => (string?)element.Attribute("Value") == "{Binding UiScale, Mode=TwoWay}");
        Assert.Contains(view.Descendants(Wpf + "CheckBox"), element => (string?)element.Attribute("IsChecked") == "{Binding Compact, Mode=TwoWay}");
    }

    [Fact]
    public void Required_protections_are_read_only()
    {
        var safety = Assert.Single(ReadView().Descendants()
            .Where(element => (string?)element.Attribute("AutomationProperties.Name") == "Required protections"));
        Assert.Equal(4, safety.Descendants(Wpf + "ContentControl")
            .Count(element => (string?)element.Attribute("Style") == "{StaticResource RequiredBadge}"));
        Assert.Empty(safety.Descendants().Where(element =>
            element.Name.LocalName is "CheckBox" or "RadioButton" or "ToggleButton" or "Button" or "ComboBox"));
    }

    private static XDocument ReadView()
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            var path = Path.Combine(folder.FullName, "src", "ObsidianMM.Desktop", "Views", "SettingsView.xaml");
            if (File.Exists(path))
            {
                return XDocument.Load(path);
            }
        }

        throw new InvalidOperationException("SettingsView.xaml was not found.");
    }
}
