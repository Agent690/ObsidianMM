using System.Globalization;
using ObsidianMM.Desktop.Converters;

namespace ObsidianMM.Desktop.Tests;

/// <summary>BUG-051: pages switch to one column when their width is below a threshold given as the converter parameter.</summary>
public class WidthBelowConverterTests
{
    [Theory]
    [InlineData(850.0, true)]
    [InlineData(1039.5, true)]
    [InlineData(1040.0, false)]
    [InlineData(1400.0, false)]
    public void A_width_is_narrow_only_below_the_threshold(double width, bool narrow) =>
        Assert.Equal(narrow, new WidthBelowConverter().Convert(width, typeof(bool), "1040", CultureInfo.GetCultureInfo("de-DE")));

    [Fact]
    public void A_width_not_yet_measured_is_not_narrow() =>
        Assert.False((bool)new WidthBelowConverter().Convert(0.0, typeof(bool), "1040", CultureInfo.InvariantCulture));
}
