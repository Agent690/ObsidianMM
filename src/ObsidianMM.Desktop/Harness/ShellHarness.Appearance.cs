using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Extensions.DependencyInjection;
using ObsidianMM.Core.Classification;
using ObsidianMM.Core.Downloads;
using ObsidianMM.Core.Installation;
using ObsidianMM.Core.Storage;
using ObsidianMM.Core.Updates;
using ObsidianMM.Desktop.Navigation;
using ObsidianMM.Desktop.ViewModels;
using ObsidianMM.Games;

namespace ObsidianMM.Desktop.Harness;

internal sealed partial class ShellHarness
{
    /// <summary>Every theme on Settings, My Mods at three DPI scales and 1920x1080, reduced effects and the command palette.</summary>
    private void AppearanceScreens(string directory, List<string> written)
    {
        Shell.NavigateTo(PageKey.Settings);
        foreach (var theme in Shell.Appearance.Themes)
        {
            Shell.Appearance.SelectedTheme = theme;
            Flush();
            written.Add(Save(directory, $"theme-{theme.Id}-settings-1280x720-100.png", 1.0));
        }

        Shell.Appearance.Cancel();
        Shell.NavigateTo(PageKey.MyMods);
        Flush();
        written.Add(Save(directory, "cyan-mymods-1280x720-100.png", 1.0));
        written.Add(Save(directory, "cyan-mymods-1280x720-150.png", 1.5));
        written.Add(Save(directory, "cyan-mymods-1280x720-200.png", 2.0));

        Resize(1920, 1080);
        written.Add(Save(directory, "cyan-mymods-1920x1080-100.png", 1.0));

        Shell.Appearance.ReducedEffects = true;
        Shell.NavigateTo(PageKey.Settings);
        Resize(1280, 720);
        written.Add(Save(directory, "cyan-settings-reduced-effects.png", 1.0));
        Shell.Appearance.Cancel();

        Shell.NavigateTo(PageKey.Overview);
        Shell.Palette.Open();
        Shell.Palette.Query = "go";
        Flush();
        written.Add(Save(directory, "cyan-command-palette.png", 1.0));
        Shell.Palette.Close();
    }
}
