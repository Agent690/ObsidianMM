using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

namespace ObsidianMM.Desktop.Controls;

/// <summary>
/// A main action with a menu of related ones beside it ("Switch profile ▾"). Clicking the main part runs the button's own
/// command; the arrow (or Alt+Down, or F4) opens <see cref="DropDownMenu"/> under the button.
/// </summary>
public class SplitButton : Button
{
    public static readonly DependencyProperty DropDownMenuProperty = DependencyProperty.Register(
        nameof(DropDownMenu), typeof(ContextMenu), typeof(SplitButton), new PropertyMetadata(null));

    private ButtonBase? _arrow;

    /// <summary>The related actions shown by the arrow.</summary>
    public ContextMenu? DropDownMenu
    {
        get => (ContextMenu?)GetValue(DropDownMenuProperty);
        set => SetValue(DropDownMenuProperty, value);
    }

    public override void OnApplyTemplate()
    {
        if (_arrow is not null)
        {
            _arrow.Click -= OnArrowClick;
        }

        base.OnApplyTemplate();
        _arrow = GetTemplateChild("PART_Arrow") as ButtonBase;
        if (_arrow is not null)
        {
            _arrow.Click += OnArrowClick;
        }
    }

    /// <summary>Opens the menu under the button. Returns false when there is no menu.</summary>
    public bool OpenMenu()
    {
        if (DropDownMenu is not { } menu)
        {
            return false;
        }

        menu.PlacementTarget = this;
        menu.Placement = PlacementMode.Bottom;
        menu.IsOpen = true;
        return true;
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        var altDown = e.Key == Key.System && e.SystemKey == Key.Down;
        if ((altDown || e.Key == Key.F4) && OpenMenu())
        {
            e.Handled = true;
            return;
        }

        base.OnKeyDown(e);
    }

    private void OnArrowClick(object sender, RoutedEventArgs e)
    {
        OpenMenu();
        e.Handled = true;
    }
}
