using CommunityToolkit.Mvvm.ComponentModel;
using ObsidianMM.Core;

namespace ObsidianMM.Desktop.ViewModels;

public sealed class MainViewModel : ObservableObject
{
    public string Title => AppInfo.Name;

    public string Subtitle => AppInfo.FullName;

    public string Version => $"v{AppInfo.Version}";

    public string StatusHeading => "Foundation build";

    public string StatusMessage =>
        "This build only verifies that the application starts. Game detection, mod installation " +
        "and Nexus Mods integration are not available yet and will be added phase by phase.";
}
