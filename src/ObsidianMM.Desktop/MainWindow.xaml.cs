using ObsidianMM.Desktop.ViewModels;

namespace ObsidianMM.Desktop;

public partial class MainWindow
{
    public MainWindow(MainViewModel viewModel)
    {
        ArgumentNullException.ThrowIfNull(viewModel);
        InitializeComponent();
        DataContext = viewModel;
    }
}
