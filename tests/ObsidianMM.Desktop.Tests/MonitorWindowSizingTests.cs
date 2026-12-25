using System.Windows;
using ObsidianMM.Desktop.Themes;
using ObsidianMM.Desktop.Platform;

namespace ObsidianMM.Desktop.Tests;

public class MonitorWindowSizingTests
{
    [Theory]
    [InlineData(150, 1280, 672, 1280, 672)]
    [InlineData(115, 1280, 672, 1104, 672)]
    [InlineData(150, 960, 520, 960, 520)]
    [InlineData(100, 1920, 1040, 960, 600)]
    public void Minimum_respects_the_actual_monitor_not_the_system_dpi_work_area(
        int percent, double width, double height, double expectedWidth, double expectedHeight)
    {
        // SystemParameters.WorkArea is in the system DPI coordinate space. The window may be on
        // a display with a much smaller effective work area (200% owner-PC reproduction).
        var actual = ThemeService.WindowMinimum(percent, new Size(2560, 1392), new Size(width, height));
        Assert.Equal(expectedWidth, actual.Width, 3);
        Assert.Equal(expectedHeight, actual.Height, 3);
    }

    [Fact]
    public void Missing_monitor_information_uses_system_work_area()
    {
        var actual = ThemeService.WindowMinimum(150, new Size(1280, 672), null);
        Assert.Equal(new Size(1280, 672), actual);
    }

    [Theory]
    [InlineData(2560, 1344, 192, 1280, 672)]
    [InlineData(1920, 1040, 144, 1280, 693)]
    [InlineData(2560, 1385, 168, 1462, 791)]
    public void Physical_work_area_is_converted_to_window_dips_without_rounding_up(
        int width, int height, uint dpi, double expectedWidth, double expectedHeight)
    {
        Assert.Equal(new Size(expectedWidth, expectedHeight), MonitorWorkArea.FromPixels(width, height, dpi));
    }

    [Fact]
    public void Invalid_native_information_falls_back()
    {
        Assert.Null(MonitorWorkArea.FromPixels(0, 1344, 192));
        Assert.Null(MonitorWorkArea.FromPixels(2560, 1344, 0));
    }
}
