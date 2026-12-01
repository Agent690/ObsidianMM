using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Threading;
using Microsoft.Extensions.DependencyInjection;
using ObsidianMM.Desktop.ViewModels;

namespace ObsidianMM.Desktop.Harness;

/// <summary>
/// CI and owner measurement (<c>--measure &lt;file.json&gt;</c>) against a throwaway data folder: time from process start to the
/// first rendered window, memory after the window has settled, average CPU over an idle period, and the time to switch to
/// each theme. It reports numbers only; the blueprint targets apply to documented reference hardware, which a CI runner is not.
/// </summary>
internal static class PerformanceProbe
{
    private static readonly TimeSpan Settle = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan Idle = TimeSpan.FromSeconds(10);

    public static int Run(IServiceProvider services, string? outputFile)
    {
        if (string.IsNullOrWhiteSpace(outputFile) || !Path.IsPathFullyQualified(outputFile))
        {
            return 2;
        }

        var process = Process.GetCurrentProcess();
        var window = services.GetRequiredService<MainWindow>();
        var shell = services.GetRequiredService<ShellViewModel>();
        var rendered = TimeSpan.Zero;
        window.ContentRendered += (_, _) => rendered = DateTime.Now - process.StartTime;
        window.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        window.Width = 1280;
        window.Height = 720;
        window.Show();

        // Let startup work finish, then measure a quiet window.
        Pump(window.Dispatcher, Settle);
        process.Refresh();
        var cpuBefore = process.TotalProcessorTime;
        var clock = Stopwatch.StartNew();
        Pump(window.Dispatcher, Idle);
        process.Refresh();
        var cpuUsed = process.TotalProcessorTime - cpuBefore;
        var elapsed = clock.Elapsed;
        var workingSet = process.WorkingSet64;
        var privateBytes = process.PrivateMemorySize64;

        // Theme switches: live preview of each palette until the window has rendered again; the saved theme is restored after.
        var appearance = shell.Appearance;
        var switches = new List<double>();
        foreach (var theme in appearance.Themes.Concat(appearance.Themes.Take(1)))
        {
            var watch = Stopwatch.StartNew();
            appearance.SelectedTheme = theme;
            window.UpdateLayout();
            window.Dispatcher.Invoke(static () => { }, DispatcherPriority.Render);
            switches.Add(watch.Elapsed.TotalMilliseconds);
        }

        appearance.Cancel();

        var result = new Dictionary<string, object>
        {
            ["os"] = Environment.OSVersion.VersionString,
            ["processors"] = Environment.ProcessorCount,
            ["startupToFirstRenderMs"] = Math.Round(rendered.TotalMilliseconds),
            ["workingSetMB"] = Math.Round(workingSet / 1024d / 1024d, 1),
            ["privateMemoryMB"] = Math.Round(privateBytes / 1024d / 1024d, 1),
            ["idleSeconds"] = Math.Round(elapsed.TotalSeconds, 1),
            ["idleCpuPercentOfOneCore"] = Math.Round(cpuUsed.TotalMilliseconds / elapsed.TotalMilliseconds * 100, 2),
            ["idleCpuPercentOfMachine"] = Math.Round(cpuUsed.TotalMilliseconds / elapsed.TotalMilliseconds / Environment.ProcessorCount * 100, 3),
            ["themeSwitchMs"] = switches.Select(s => Math.Round(s, 1)).ToList(),
            ["themeSwitchMaxMs"] = Math.Round(switches.Max(), 1),
        };
        File.WriteAllText(outputFile, JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true }));
        window.Close();
        return 0;
    }

    /// <summary>Runs the dispatcher (input, rendering, timers) for the given time without blocking it.</summary>
    private static void Pump(Dispatcher dispatcher, TimeSpan duration)
    {
        var frame = new DispatcherFrame();
        var timer = new DispatcherTimer(DispatcherPriority.Background, dispatcher) { Interval = duration };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            frame.Continue = false;
        };
        timer.Start();
        Dispatcher.PushFrame(frame);
    }
}
