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

        // The bitmap-only DPI test above deliberately measures a content root directly. This
        // regression additionally exercises the real WPF window's min/max and layout at a
        // simulated monitor work area matching the owner's 200% DPI (1280 x 672 DIPs).
        WithConstrainedMonitor(root =>
        {
            foreach (var page in Shell.Pages)
            {
                Shell.NavigateTo(page.Key);
                Flush();
                CheckShellFits(root, "constrained monitor " + page.Key);
                if (FindNamedElement(_window.PageHost, "PageBody") is not { ActualHeight: >= 32 })
                {
                    throw new InvalidOperationException("Constrained monitor has no usable page body: " + page.Key);
                }
            }

            Shell.NavigateTo(PageKey.Overview);
            Shell.OpenGameSwitcherCommand.Execute(null);
            Flush();
            CheckShellFits(root, "constrained monitor game switcher");
            Shell.CloseGameSwitcherCommand.Execute(null);
            Shell.OpenProfileSwitcherCommand.Execute(null);
            Flush();
            CheckShellFits(root, "constrained monitor profile switcher");
            Shell.CloseProfileSwitcherCommand.Execute(null);
            Shell.Palette.Open();
            Flush();
            CheckShellFits(root, "constrained monitor palette");
            Shell.Palette.Close();
            Shell.Tasks.OpenCommand.Execute(null);
            Flush();
            CheckShellFits(root, "constrained monitor task center");
            Shell.Tasks.CloseCommand.Execute(null);
            File.WriteAllText(Path.Combine(dpi, "constrained-window-result.txt"),
                $"PASS: native WPF window constrained to {_window.ActualWidth:0.0} x {_window.ActualHeight:0.0} DIPs; client {root.ActualWidth:0.0} x {root.ActualHeight:0.0}; ten pages and four overlays.");
        });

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
            throw new InvalidOperationException($"Opening mod details did not bring the header into view: {headerBounds}, viewport {scroll.ViewportHeight}, offset {scroll.VerticalOffset}.");
        }

        // RED regression: a deterministic constrained monitor (as on small CI screens) clamps the physical
        // window to 1280 x 672 while the intended capture size stays 2048 x 1152. The wide/compact layout
        // checks below must hold inside the intended capture, where Save() pins the synthetic host size
        // for the validated render and restores it afterwards, not at the clamped physical size.
        var previousProvider = _window.MonitorWorkAreaProvider;
        var previousWidth = _layoutWidth;
        var previousHeight = _layoutHeight;
        try
        {
            _window.MonitorWorkAreaProvider = _ => new Size(1280, 672);
            _window.RefreshWindowLimits();
            Resize(2048, 1152);
            written.Add(Save(reference, "mymods-details-2048x1152.png", 1.0, () => CheckProfessionalTableLayout(wide: true)));
            Shell.Appearance.SelectedTheme = Shell.Appearance.Themes.Single(theme => theme.Id == "cyan");
            Flush();
            written.Add(Save(reference, "mymods-professional-wide.png", 1.0, () => CheckProfessionalTableLayout(wide: true)));
            Resize(1280, 900);
            Flush();
            written.Add(Save(reference, "mymods-professional-compact.png", 1.0, () => CheckProfessionalTableLayout(wide: false)));
            File.WriteAllText(Path.Combine(reference, "mymods-professional-layout.txt"), "PASS: wide table and side details; compact details below the list.");
        }
        finally
        {
            _window.MonitorWorkAreaProvider = previousProvider;
            _window.RefreshWindowLimits();
            Resize(previousWidth, previousHeight);
        }

        Resize(2048, 1152);
        installed.CloseDetailsCommand.Execute(null);
        Shell.Appearance.Cancel();
    }

    private void CheckProfessionalTableLayout(bool wide)
    {
        var host = _window.PageHost;
        var workspace = FindNamedElement(host, "ModWorkspace") as Grid
            ?? throw new InvalidOperationException("My Mods workspace missing.");
        var details = FindNamedElement(workspace, "ModDetailsPane")
            ?? throw new InvalidOperationException("My Mods details pane missing.");
        var list = FindNamedElement(workspace, "ModList")
            ?? throw new InvalidOperationException("My Mods list missing.");
        var header = FindNamedElement(workspace, "ModTableHeader") as Grid
            ?? throw new InvalidOperationException("My Mods table header missing.");
        var detailsBounds = details.TransformToAncestor(workspace).TransformBounds(new Rect(details.RenderSize));
        var listBounds = list.TransformToAncestor(workspace).TransformBounds(new Rect(list.RenderSize));
        if (!details.IsVisible || (wide && (Grid.GetColumn(details) != 1 || detailsBounds.Left < listBounds.Right - 1
            || header.ColumnDefinitions[3].ActualWidth < 1))
            || (!wide && (Grid.GetRow(details) != 1 || detailsBounds.Top < listBounds.Bottom - 1)))
        {
            throw new InvalidOperationException($"Professional workspace layout failed: wide={wide}, workspace {workspace.ActualWidth:F0}, details {detailsBounds}, list {listBounds}, version column {header.ColumnDefinitions[3].ActualWidth:F0}.");
        }
    }
    private void WithConstrainedMonitor(Action<FrameworkElement> verify)
    {
        var previousProvider = _window.MonitorWorkAreaProvider;
        var previousWidth = _layoutWidth;
        var previousHeight = _layoutHeight;
        var previousScale = Shell.Appearance.UiScale;
        var area = new Size(1280, 672);
        try
        {
            _window.MonitorWorkAreaProvider = _ => area;
            Shell.Appearance.UiScale = Shell.Appearance.MaxUiScale;
            _window.RefreshWindowLimits();
            // Oversized requested normal dimensions are deliberately clamped by WPF.
            Resize(1440, 900);
            var root = (FrameworkElement)_window.Content;
            if (_window.MinWidth > area.Width || _window.MinHeight > area.Height ||
                _window.ActualWidth > area.Width + 1 || _window.ActualHeight > area.Height + 1 ||
                root.ActualWidth > area.Width + 1 || root.ActualHeight > area.Height + 1)
            {
                throw new InvalidOperationException($"Window or client exceeds monitor work area: {_window.ActualWidth} x {_window.ActualHeight}; client {root.ActualWidth} x {root.ActualHeight}.");
            }

            // Unlike Save(), don't re-measure the root independently: inspect the actual window layout.
            _layoutWidth = root.ActualWidth;
            _layoutHeight = root.ActualHeight;
            Shell.UpdateWindowWidth(root.ActualWidth);
            Flush();
            verify(root);
        }
        finally
        {
            _window.MonitorWorkAreaProvider = previousProvider;
            Shell.Appearance.UiScale = previousScale;
            _window.RefreshWindowLimits();
            Resize(previousWidth, previousHeight);
        }
    }
}
