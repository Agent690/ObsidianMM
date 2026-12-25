using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using ObsidianMM.Desktop.ViewModels;
using ObsidianMM.Desktop.Platform;
using ObsidianMM.Desktop.Themes;

namespace ObsidianMM.Desktop;

/// <summary>
/// View-only code: focus handling and window-size adaptation. All behaviour lives in <see cref="ShellViewModel"/>.
/// </summary>
public partial class MainWindow
{
    private readonly ShellViewModel _viewModel;
    private bool _limitsPending;
    private bool _closed;

    internal Func<Window, Size?> MonitorWorkAreaProvider { get; set; } = MonitorWorkArea.ForWindow;

    public MainWindow(ShellViewModel viewModel)
    {
        ArgumentNullException.ThrowIfNull(viewModel);
        _viewModel = viewModel;

        InitializeComponent();
        DataContext = viewModel;

        ScaleHost.SizeChanged += (_, _) => _viewModel.UpdateWindowWidth(ScaleHost.ActualWidth);
        SourceInitialized += (_, _) => RefreshWindowLimits();
        LocationChanged += (_, _) => ScheduleWindowLimits();
        DpiChanged += (_, _) => ScheduleWindowLimits();
        SystemParameters.StaticPropertyChanged += OnSystemParametersChanged;
        _viewModel.Appearance.PropertyChanged += OnAppearancePropertyChanged;
        Loaded += (_, _) => FocusSelectedNavItem();
        _viewModel.Palette.PropertyChanged += OnPalettePropertyChanged;
    }

    protected override void OnClosed(EventArgs e)
    {
        _closed = true;
        SystemParameters.StaticPropertyChanged -= OnSystemParametersChanged;
        _viewModel.Appearance.PropertyChanged -= OnAppearancePropertyChanged;
        _viewModel.Palette.PropertyChanged -= OnPalettePropertyChanged;
        base.OnClosed(e);
    }

    private void OnAppearancePropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(AppearanceViewModel.UiScale))
        {
            RefreshWindowLimits();
        }
    }

    private void OnSystemParametersChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SystemParameters.WorkArea))
        {
            ScheduleWindowLimits();
        }
    }

    private void ScheduleWindowLimits()
    {
        if (_limitsPending || _closed)
        {
            return;
        }

        _limitsPending = true;
        _ = Dispatcher.InvokeAsync(() =>
        {
            _limitsPending = false;
            if (!_closed)
            {
                RefreshWindowLimits();
            }
        }, DispatcherPriority.Loaded);
    }

    /// <summary>
    /// WPF's system work area can be in a different DPI coordinate space. Cap both the
    /// minimum and maximum to the current monitor, so maximized and restored windows
    /// do not arrange content beyond the actual client area at large interface sizes.
    /// </summary>
    internal void RefreshWindowLimits()
    {
        if (_closed)
        {
            return;
        }

        var system = SystemParameters.WorkArea.Size;
        var monitor = MonitorWorkAreaProvider(this);
        var available = monitor ?? system;
        var minimum = ThemeService.WindowMinimum(_viewModel.Appearance.UiScale, system, monitor);
        MinWidth = minimum.Width;
        MinHeight = minimum.Height;
        MaxWidth = available.Width;
        MaxHeight = available.Height;
    }

    private void OnPalettePropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(CommandPaletteViewModel.IsOpen))
        {
            return;
        }

        // Focus after layout so the newly visible elements can receive it.
        _ = Dispatcher.InvokeAsync(() =>
        {
            if (_viewModel.Palette.IsOpen)
            {
                PaletteQuery.Focus();
                Keyboard.Focus(PaletteQuery);
            }
            else
            {
                FocusSelectedNavItem();
            }
        }, DispatcherPriority.Input);
    }

    private void FocusSelectedNavItem()
    {
        if (NavList.ItemContainerGenerator.ContainerFromItem(NavList.SelectedItem) is UIElement item)
        {
            item.Focus();
        }
        else
        {
            NavList.Focus();
        }
    }

    private void OnPaletteBackdropClick(object sender, MouseButtonEventArgs e) => _viewModel.Palette.Close();

    private void OnGameSwitcherBackdropClick(object sender, MouseButtonEventArgs e) => _viewModel.CloseGameSwitcherCommand.Execute(null);

    private void OnProfileSwitcherBackdropClick(object sender, MouseButtonEventArgs e) => _viewModel.CloseProfileSwitcherCommand.Execute(null);

    private void OnTaskCenterBackdropClick(object sender, MouseButtonEventArgs e) => _viewModel.Tasks.CloseCommand.Execute(null);

    private void OnPaletteResultDoubleClick(object sender, MouseButtonEventArgs e) => _viewModel.Palette.ExecuteSelected();
}
