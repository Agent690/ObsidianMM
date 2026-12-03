using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Extensions.DependencyInjection;
using ObsidianMM.Core.Appearance;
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
    /// <summary>Every theme on Settings, My Mods at three DPI scales and 1920x1080, reduced effects, the Size setting and the command palette.</summary>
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

        // The Size setting, at the original size and at the largest.
        Shell.NavigateTo(PageKey.Settings);
        Resize(1280, 1400);
        written.Add(Save(directory, "cyan-settings-size-default.png", 1.0));
        Shell.Appearance.UiScale = Shell.Appearance.MinUiScale;
        Flush();
        written.Add(Save(directory, "cyan-settings-size-100.png", 1.0));
        Shell.Appearance.UiScale = Shell.Appearance.MaxUiScale;
        Flush();
        written.Add(Save(directory, "cyan-settings-size-150.png", 1.0));
        Shell.Appearance.Cancel();

        // Compact spacing on the same page, for comparison with cyan-settings-size-default.png.
        Shell.Appearance.Compact = true;
        Flush();
        written.Add(Save(directory, "cyan-settings-compact.png", 1.0));
        Shell.Appearance.Cancel();

        Shell.Appearance.DisplayDetail = AppearanceDetail.Simple;
        Resize(1280, 1500);
        written.Add(Save(directory, "settings-simple-appearance.png", 1.0));
        Shell.Appearance.Cancel();

        Shell.Appearance.SelectedSettingsSection = SettingsSection.Safety;
        Resize(1000, 900);
        written.Add(Save(directory, "settings-required-protections.png", 1.0));
        Shell.Appearance.SelectedSettingsSection = SettingsSection.Appearance;
        Resize(1280, 720);

        Shell.NavigateTo(PageKey.Overview);
        Shell.Palette.Open();
        Shell.Palette.Query = "go";
        Flush();
        written.Add(Save(directory, "cyan-command-palette.png", 1.0));
        Shell.Palette.Close();
    }
}
