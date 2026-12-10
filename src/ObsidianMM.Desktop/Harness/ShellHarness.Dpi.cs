using System.IO;
using System.Windows;
using System.Windows.Controls;
using ObsidianMM.Desktop.Navigation;

namespace ObsidianMM.Desktop.Harness;

internal sealed partial class ShellHarness
{
    // A bitmap DPI by itself only changes rasterization. Divide the viewport by that scale to exercise
    // the layout space a fixed number of client pixels leaves on a high-DPI screen.
    private void DpiScreens(string directory, List<string> written)
    {
        var dpi = Path.Combine(directory, "dpi");
        Directory.CreateDirectory(dpi);
        foreach (var percent in new[] { 100, 125, 150, 175, 200 })
        {
            var scale = percent / 100d;
            Resize(1280 / scale, 720 / scale);
            foreach (var page in Shell.Pages)
            {
                Shell.NavigateTo(page.Key);
                written.Add(Save(dpi, $"{PageName(page.Key)}-1280x720-dpi{percent}.png", scale));
            }
        }

        Shell.Appearance.UiScale = Shell.Appearance.MaxUiScale;
        foreach (var page in Shell.Pages)
        {
            Shell.NavigateTo(page.Key);
            written.Add(Save(dpi, $"{PageName(page.Key)}-1280x720-dpi200-size150.png", 2));
        }

        Shell.NavigateTo(PageKey.Overview);
        Shell.OpenGameSwitcherCommand.Execute(null);
        written.Add(Save(dpi, "game-switcher-1280x720-dpi200-size150.png", 2));
        Shell.CloseGameSwitcherCommand.Execute(null);
        Shell.OpenProfileSwitcherCommand.Execute(null);
        written.Add(Save(dpi, "profile-switcher-1280x720-dpi200-size150.png", 2));
        Shell.CloseProfileSwitcherCommand.Execute(null);
        Shell.Palette.Open();
        written.Add(Save(dpi, "command-palette-1280x720-dpi200-size150.png", 2));
        Shell.Palette.Close();
        Shell.Tasks.OpenCommand.Execute(null);
        written.Add(Save(dpi, "task-center-1280x720-dpi200-size150.png", 2));
        Shell.Tasks.CloseCommand.Execute(null);
        Shell.Appearance.Cancel();

        Resize(1920 / 1.5, 1080 / 1.5);
        written.Add(Save(dpi, "overview-1920x1080-dpi150.png", 1.5));
        Resize(2560 / 2d, 1440 / 2d);
        written.Add(Save(dpi, "overview-2560x1440-dpi200.png", 2));
    }

    private void GlassReferenceScreens(string directory, List<string> written)
    {
        var reference = Path.Combine(directory, "glass-reference");
        Directory.CreateDirectory(reference);
        Resize(2048, 1152);
        Shell.Appearance.SelectedTheme = Shell.Appearance.Themes.Single(theme => theme.Id == "violet");

        foreach (var page in Shell.Pages)
        {
            Shell.NavigateTo(page.Key);
            written.Add(Save(reference, $"{PageName(page.Key)}-2048x1152.png", 1.0));
        }

        Shell.NavigateTo(PageKey.MyMods);
        var installed = Shell.MyMods.Installed;
        var row = installed.InstalledMods.FirstOrDefault()
            ?? throw new InvalidOperationException("My Mods has no installed fixture to capture in the details panel.");
        row.ShowDetailsCommand.Execute(null);
        Flush();
        if (FindNamedElement(_window.PageHost, "MyModsScroll") is not ScrollViewer scroll
            || FindNamedElement(scroll, "ModDetailsHeader") is not { } header
            || !header.IsVisible)
        {
            throw new InvalidOperationException("My Mods did not open the fixture details panel for capture.");
        }

        var headerBounds = header.TransformToAncestor(scroll).TransformBounds(new Rect(header.RenderSize));
        if (headerBounds.Top < -1 || headerBounds.Bottom > scroll.ViewportHeight + 1)
        {
            throw new InvalidOperationException("Opening mod details did not bring the header into view.");
        }

        written.Add(Save(reference, "mymods-details-2048x1152.png", 1.0));
        installed.CloseDetailsCommand.Execute(null);
        Shell.Appearance.Cancel();
    }
}
