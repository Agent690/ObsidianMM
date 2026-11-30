using System.Windows;
using System.Windows.Controls;

namespace ObsidianMM.Desktop.Controls;

/// <summary>
/// One-way bridge from a PasswordBox to a view model string (WPF does not bind PasswordBox.Password, on purpose).
/// The value flows only from the box to the view model; clearing the view model clears the box.
/// </summary>
public static class PasswordBoxBinding
{
    public static readonly DependencyProperty SecretProperty = DependencyProperty.RegisterAttached(
        "Secret", typeof(string), typeof(PasswordBoxBinding),
        new FrameworkPropertyMetadata(string.Empty, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnSecretChanged));

    private static readonly DependencyProperty HookedProperty = DependencyProperty.RegisterAttached(
        "Hooked", typeof(bool), typeof(PasswordBoxBinding), new PropertyMetadata(false));

    public static string GetSecret(DependencyObject element)
    {
        ArgumentNullException.ThrowIfNull(element);
        return (string)element.GetValue(SecretProperty);
    }

    public static void SetSecret(DependencyObject element, string value)
    {
        ArgumentNullException.ThrowIfNull(element);
        element.SetValue(SecretProperty, value);
    }

    private static void OnSecretChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not PasswordBox box)
        {
            return;
        }

        if (!(bool)box.GetValue(HookedProperty))
        {
            box.SetValue(HookedProperty, true);
            box.PasswordChanged += (_, _) => SetSecret(box, box.Password);
        }

        if (string.IsNullOrEmpty(e.NewValue as string) && box.Password.Length > 0)
        {
            box.Clear();
        }
    }
}
