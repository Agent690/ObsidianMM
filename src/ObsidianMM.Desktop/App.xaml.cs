using System.Windows;
using Microsoft.Extensions.DependencyInjection;
using ObsidianMM.Application;
using ObsidianMM.Desktop.ViewModels;

namespace ObsidianMM.Desktop;

public partial class App
{
    public const string SelfCheckArgument = "--self-check";

    private ServiceProvider? _services;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        _services = CompositionRoot.Build();

        if (e.Args.Contains(SelfCheckArgument, StringComparer.OrdinalIgnoreCase))
        {
            // Closing the off-screen window must not end the app before the exit code is set.
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            var result = StartupSelfCheck.Run(() => RenderShellOffScreen(_services));
            Shutdown(result.Succeeded ? 0 : 1);
            return;
        }

        var window = _services.GetRequiredService<MainWindow>();
        MainWindow = window;
        window.Show();
    }

    /// <summary>
    /// Self-check only: shows the shell off-screen, renders every page and the command palette, then closes it.
    /// This surfaces XAML and resource errors that construction alone would not.
    /// </summary>
    private static MainWindow RenderShellOffScreen(IServiceProvider services)
    {
        var window = services.GetRequiredService<MainWindow>();
        var shell = services.GetRequiredService<ShellViewModel>();

        window.WindowStartupLocation = WindowStartupLocation.Manual;
        window.Left = -20000;
        window.Top = -20000;
        window.ShowActivated = false;
        window.ShowInTaskbar = false;
        window.Show();

        try
        {
            foreach (var page in shell.Pages)
            {
                shell.NavigateTo(page.Key);
                window.UpdateLayout();
            }

            shell.Palette.Open();
            shell.Palette.Query = "set";
            window.UpdateLayout();
            shell.Palette.Close();

            window.Width = 1000;
            window.UpdateLayout();
            if (shell.IsRightRailVisible)
            {
                throw new InvalidOperationException("Right rail did not collapse in a narrow window.");
            }
        }
        finally
        {
            window.Close();
        }

        return window;
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _services?.Dispose();
        base.OnExit(e);
    }
}
