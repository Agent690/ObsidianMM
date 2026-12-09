using System.Windows;
using System.Windows.Controls;

namespace ObsidianMM.Desktop.Controls;

/// <summary>
/// An on/off switch that never switches by itself. Clicking runs its command, which prepares a plan to review;
/// <see cref="IsOn"/> shows the current state and changes only after that plan has been applied. It is a button, so
/// screen readers announce what it will do ("Turn off Cool"), not a state that has not happened yet.
/// </summary>
public class PlanSwitch : Button
{
    public static readonly DependencyProperty IsOnProperty = DependencyProperty.Register(
        nameof(IsOn), typeof(bool), typeof(PlanSwitch), new PropertyMetadata(false));

    /// <summary>Whether the thing is on right now.</summary>
    public bool IsOn
    {
        get => (bool)GetValue(IsOnProperty);
        set => SetValue(IsOnProperty, value);
    }
}
