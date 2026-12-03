using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using ObsidianMM.Desktop.Navigation;

namespace ObsidianMM.Desktop.Harness;

internal sealed partial class ShellHarness
{
    /// <summary>
    /// Obsidian Glass V2, U01: the control gallery in every theme at 100 %, and Obsidian Cyan at 150 %. Written next to the
    /// other screenshots, so the CI log carries them too.
    /// </summary>
    private void GalleryScreens(string directory, List<string> written)
    {
        foreach (var theme in Shell.Appearance.Themes)
        {
            Shell.Appearance.SelectedTheme = theme;
            Flush();
            written.Add(RenderElement(new ControlGallery(), directory, $"gallery-{theme.Id}-100.png", 1.0));
        }

        Shell.Appearance.Cancel();
        Flush();
        written.Add(RenderElement(new ControlGallery(), directory, "gallery-cyan-150.png", 1.5));
    }

    /// <summary>
    /// Obsidian Glass V2, U00: every page in every theme at 100 %, and every page in Obsidian Cyan at 150 %, in a
    /// "baseline" folder. The CI run keeps it as the ui-screenshots artifact; the PNGs are not committed and are not
    /// written to the log.
    /// </summary>
    private void BaselineScreens(string directory, List<string> written)
    {
        var baseline = Path.Combine(directory, "baseline");
        Directory.CreateDirectory(baseline);
        Resize(1280, 900);

        foreach (var page in Shell.Pages.ToList())
        {
            Shell.NavigateTo(page.Key);
            foreach (var theme in Shell.Appearance.Themes)
            {
                Shell.Appearance.SelectedTheme = theme;
                Flush();
                written.Add(Save(baseline, $"{PageName(page.Key)}-{theme.Id}-100.png", 1.0));
            }

            Shell.Appearance.Cancel();
            Flush();
            written.Add(Save(baseline, $"{PageName(page.Key)}-cyan-150.png", 1.5));
        }

        var expected = Shell.Pages.Count * (Shell.Appearance.Themes.Count + 1);
        var actual = Directory.EnumerateFiles(baseline, "*.png").Count();
        if (actual != expected)
        {
            throw new InvalidOperationException($"The baseline has {actual} screenshots instead of {expected}.");
        }
    }

    private static string PageName(PageKey key) => key.ToString().ToLower(CultureInfo.InvariantCulture);

    /// <summary>Lays out an element that is not in the window at 1280 units wide and its own height, and saves it as a PNG.</summary>
    private string RenderElement(FrameworkElement element, string directory, string name, double scale)
    {
        const double width = 1280;
        element.Measure(new Size(width, double.PositiveInfinity));
        var height = Math.Ceiling(element.DesiredSize.Height);
        element.Arrange(new Rect(0, 0, width, height));
        element.UpdateLayout();
        _window.Dispatcher.Invoke(static () => { }, DispatcherPriority.Background);
        element.Measure(new Size(width, height));
        element.Arrange(new Rect(0, 0, width, height));
        element.UpdateLayout();

        var bitmap = new RenderTargetBitmap((int)Math.Round(width * scale), (int)Math.Round(height * scale), 96 * scale, 96 * scale, PixelFormats.Pbgra32);
        bitmap.Render(element);

        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        var path = Path.Combine(directory, name);
        using (var stream = File.Create(path))
        {
            encoder.Save(stream);
        }

        return path;
    }
}
