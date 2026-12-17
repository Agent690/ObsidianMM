using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace ObsidianMM.Desktop.Controls;

/// <summary>
/// Original Glass kit #06: a text box for searching. It shows what it searches while empty, clears with one click or
/// Esc, and, when <see cref="Shortcut"/> is set (for example "Ctrl+F"), that key combination in its window moves focus
/// to it. The look lives in Themes/Controls.xaml.
/// </summary>
public class SearchBox : TextBox
{
    public static readonly DependencyProperty PlaceholderProperty = DependencyProperty.Register(
        nameof(Placeholder), typeof(string), typeof(SearchBox), new PropertyMetadata(string.Empty));

    public static readonly DependencyProperty ShortcutProperty = DependencyProperty.Register(
        nameof(Shortcut), typeof(string), typeof(SearchBox), new PropertyMetadata(string.Empty));

    private InputBinding? _windowBinding;
    private Window? _window;

    static SearchBox()
    {
        CommandManager.RegisterClassCommandBinding(typeof(SearchBox), new CommandBinding(
            ClearCommand,
            (sender, _) => ((SearchBox)sender).Clear(),
            (sender, e) => e.CanExecute = !string.IsNullOrEmpty(((SearchBox)sender).Text)));
    }

    public SearchBox()
    {
        Loaded += (_, _) => AttachShortcut();
        Unloaded += (_, _) => DetachShortcut();
    }

    /// <summary>Empties the search box. Its clear button uses this.</summary>
    public static RoutedCommand ClearCommand { get; } = new(nameof(ClearCommand), typeof(SearchBox));

    /// <summary>Shown while the box is empty, for example "Search installed mods…".</summary>
    public string Placeholder
    {
        get => (string)GetValue(PlaceholderProperty);
        set => SetValue(PlaceholderProperty, value);
    }

    /// <summary>Key combination that focuses the box, shown at its right edge while it is empty, for example "Ctrl+F".</summary>
    public string Shortcut
    {
        get => (string)GetValue(ShortcutProperty);
        set => SetValue(ShortcutProperty, value);
    }

    /// <summary>Esc clears a search. Returns false for an empty box, so Esc still reaches the window.</summary>
    public bool HandleEscape()
    {
        if (string.IsNullOrEmpty(Text))
        {
            return false;
        }

        Clear();
        return true;
    }

    /// <summary>The <see cref="Shortcut"/> as a key gesture, or null when none is set or it cannot be read.</summary>
    public KeyGesture? ShortcutGesture()
    {
        if (string.IsNullOrWhiteSpace(Shortcut))
        {
            return null;
        }

        try
        {
            return new KeyGestureConverter().ConvertFromString(null, CultureInfo.InvariantCulture, Shortcut) as KeyGesture;
        }
        catch (Exception ex) when (ex is NotSupportedException or ArgumentException)
        {
            return null;
        }
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        if (e.Key == Key.Escape && HandleEscape())
        {
            e.Handled = true;
            return;
        }

        base.OnPreviewKeyDown(e);
    }

    private void AttachShortcut()
    {
        DetachShortcut();
        if (ShortcutGesture() is not { } gesture || Window.GetWindow(this) is not { } window)
        {
            return;
        }

        _window = window;
        _windowBinding = new InputBinding(new FocusCommand(this), gesture);
        window.InputBindings.Add(_windowBinding);
    }

    private void DetachShortcut()
    {
        if (_window is not null && _windowBinding is not null)
        {
            _window.InputBindings.Remove(_windowBinding);
        }

        _window = null;
        _windowBinding = null;
    }

    /// <summary>Focuses the box and selects its text, only while it can take focus.</summary>
    private sealed class FocusCommand(SearchBox box) : ICommand
    {
        public event EventHandler? CanExecuteChanged
        {
            add => CommandManager.RequerySuggested += value;
            remove => CommandManager.RequerySuggested -= value;
        }

        public bool CanExecute(object? parameter) => box.IsVisible && box.IsEnabled;

        public void Execute(object? parameter)
        {
            if (box.Focus())
            {
                box.SelectAll();
            }
        }
    }
}
