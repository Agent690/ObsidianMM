using System.IO;
using System.Windows;
using Microsoft.Extensions.DependencyInjection;
using ObsidianMM.Application;
using ObsidianMM.Core;
using ObsidianMM.Core.Deployment;
using ObsidianMM.Core.Diagnostics;
using ObsidianMM.Core.Games;
using ObsidianMM.Core.Storage;
using ObsidianMM.Desktop.Composition;
using ObsidianMM.Desktop.Harness;
using ObsidianMM.Desktop.Navigation;
using ObsidianMM.Desktop.Platform;
using ObsidianMM.Desktop.ViewModels;
using ObsidianMM.Games.Epic;
using ObsidianMM.Games.Steam;
using ObsidianMM.Infrastructure.Archives;
using ObsidianMM.Infrastructure.Database;
using ObsidianMM.Infrastructure.Downloads;
using ObsidianMM.Infrastructure.Settings;
using ObsidianMM.Infrastructure.Storage;

namespace ObsidianMM.Desktop;

public partial class App
{
    public const string SelfCheckArgument = "--self-check";

    /// <summary>CI only: <c>--screenshots &lt;absolute directory&gt;</c> writes PNG evidence and exits.</summary>
    public const string ScreenshotsArgument = "--screenshots";

    /// <summary>
    /// <c>--measure &lt;absolute file.json&gt;</c>: startup, memory, idle CPU and theme-switch timings against a throwaway data
    /// folder (see PerformanceProbe). Used by CI and available to the owner on reference hardware.
    /// </summary>
    public const string MeasureArgument = "--measure";

    /// <summary>
    /// Used by the uninstallers: removes the per-user nxm:// handler only if it points at this copy of ObsidianMM, then
    /// exits. Touches no data folder, database or window.
    /// </summary>
    public const string UnregisterNxmArgument = "--unregister-nxm-handler";

    private ServiceProvider? _services;
    private string? _scratchRoot;
    private SingleInstance? _instance;
    private InstanceLock? _ownership;
    private readonly PendingLinks _links = new();

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // A Mod Manager Download link reaches ObsidianMM from a web page through Windows, so its text is untrusted. When
        // one is present, the maintenance switches below are ignored: a link that smuggles in extra arguments cannot start
        // them (several write files to a path given on the command line).
        var nxm = e.Args.FirstOrDefault(a => a.StartsWith("nxm://", StringComparison.OrdinalIgnoreCase));
        string[] switches = nxm is null ? e.Args : [];

        if (switches is [ArchiveWorker.Argument])
        {
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            Shutdown(ArchiveWorker.Run());
            return;
        }

        if (switches.Contains(UnregisterNxmArgument, StringComparer.OrdinalIgnoreCase))
        {
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            try
            {
                new WindowsNxmProtocolRegistration(Environment.ProcessPath ?? "ObsidianMM.exe").Unregister();
                Shutdown(0);
            }
            catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or IOException)
            {
                Shutdown(1);
            }

            return;
        }

        var selfCheck = switches.Contains(SelfCheckArgument, StringComparer.OrdinalIgnoreCase);
        var shotIndex = Array.FindIndex(switches, a => string.Equals(a, ScreenshotsArgument, StringComparison.OrdinalIgnoreCase));
        var measureIndex = Array.FindIndex(switches, a => string.Equals(a, MeasureArgument, StringComparison.OrdinalIgnoreCase));

        if (selfCheck || shotIndex >= 0 || measureIndex >= 0)
        {
            // CI checks run against a throwaway folder: real app data and real game folders are never touched.
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            _scratchRoot = Path.Combine(Path.GetTempPath(), "ObsidianMM-check-" + Guid.NewGuid().ToString("N"));
            IReadOnlyList<IGameDetector> detectors = shotIndex >= 0 ? CheckFixtures.CreateDetectors(_scratchRoot) : [];
            _services = CompositionRoot.Build(new AppEnvironment(
                StoragePaths.Create(Path.Combine(_scratchRoot, "State"), Path.Combine(_scratchRoot, "Library")),
                Path.Combine(_scratchRoot, "Settings"),
                detectors,
                new NoOpScanner("Scanning is off in CI checks."))
            {
                UseArchiveWorker = true,
                LocalAppData = Path.Combine(_scratchRoot, "LocalAppData"),
            });
            CompositionRoot.InitializeStorage(_services);

            if (measureIndex >= 0)
            {
                Shutdown(PerformanceProbe.Run(_services, measureIndex + 1 < switches.Length ? switches[measureIndex + 1] : null));
            }
            else if (selfCheck)
            {
                var result = StartupSelfCheck.Run(() =>
                {
                    using var harness = new ShellHarness(_services);
                    harness.RunSelfCheck();
                    return harness.Window;
                });
                Shutdown(result.Succeeded ? 0 : 1);
            }
            else
            {
                Shutdown(RunScreenshots(_services, shotIndex + 1 < switches.Length ? switches[shotIndex + 1] : null));
            }

            return;
        }

        // BUG-029: one ObsidianMM per data folder. A second launch (another shortcut click, or Windows starting a new
        // process for each "Mod Manager Download" click) hands its link, or a request to come to the front, to the open
        // window and exits before touching storage: start-up clean-up and recovery must never run against a live copy.
        var paths = StoragePaths.CreateDefault(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData));
        try
        {
            _ownership = InstanceLock.TryAcquire(paths.StateRoot);
        }
        catch (UnauthorizedAccessException ex)
        {
            MessageBox.Show($"ObsidianMM could not open its data folder, so it will close without changing anything.\n\n{ex.Message}",
                "ObsidianMM storage problem", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
            return;
        }

        if (_ownership is null)
        {
            SingleInstance.AllowOpenWindowToComeForward();
            var role = StartupGate.Decide(false, nxm, SingleInstance.TrySend, TimeSpan.FromSeconds(10), Thread.Sleep);
            if (role == StartupRole.AlreadyRunning)
            {
                MessageBox.Show("ObsidianMM is already open. Switch to that window. Nothing was changed.",
                    "ObsidianMM", MessageBoxButton.OK, MessageBoxImage.Information);
            }

            Shutdown(0);
            return;
        }

        // Listen from now on; links that arrive before the window exists wait in _links.
        _instance = new SingleInstance();
        _instance.Listen(_links.Receive);

        _services = CompositionRoot.Build(new AppEnvironment(
            paths,
            JsonAppearanceSettingsStore.DefaultDirectory,
            [new SteamDetector(new RegistrySteamRootLocator()), new EpicDetector(EpicDetector.DefaultManifestsDirectory)],
            new DefenderScanner())
        {
            ManageProtocol = true,
            UseArchiveWorker = true,
        });

        // Registered before storage set-up so an unexpected error there is logged too.
        var log = _services.GetRequiredService<IAppLog>();
        DispatcherUnhandledException += (_, args) => log.Error("app", "Unexpected error in the window.", args.Exception);
        AppDomain.CurrentDomain.UnhandledException += (_, args) => log.Error("app", "Unexpected error; ObsidianMM is closing.", args.ExceptionObject as Exception);

        for (var attempt = 0; ; attempt++)
        {
            try
            {
                CompositionRoot.InitializeStorage(_services);
                break;
            }
            catch (DatabaseDamagedException damaged) when (attempt == 0 && damaged.LatestBackup is not null)
            {
                // S05: never write to a damaged database; offer the latest migration backup instead.
                if (!RestoreDamagedDatabase(_services.GetRequiredService<ObsidianDatabase>(), damaged))
                {
                    Shutdown(1);
                    return;
                }
            }
            catch (Exception ex) when (ex is DatabaseDamagedException or DatabaseTooNewException or MigrationFailedException or IOException or UnauthorizedAccessException)
            {
                var where = ex is DatabaseDamagedException
                    ? $"\n\nThe database file is {_services.GetRequiredService<ObsidianDatabase>().DatabasePath}. Move it somewhere else to start with an empty one. Your game folders are not affected."
                    : string.Empty;
                MessageBox.Show(
                    $"ObsidianMM could not open its data folder, so it will close without changing anything.\n\n{ex.Message}{where}",
                    "ObsidianMM storage problem", MessageBoxButton.OK, MessageBoxImage.Error);
                Shutdown(1);
                return;
            }
            catch (DeploymentRefusedException refused)
            {
                log.Error("recovery", "Start-up recovery was refused.", refused);
                MessageBox.Show(
                    $"ObsidianMM could not finish checking an interrupted change, so it will close without changing anything.\n\n{refused.Message}",
                    "ObsidianMM", MessageBoxButton.OK, MessageBoxImage.Warning);
                Shutdown(1);
                return;
            }
        }

        log.Info("app", $"{AppInfo.FullName} {AppInfo.Version} started on {Environment.OSVersion.VersionString}.");

        var window = _services.GetRequiredService<MainWindow>();
        MainWindow = window;
        window.Show();

        var shell = _services.GetRequiredService<ShellViewModel>();
        _services.GetRequiredService<DownloadFolderWatcher>().Start();
        _ = shell.MyMods.Installed.MaybeCheckAutomaticallyAsync(); // Only if the user turned automatic update checks on.

        _links.Ready(message => Dispatcher.InvokeAsync(() => Deliver(window, shell, message)));
        if (nxm is not null)
        {
            OpenNxm(shell, nxm);
        }
    }

    /// <summary>Asks whether to replace a damaged database with its latest migration backup, and does it. True if replaced.</summary>
    private static bool RestoreDamagedDatabase(ObsidianDatabase database, DatabaseDamagedException damaged)
    {
        var backup = damaged.LatestBackup!;
        var made = File.GetLastWriteTime(backup).ToString("f", System.Globalization.CultureInfo.CurrentCulture);
        var answer = MessageBox.Show(
            $"{damaged.Message}\n\nRestore the database backup made on {made}?\n\n"
            + "- The damaged file is kept next to it, unchanged.\n"
            + "- Changes made in ObsidianMM after that date are not in the backup. Nothing in your game folders is changed; "
            + "mod files installed after that date will show as files ObsidianMM does not manage.\n\n"
            + "Choose No to close ObsidianMM without changing anything.",
            "ObsidianMM database is damaged", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No);
        if (answer != MessageBoxResult.Yes)
        {
            return false;
        }

        try
        {
            var kept = database.RestoreFromBackup(backup);
            MessageBox.Show($"The backup was restored. The damaged file was kept as:\n{kept}", "ObsidianMM", MessageBoxButton.OK, MessageBoxImage.Information);
            return true;
        }
        catch (Exception ex) when (ex is DatabaseDamagedException or ArgumentException or IOException or UnauthorizedAccessException)
        {
            MessageBox.Show($"The backup could not be restored, so ObsidianMM will close without changing anything.\n\n{ex.Message}",
                "ObsidianMM storage problem", MessageBoxButton.OK, MessageBoxImage.Error);
            return false;
        }
    }

    /// <summary>A message from a second launch: come to the front, and open its link if it brought one.</summary>
    private static void Deliver(Window window, ShellViewModel shell, string message)
    {
        if (window.WindowState == WindowState.Minimized)
        {
            window.WindowState = WindowState.Normal;
        }

        window.Show();
        window.Activate();
        if (message != StartupGate.ActivateMessage)
        {
            OpenNxm(shell, message);
        }
    }

    private static void OpenNxm(ShellViewModel shell, string link)
    {
        if (shell.Nexus is null)
        {
            return;
        }

        shell.NavigateTo(PageKey.NexusMods);
        shell.Nexus.ReceiveExternalLink(link);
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
        _instance?.Dispose();
        _services?.Dispose();
        _ownership?.Dispose();
        if (_scratchRoot is not null)
        {
            CheckFixtures.TryDelete(_scratchRoot);
        }

        base.OnExit(e);
    }
}
