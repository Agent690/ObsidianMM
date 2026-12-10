using System.Windows;
using System.Windows.Threading;

namespace ObsidianMM.Desktop.Controls;

/// <summary>Reveals an element when the item it represents changes.</summary>
public static class BringIntoViewOnChange
{
    public static readonly DependencyProperty ItemKeyProperty = DependencyProperty.RegisterAttached(
        "ItemKey", typeof(object), typeof(BringIntoViewOnChange), new PropertyMetadata(null, OnItemKeyChanged));

    public static object? GetItemKey(DependencyObject element) => element.GetValue(ItemKeyProperty);

    public static void SetItemKey(DependencyObject element, object? value) => element.SetValue(ItemKeyProperty, value);

    private static void OnItemKeyChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        if (sender is FrameworkElement element && args.NewValue is { } key)
        {
            // Wait for the details panel's visibility and layout to reflect the new item.
            element.Dispatcher.InvokeAsync(() =>
            {
                if (element.IsVisible && Equals(GetItemKey(element), key))
                {
                    element.BringIntoView();
                }
            }, DispatcherPriority.Loaded);
        }
    }
}
