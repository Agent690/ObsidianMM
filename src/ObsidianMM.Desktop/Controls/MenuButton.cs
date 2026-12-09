using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace ObsidianMM.Desktop.Controls;

/// <summary>
/// The ⋯ button: clicking it (or Enter or Space) opens <see cref="Menu"/> under it. In My Mods the menu is the row's
/// right-click menu, so the mouse, the keyboard and a right-click all reach the same actions.
/// </summary>
public class MenuButton : Button
{
    public static readonly DependencyProperty MenuProperty = DependencyProperty.Register(
        nameof(Menu), typeof(ContextMenu), typeof(MenuButton), new PropertyMetadata(null));

    /// <summary>The menu to open.</summary>
    public ContextMenu? Menu
    {
        get => (ContextMenu?)GetValue(MenuProperty);
        set => SetValue(MenuProperty, value);
    }

    protected override void OnClick()
    {
        base.OnClick();
        if (Menu is { } menu)
        {
            menu.PlacementTarget = this;
            menu.Placement = PlacementMode.Bottom;
            menu.IsOpen = true;
        }
    }
}
