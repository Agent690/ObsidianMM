using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using ObsidianMM.Desktop.ViewModels;

namespace ObsidianMM.Desktop;

/// <summary>
/// View-only code: focus handling and window-size adaptation. All behaviour lives in <see cref="ShellViewModel"/>.
/// </summary>
public partial class MainWindow
{
    private readonly ShellViewModel _viewModel;

    public MainWindow(ShellViewModel viewModel)
    {
        ArgumentNullException.ThrowIfNull(viewModel);
        _viewModel = viewModel;

        InitializeComponent();
        DataContext = viewModel;

        SizeChanged += (_, _) => _viewModel.UpdateWindowWidth(ActualWidth);
        Loaded += (_, _) => FocusSelectedNavItem();
        _viewModel.Palette.PropertyChanged += OnPalettePropertyChanged;
    }

    protected override void OnClosed(EventArgs e)
    {
        _viewModel.Palette.PropertyChanged -= OnPalettePropertyChanged;
        base.OnClosed(e);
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
