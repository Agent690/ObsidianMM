using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Data;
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

/// <summary>
/// Non-interactive checks used by CI. Shows the shell off-screen, exercises it and optionally writes PNG evidence.
/// Never saves settings and never touches game or mod files. The screenshots of each page are in their own file
/// (ShellHarness.&lt;Page&gt;.cs, S09); <see cref="RenderScreenshots"/> runs them in a fixed order.
/// </summary>
internal sealed partial class ShellHarness : IDisposable
{
    private readonly MainWindow _window;
    private readonly IServiceProvider _services;
    private double _layoutWidth;
    private double _layoutHeight;

    public ShellHarness(IServiceProvider services, double width = 1280, double height = 720)
    {
        _services = services;
        _window = services.GetRequiredService<MainWindow>();
        Shell = services.GetRequiredService<ShellViewModel>();

        _window.WindowStartupLocation = WindowStartupLocation.Manual;
        _window.Left = -20000;
        _window.Top = -20000;
        _window.Width = width;
        _window.Height = height;
        _layoutWidth = width;
        _layoutHeight = height;
        _window.ShowActivated = false;
        _window.ShowInTaskbar = false;
        _window.Show();
        Flush();
    }

    public ShellViewModel Shell { get; }

    public MainWindow Window => _window;

    /// <summary>Lets bindings, resource lookups and layout settle before checks or rendering.</summary>
    public void Flush()
    {
        _window.UpdateLayout();
        _window.Dispatcher.Invoke(static () => { }, DispatcherPriority.Background);
        _window.UpdateLayout();
    }

    /// <summary>
    /// Resizes the real window (used by the self-check) and records the intended layout size for screenshots.
    /// CI screens can be smaller than the window; Windows then clamps the window, so screenshots lay the
    /// content out at the intended size directly (see <see cref="Save"/>).
    /// </summary>
    public void Resize(double width, double height)
    {
        _layoutWidth = width;
        _layoutHeight = height;
        _window.Width = width;
        _window.Height = height;
        Flush();
    }

    /// <summary>Runs an async view-model action on the UI thread and waits for it without blocking the dispatcher.</summary>
    public void Await(Func<Task> action)
    {
        var task = action();
        var frame = new DispatcherFrame();
        task.ContinueWith(_ => frame.Continue = false, TaskScheduler.Default);
        Dispatcher.PushFrame(frame);
        task.GetAwaiter().GetResult();
        Flush();
    }

    /// <summary>Self-check: render every page, every theme, effects off and on, the palette and the narrow layout.</summary>
    public void RunSelfCheck()
    {
        foreach (var page in Shell.Pages)
        {
            Shell.NavigateTo(page.Key);
            Flush();
        }

        Shell.NavigateTo(PageKey.Settings);
        foreach (var theme in Shell.Appearance.Themes)
        {
            Shell.Appearance.SelectedTheme = theme;
            Flush();
        }

        Shell.Appearance.ReducedEffects = !Shell.Appearance.ReducedEffects;
        Flush();
        Shell.Appearance.Cancel();
        Flush();
        if (Shell.Appearance.IsDirty)
        {
            throw new InvalidOperationException("Cancel did not restore the saved appearance.");
        }

        // Games: a scan with no detectors must finish and report honestly, and a bad manual folder must be refused.
        Shell.NavigateTo(PageKey.Games);
        Await(Shell.Games.ScanAsync);
        if (Shell.Games.HasFound || Shell.Games.HasInstalled)
        {
            throw new InvalidOperationException("Self-check scan found games although no detectors were configured.");
        }

        Shell.Games.AddManual(Path.GetTempPath());
        if (Shell.Games.HasInstalled)
        {
            throw new InvalidOperationException("A folder without game files was accepted.");
        }

        Flush();

        // My Mods: a fixture archive is checked end to end, and a traversal archive is refused.
        var scratch = Path.Combine(Path.GetTempPath(), "ObsidianMM-selfcheck-archives-" + Guid.NewGuid().ToString("N"));
        try
        {
            var archives = CheckFixtures.CreateArchives(scratch);
            Shell.NavigateTo(PageKey.MyMods);
            Await(() => Shell.MyMods.Check.CheckAsync(archives.ScriptMod));
            if (Shell.MyMods.Check.HasError || Shell.MyMods.Check.Files.Count != 3 || Shell.MyMods.Check.Excluded.Count != 1
                || Shell.MyMods.Check.ClassificationStatus != Core.Classification.ClassificationStatus.Unsupported)
            {
                throw new InvalidOperationException($"Archive check gave an unexpected result: {Shell.MyMods.Check.ErrorText}");
            }

            // No game is chosen in the self-check: the report names the games the archive fits and shows no target paths.
            Await(() => Shell.MyMods.Check.CheckAsync(archives.PakMod));
            if (Shell.MyMods.Check.ClassificationStatus != Core.Classification.ClassificationStatus.Ready || Shell.MyMods.Check.Targets.Count != 0
                || !Shell.MyMods.Check.StatusText.StartsWith("Fits Black Myth: Wukong, Stellar Blade.", StringComparison.Ordinal))
            {
                throw new InvalidOperationException("A complete IoStore fixture was not reported as fitting every supported game: " + Shell.MyMods.Check.StatusText);
            }

            Await(() => Shell.MyMods.Check.CheckAsync(archives.Options));
            if (Shell.MyMods.Check.ClassificationStatus != Core.Classification.ClassificationStatus.NeedsChoice || Shell.MyMods.Check.Options.Count != 2)
            {
                throw new InvalidOperationException("An archive with alternatives was not offered as a choice.");
            }

            Await(() => Shell.MyMods.Check.CheckAsync(archives.Traversal));
            if (!Shell.MyMods.Check.HasError)
            {
                throw new InvalidOperationException("A path-traversal archive was not refused.");
            }

            if (!Shell.MyMods.Install.InstallAvailable || Shell.MyMods.Install.CanPreviewInstall)
            {
                throw new InvalidOperationException("Install preview must be wired but unavailable without a checked archive and an active game.");
            }
        }
        finally
        {
            CheckFixtures.TryDelete(scratch);
        }

        Shell.Palette.Open();
        Shell.Palette.Query = "theme";
        Flush();
        Shell.Palette.Close();

        Resize(1000, 700);
        if (Shell.IsRightRailVisible)
        {
            throw new InvalidOperationException("Right rail did not collapse in a narrow window.");
        }
    }

    /// <summary>Writes PNG evidence: every theme on Settings, DPI scales, reduced effects, palette and narrow layout.</summary>
    public IReadOnlyList<string> RenderScreenshots(string directory)
    {
        Directory.CreateDirectory(directory);
        var written = new List<string>();

        AppearanceScreens(directory, written);

        Shell.NavigateTo(PageKey.Overview);
        written.Add(Save(directory, "overview-no-game.png", 1.0));

        GamesScreens(directory, written);

        // My Mods archive check with synthetic fixtures: accepted report, then a refused traversal archive.
        var fixtures = Path.Combine(Path.GetTempPath(), "ObsidianMM-shots-archives-" + Guid.NewGuid().ToString("N"));
        try
        {
            var archives = CheckFixtures.CreateArchives(fixtures);
            MyModsScreens(directory, written, archives);

            FrameworksScreens(directory, written, archives);

            ProfilesScreens(directory, written);

            BackupsScreens(directory, written);
            DiagnosticsScreens(directory, written);

            Resize(1280, 720);

            DownloadsScreens(directory, written, archives);
        }
        finally
        {
            CheckFixtures.TryDelete(fixtures);
        }

        NexusScreens(directory, written);

        written.AddRange(StellarBladeScreens(directory));

        // Overview with the fixture game: status, summary, launch and next steps; then the narrow layout.
        Shell.NavigateTo(PageKey.Overview);
        Shell.Overview.Refresh();
        Resize(1280, 900);
        written.Add(Save(directory, "overview-1-game.png", 1.0));
        Resize(1000, 700);
        written.Add(Save(directory, "cyan-overview-1000x700-narrow.png", 1.0));

        Shell.Appearance.UiScale = Shell.Appearance.MaxUiScale;
        Resize(1280, 900);
        written.Add(Save(directory, "overview-1280x900-large-interface.png", 1.0));
        Shell.Appearance.Cancel();

        // U11: the Task Center drawer. The fixture queue holds no downloads, so the tabs show their empty text.
        Resize(1280, 900);
        Shell.Tasks.OpenCommand.Execute(null);
        Flush();
        written.Add(Save(directory, "task-center.png", 1.0));
        Shell.Tasks.CloseCommand.Execute(null);
        Flush();

        // Obsidian Glass V2: the control gallery (U01), then the page baseline (U00) in its own folder.
        GalleryScreens(directory, written);
        BaselineScreens(directory, written);
        DpiScreens(directory, written);
        GlassReferenceScreens(directory, written);

        return written;
    }

    public void Dispose() => _window.Close();

    private void CheckShellFits(FrameworkElement root, string screenshot)
    {
        var viewport = new Rect(0, 0, _layoutWidth, _layoutHeight);
        viewport.Inflate(1, 1);
        CheckBounds(_window.GameContext);
        CheckBounds(_window.ShellStatus);
        CheckBounds(_window.PageHost);

        foreach (var panel in new[] { _window.GameContext, _window.ShellStatus })
        {
            foreach (UIElement child in panel.Children)
            {
                if (child.Visibility == Visibility.Visible)
                {
                    CheckBounds(child);
                }
            }
        }

        foreach (var overlay in new FrameworkElement[] { _window.GameSwitcher, _window.ProfileSwitcher, _window.TaskDrawer, _window.PalettePanel })
        {
            if (overlay.IsVisible)
            {
                CheckBounds(overlay);
            }
        }

        void CheckBounds(UIElement element)
        {
            var bounds = element.TransformToAncestor(root).TransformBounds(new Rect(element.RenderSize));
            if (bounds.Width <= 0 || bounds.Height <= 0 || !viewport.Contains(bounds))
            {
                var name = element is FrameworkElement { Name.Length: > 0 } named ? named.Name : element.GetType().Name;
                throw new InvalidOperationException(
                    $"Shell element {name} is clipped or has no viewport in {screenshot}: {bounds}.");
            }
        }
    }

    /// <summary>
    /// Every sidebar item has the same template and one line of text, so they must all be the same height.
    /// A shorter item may have been laid out with old spacing and clip its text.
    /// </summary>
    private void CheckSidebarItems(string screenshot)
    {
        var heights = Enumerable.Range(0, _window.NavList.Items.Count)
            .Select(i => _window.NavList.ItemContainerGenerator.ContainerFromIndex(i) as FrameworkElement)
            .Where(item => item is not null)
            .Select(item => item!.ActualHeight)
            .ToList();
        if (heights.Count > 0 && heights.Max() - heights.Min() > 1)
        {
            throw new InvalidOperationException(
                $"Sidebar items have different heights in {screenshot}: " + string.Join(", ", heights.Select(h => h.ToString("0.#", CultureInfo.InvariantCulture))));
        }
    }

    private static FrameworkElement? FindNamedElement(DependencyObject element, string name)
    {
        if (element is FrameworkElement body && body.Name == name)
        {
            return body;
        }

        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(element); index++)
        {
            if (FindNamedElement(VisualTreeHelper.GetChild(element, index), name) is { } child)
            {
                return child;
            }
        }

        return null;
    }

    private string Save(string directory, string name, double scale, Action? validateIntendedLayout = null)
    {
        if (validateIntendedLayout is null)
        {
            return SaveCore(directory, name, scale, null, pinned: false);
        }

        // Validation path: ScaleHost is the window content. Its ActualWidth/SizeChanged drive the shell state and
        // the ActualWidth-based style triggers, and those only fire from real layout passes. A synthetic
        // Measure/Arrange alone (or DataBind-only dispatching) never settles them, while a normal layout pass
        // would re-impose the clamped physical window size. So pin ScaleHost to the intended size for the
        // duration: real layout then produces the intended ActualWidth/Height and the window itself stays clamped.
        var host = (FrameworkElement)_window.Content;
        var originalWidth = host.ReadLocalValue(FrameworkElement.WidthProperty);
        var originalHeight = host.ReadLocalValue(FrameworkElement.HeightProperty);
        try
        {
            host.Width = _layoutWidth;
            host.Height = _layoutHeight;
            return SaveCore(directory, name, scale, validateIntendedLayout, pinned: true);
        }
        finally
        {
            RestoreLocalValue(host, FrameworkElement.WidthProperty, originalWidth);
            RestoreLocalValue(host, FrameworkElement.HeightProperty, originalHeight);
            Shell.UpdateWindowWidth(_window.ActualWidth);
            Flush();
        }
    }

    private static void RestoreLocalValue(FrameworkElement element, DependencyProperty property, object original)
    {
        if (original == DependencyProperty.UnsetValue)
        {
            element.ClearValue(property);
        }
        else if (original is BindingExpressionBase expression)
        {
            element.SetBinding(property, expression.ParentBindingBase);
        }
        else
        {
            element.SetValue(property, original);
        }
    }

    private string SaveCore(string directory, string name, double scale, Action? validateIntendedLayout, bool pinned)
    {
        Flush();

        // Apply the width-dependent shell state for the intended size, then lay the root out at exactly
        // that size. Unpinned, no UpdateLayout after this point, or the window's (clamped) size would win again.
        Shell.UpdateWindowWidth(_layoutWidth);
        _window.Dispatcher.Invoke(static () => { }, DispatcherPriority.Background);
        var root = (FrameworkElement)_window.Content;
        var size = new Size(_layoutWidth, _layoutHeight);
        if (pinned)
        {
            // The root extent is explicit, so full layout passes (SizeChanged, style triggers, their follow-up
            // layout) can run to completion; the second Flush processes work queued by the first.
            Flush();
            Flush();
        }

        root.Measure(size);
        root.Arrange(new Rect(size));

        CheckSidebarItems(name);
        CheckShellFits(root, name);
        if (Path.GetFileName(directory) == "dpi" && FindNamedElement(_window.PageHost, "PageBody") is not { ActualHeight: >= 32 })
        {
            throw new InvalidOperationException($"The page body has less than 32 DIPs of usable height in {name}.");
        }

        // Validate the intended synthetic layout (not the restored physical window layout below).
        if (validateIntendedLayout is not null)
        {
            validateIntendedLayout();
        }

        var width = (int)Math.Round(_layoutWidth * scale);
        var height = (int)Math.Round(_layoutHeight * scale);

        var bitmap = new RenderTargetBitmap(width, height, 96 * scale, 96 * scale, PixelFormats.Pbgra32);
        bitmap.Render(root);

        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        var path = Path.Combine(directory, name);
        using (var stream = File.Create(path))
        {
            encoder.Save(stream);
        }

        // Return to the real window layout for whatever runs next.
        Shell.UpdateWindowWidth(_window.ActualWidth);
        Flush();

        return string.Create(CultureInfo.InvariantCulture, $"{name} {width}x{height}");
    }
}
