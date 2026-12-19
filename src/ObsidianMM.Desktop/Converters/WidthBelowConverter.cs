using System.Globalization;
using System.Windows.Data;

namespace ObsidianMM.Desktop.Converters;

/// <summary>Placeholder so the tests compile before the fix (BUG-051).</summary>
public sealed class WidthBelowConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => false;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
}
