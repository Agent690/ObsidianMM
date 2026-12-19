using System.Globalization;
using System.Windows.Data;

namespace ObsidianMM.Desktop.Converters;

/// <summary>
/// BUG-051: true when a measured width is below the threshold given as the parameter (invariant culture, for example
/// "1040"). A page uses it to switch to one column. A width of 0 (not measured yet) is never narrow.
/// </summary>
public sealed class WidthBelowConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        var threshold = double.Parse(System.Convert.ToString(parameter, CultureInfo.InvariantCulture) ?? "0", CultureInfo.InvariantCulture);
        return value is double width && width > 0 && width < threshold;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
}
