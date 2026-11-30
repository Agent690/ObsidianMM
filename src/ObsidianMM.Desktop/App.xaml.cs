using System.IO;
using System.Windows;
using Microsoft.Extensions.DependencyInjection;
using ObsidianMM.Application;

namespace ObsidianMM.Desktop;

public partial class App
{
    public const string SelfCheckArgument = "--self-check";

    /// <summary>CI only: <c>--screenshots &lt;absolute directory&gt;</c> writes PNG evidence and exits.</summary>
    public const string ScreenshotsArgument = "--screenshots";

    private ServiceProvider? _services;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        _services = CompositionRoot.Build();

        if (e.Args.Contains(SelfCheckArgument, StringComparer.OrdinalIgnoreCase))
        {
            // Closing the off-screen window must not end the app before the exit code is set.
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            var result = StartupSelfCheck.Run(() =>
            {
                using var harness = new ShellHarness(_services);
                harness.RunSelfCheck();
                return harness.Window;
            });
            Shutdown(result.Succeeded ? 0 : 1);
            return;
        }

        var shotIndex = Array.FindIndex(e.Args, a => string.Equals(a, ScreenshotsArgument, StringComparison.OrdinalIgnoreCase));
        if (shotIndex >= 0)
        {
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            Shutdown(RunScreenshots(_services, shotIndex + 1 < e.Args.Length ? e.Args[shotIndex + 1] : null));
            return;
        }

        var window = _services.GetRequiredService<MainWindow>();
        MainWindow = window;
        window.Show();
    }

    private static int RunScreenshots(IServiceProvider services, string? directory)
    {
        if (string.IsNullOrWhiteSpace(directory) || !Path.IsPathFullyQualified(directory))
        {
            return 2;
        }

        using var harness = new ShellHarness(services);
        var written = harness.RenderScreenshots(directory);
        File.WriteAllLines(Path.Combine(directory, "index.txt"), written);
        return 0;
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _services?.Dispose();
        base.OnExit(e);
    }
}
