using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Threading;
using Microsoft.Extensions.DependencyInjection;
using ObsidianMM.Core.Games;
using ObsidianMM.Desktop.Navigation;
using ObsidianMM.Desktop.ViewModels;
using ObsidianMM.Games;
using ObsidianMM.Infrastructure.Database;

namespace ObsidianMM.Desktop.Harness;

/// <summary>
/// CI and owner measurement (<c>--measure &lt;file.json&gt;</c>) against a throwaway data folder: time from process start to the
/// first rendered window, memory after the window has settled, average CPU over an idle period, and the time to switch to
/// each theme, and (S09) the time to open My Mods and to search with 10,000 synthetic installed mods. It reports numbers
/// only; the blueprint targets apply to documented reference hardware, which a CI runner is not.
/// </summary>
internal static class PerformanceProbe
{
    private static readonly TimeSpan Settle = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan Idle = TimeSpan.FromSeconds(10);
    private const int SearchRecords = 10_000;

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
        var idleDiagnostics = IdleDiagnostics.Observe(window, shell.CurrentPage.Key.ToString(), d => Pump(window.Dispatcher, d), Idle);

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
        var search = MeasureSearch(services, window, shell);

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
            ["idleDiagnostics"] = idleDiagnostics,
            ["themeSwitchMs"] = switches.Select(s => Math.Round(s, 1)).ToList(),
            ["themeSwitchMaxMs"] = Math.Round(switches.Max(), 1),
            ["search"] = search,
        };
        File.WriteAllText(outputFile, JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true }));
        window.Close();
        return 0;
    }

    /// <summary>
    /// S09: a clearly fake game folder in the temp folder, 10,000 synthetic installed mods in the throwaway database, then
    /// the time to open My Mods with them and the time for each search until the list has rendered again.
    /// </summary>
    private static Dictionary<string, object> MeasureSearch(IServiceProvider services, Window window, ShellViewModel shell)
    {
        var root = Path.Combine(Path.GetTempPath(), "ObsidianMM-measure-game-" + Guid.NewGuid().ToString("N"));
        try
        {
            var binaries = Path.Combine(root, "b1", "Binaries", "Win64");
            Directory.CreateDirectory(binaries);
            Directory.CreateDirectory(Path.Combine(root, "b1", "Content", "Paks"));
            File.WriteAllText(Path.Combine(binaries, "b1-Win64-Shipping.exe"), "measurement fixture, not a real game");
            var installation = services.GetRequiredService<IGameRepository>()
                .AddInstallation(GameProfiles.BlackMythWukong, root, DetectionSource.Manual, "measurement-fixture");

            var watch = Stopwatch.StartNew();
            SyntheticMods.Seed(services.GetRequiredService<ObsidianDatabase>(), installation.Id, SearchRecords);
            var seedMs = watch.Elapsed.TotalMilliseconds;

            watch.Restart();
            shell.Games.Use(installation.Id);
            shell.NavigateTo(PageKey.MyMods);
            Render(window);
            var openMs = watch.Elapsed.TotalMilliseconds;
            var installed = shell.MyMods.Installed;

            // Where a reload of the list spends its time: the pages that refresh with it, then the whole reload.
            double Time(Action action)
            {
                watch.Restart();
                action();
                Render(window);
                return Math.Round(watch.Elapsed.TotalMilliseconds, 1);
            }

            var breakdown = new Dictionary<string, object>
            {
                ["frameworksRefreshMs"] = Time(services.GetRequiredService<FrameworksViewModel>().Refresh),
                ["profilesRefreshMs"] = Time(services.GetRequiredService<ProfilesViewModel>().Refresh),
                ["myModsReloadMs"] = Time(installed.RefreshInstalled), // includes the two above (they follow every reload)
            };

            var queries = new List<Dictionary<string, object>>();
            foreach (var query in new[] { "07777", "armor", "synthetic armor 1.7", string.Empty })
            {
                watch.Restart();
                installed.SearchText = query;
                Render(window);
                queries.Add(new Dictionary<string, object>
                {
                    ["query"] = query,
                    ["shownRows"] = installed.ShownMods.Count,
                    ["ms"] = Math.Round(watch.Elapsed.TotalMilliseconds, 1),
                });
            }

            return new Dictionary<string, object>
            {
                ["records"] = installed.InstalledMods.Count,
                ["seedMs"] = Math.Round(seedMs),
                ["openMyModsMs"] = Math.Round(openMs, 1),
                ["breakdown"] = breakdown,
                ["queries"] = queries,
                ["searchMaxMs"] = queries.Max(q => (double)q["ms"]),
            };
        }
        finally
        {
            CheckFixtures.TryDelete(root);
        }
    }

    private static void Render(Window window)
    {
        window.UpdateLayout();
        window.Dispatcher.Invoke(static () => { }, DispatcherPriority.Render);
        window.UpdateLayout();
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
