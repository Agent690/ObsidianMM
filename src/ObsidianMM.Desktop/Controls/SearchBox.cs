using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace ObsidianMM.Desktop.Controls;

/// <summary>Original Glass kit #06: a text box for searching. Placeholder for the failing tests.</summary>
public class SearchBox : TextBox
{
    public static readonly DependencyProperty PlaceholderProperty = DependencyProperty.Register(
        nameof(Placeholder), typeof(string), typeof(SearchBox), new PropertyMetadata(string.Empty));

    public static readonly DependencyProperty ShortcutProperty = DependencyProperty.Register(
        nameof(Shortcut), typeof(string), typeof(SearchBox), new PropertyMetadata(string.Empty));

    public static RoutedCommand ClearCommand { get; } = new(nameof(ClearCommand), typeof(SearchBox));

    public string Placeholder
    {
        get => (string)GetValue(PlaceholderProperty);
        set => SetValue(PlaceholderProperty, value);
    }

    public string Shortcut
    {
        get => (string)GetValue(ShortcutProperty);
        set => SetValue(ShortcutProperty, value);
    }

    public bool HandleEscape() => false;

    public KeyGesture? ShortcutGesture() => null;
}
