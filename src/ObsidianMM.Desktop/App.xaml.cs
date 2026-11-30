using System.IO;
using System.Windows;
using Microsoft.Extensions.DependencyInjection;
using ObsidianMM.Application;
using ObsidianMM.Core.Games;
using ObsidianMM.Core.Storage;
using ObsidianMM.Desktop.Navigation;
using ObsidianMM.Desktop.Nexus;
using ObsidianMM.Desktop.ViewModels;
using ObsidianMM.Games.Epic;
using ObsidianMM.Games.Steam;
using ObsidianMM.Infrastructure.Archives;
using ObsidianMM.Infrastructure.Database;
using ObsidianMM.Infrastructure.Downloads;
using ObsidianMM.Infrastructure.Settings;

namespace ObsidianMM.Desktop;

public partial class App
{
    public const string SelfCheckArgument = "--self-check";

    /// <summary>CI only: <c>--screenshots &lt;absolute directory&gt;</c> writes PNG evidence and exits.</summary>
    public const string ScreenshotsArgument = "--screenshots";

    private ServiceProvider? _services;
    private string? _scratchRoot;
    private SingleInstance? _instance;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        var selfCheck = e.Args.Contains(SelfCheckArgument, StringComparer.OrdinalIgnoreCase);
        var shotIndex = Array.FindIndex(e.Args, a => string.Equals(a, ScreenshotsArgument, StringComparison.OrdinalIgnoreCase));

        if (selfCheck || shotIndex >= 0)
        {
            // CI checks run against a throwaway folder: real app data and real game folders are never touched.
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            _scratchRoot = Path.Combine(Path.GetTempPath(), "ObsidianMM-check-" + Guid.NewGuid().ToString("N"));
            IReadOnlyList<IGameDetector> detectors = shotIndex >= 0 ? CheckFixtures.CreateDetectors(_scratchRoot) : [];
            _services = CompositionRoot.Build(new AppEnvironment(
                StoragePaths.Create(Path.Combine(_scratchRoot, "State"), Path.Combine(_scratchRoot, "Library")),
                Path.Combine(_scratchRoot, "Settings"),
                detectors,
                new NoOpScanner("Scanning is off in CI checks.")));
            CompositionRoot.InitializeStorage(_services);

            if (selfCheck)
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
                Shutdown(RunScreenshots(_services, shotIndex + 1 < e.Args.Length ? e.Args[shotIndex + 1] : null));
            }

            return;
        }

        // Windows starts a new process for each "Mod Manager Download" click; hand the link to the open window instead.
        var nxm = e.Args.FirstOrDefault(a => a.StartsWith("nxm://", StringComparison.OrdinalIgnoreCase));
        if (nxm is not null && SingleInstance.TrySend(nxm))
        {
            Shutdown(0);
            return;
        }

        _services = CompositionRoot.Build(new AppEnvironment(
            StoragePaths.CreateDefault(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)),
            JsonAppearanceSettingsStore.DefaultDirectory,
            [new SteamDetector(new RegistrySteamRootLocator()), new EpicDetector(EpicDetector.DefaultManifestsDirectory)],
            new DefenderScanner())
        {
            ManageProtocol = true,
        });

        try
        {
            CompositionRoot.InitializeStorage(_services);
        }
        catch (Exception ex) when (ex is DatabaseTooNewException or MigrationFailedException or IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(
                $"ObsidianMM could not open its data folder, so it will close without changing anything.\n\n{ex.Message}",
                "ObsidianMM storage problem", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
            return;
        }

        var window = _services.GetRequiredService<MainWindow>();
        MainWindow = window;
        window.Show();

        var shell = _services.GetRequiredService<ShellViewModel>();
        _services.GetRequiredService<DownloadFolderWatcher>().Start();
        _ = shell.MyMods.MaybeCheckAutomaticallyAsync(); // Only if the user turned automatic update checks on.

        _instance = new SingleInstance();
        _instance.Listen(link => Dispatcher.InvokeAsync(() => OpenNxm(shell, link)));
        if (nxm is not null)
        {
            OpenNxm(shell, nxm);
        }
    }

    private static void OpenNxm(ShellViewModel shell, string link)
    {
        if (shell.Nexus is null)
        {
            return;
        }

        shell.NavigateTo(PageKey.NexusMods);
        _ = shell.Nexus.HandleLinkAsync(link);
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
        if (_scratchRoot is not null)
        {
            CheckFixtures.TryDelete(_scratchRoot);
        }

        base.OnExit(e);
    }
}

internal sealed record ArchiveFixtures(string ScriptMod, string Traversal, string PakMod, string Options, string Ue4ss);

/// <summary>Synthetic, clearly fake game folders used only by the CI screenshot run.</summary>
internal static class CheckFixtures
{
    public static IReadOnlyList<IGameDetector> CreateDetectors(string scratchRoot)
    {
        var steam = Path.Combine(scratchRoot, "FixtureSteam");
        var apps = Path.Combine(steam, "steamapps");
        var game = Path.Combine(apps, "common", "BlackMythWukong");
        Directory.CreateDirectory(Path.Combine(game, "b1", "Binaries", "Win64"));
        Directory.CreateDirectory(Path.Combine(game, "b1", "Content", "Paks"));
        File.WriteAllText(Path.Combine(game, "b1", "Binaries", "Win64", "b1-Win64-Shipping.exe"), "fixture, not a real game");
        Directory.CreateDirectory(Path.Combine(game, "b1", "Content", "Paks", "~mods"));
        File.WriteAllText(Path.Combine(game, "b1", "Content", "Paks", "~mods", "ExampleMod_P.pak"), "placed by hand earlier");

        var escaped = steam.Replace("\\", "\\\\", StringComparison.Ordinal);
        File.WriteAllText(Path.Combine(apps, "libraryfolders.vdf"), $$"""
            "libraryfolders"
            {
                "0" { "path" "{{escaped}}" }
            }
            """);
        File.WriteAllText(Path.Combine(apps, "appmanifest_2358720.acf"), """
            "AppState"
            {
                "appid" "2358720"
                "installdir" "BlackMythWukong"
                "buildid" "fixture"
            }
            """);

        return [new SteamDetector(new FixedSteamRootLocator(steam))];
    }

    /// <summary>Synthetic archives for checks and screenshots. None contain real mod content.</summary>
    public static ArchiveFixtures CreateArchives(string scratchRoot)
    {
        var dir = Path.Combine(scratchRoot, "FixtureArchives");
        Directory.CreateDirectory(dir);

        var script = Zip(dir, "ScriptMod-fixture.zip",
            ("ExampleMod/b1/Content/Paks/~mods/ExampleMod_P.pak", new string('p', 20_000)),
            ("ExampleMod/Readme.txt", "Synthetic fixture archive used by ObsidianMM CI."),
            ("ExampleMod/ue4ss/Mods/Example/main.lua", "-- fixture"),
            ("ExampleMod/Setup.exe", "not a real program"));

        var traversal = Zip(dir, "Traversal-fixture.zip",
            ("Mod/ok.pak", "x"),
            ("../../Windows/evil.dll", "x"));

        var pak = Zip(dir, "PakMod-fixture.zip",
            ("PakMod/b1/Content/Paks/~mods/ExampleMod_P.pak", new string('q', 30_000)),
            ("PakMod/b1/Content/Paks/~mods/ExampleMod_P.utoc", "toc"),
            ("PakMod/b1/Content/Paks/~mods/ExampleMod_P.ucas", "cas"),
            ("PakMod/Readme.txt", "Synthetic fixture."),
            ("PakMod/preview.png", "not really a png"));

        var options = Zip(dir, "Options-fixture.zip",
            ("Option A - Dark/Cloak_P.pak", "dark"),
            ("Option B - Light/Cloak_P.pak", "light"));

        // A synthetic framework in the current UE4SS layout (text stand-ins, not the real framework).
        var ue4ss = Zip(dir, "UE4SS-fixture.zip",
            ("dwmapi.dll", "fixture proxy, not a real DLL"),
            ("ue4ss/UE4SS.dll", "fixture framework, not a real DLL"),
            ("ue4ss/UE4SS-settings.ini", "[General]"),
            ("ue4ss/Mods/mods.txt", "Keybinds : 1"));

        return new ArchiveFixtures(script, traversal, pak, options, ue4ss);
    }

    private static string Zip(string dir, string name, params (string Entry, string Content)[] entries)
    {
        var path = Path.Combine(dir, name);
        using var zip = System.IO.Compression.ZipFile.Open(path, System.IO.Compression.ZipArchiveMode.Create);
        foreach (var (entry, content) in entries)
        {
            Add(zip, entry, content);
        }

        return path;
    }

    private static void Add(System.IO.Compression.ZipArchive zip, string name, string content)
    {
        var entry = zip.CreateEntry(name);
        using var writer = new StreamWriter(entry.Open());
        writer.Write(content);
    }

    public static void TryDelete(string root)
    {
        try
        {
            if (!Directory.Exists(root))
            {
                return;
            }

            foreach (var file in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories))
            {
                File.SetAttributes(file, FileAttributes.Normal);
            }

            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            Directory.Delete(root, recursive: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Best effort: a leftover temp folder is harmless.
        }
    }
}
