using System.Windows;
using System.Windows.Controls;

namespace ObsidianMM.Desktop.Controls;

/// <summary>Original Glass kit #22: the result of an action, in a small panel. Placeholder for the failing tests.</summary>
public class Notice : Control
{
    public static readonly DependencyProperty TextProperty = DependencyProperty.Register(
        nameof(Text), typeof(string), typeof(Notice), new PropertyMetadata(string.Empty));

    public string Text
    {
        get => (string)GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }
}
