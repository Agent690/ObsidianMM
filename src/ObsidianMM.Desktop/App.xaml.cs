using System.Windows;
using Microsoft.Extensions.DependencyInjection;
using ObsidianMM.Application;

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
            var result = StartupSelfCheck.Run(() => _services.GetRequiredService<MainWindow>());
            Shutdown(result.Succeeded ? 0 : 1);
            return;
        }

        var window = _services.GetRequiredService<MainWindow>();
        MainWindow = window;
        window.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _services?.Dispose();
        base.OnExit(e);
    }
}
