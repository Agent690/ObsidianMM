using System.IO;
using System.Windows;
using Microsoft.Extensions.DependencyInjection;
using ObsidianMM.Application;
using ObsidianMM.Core.Games;
using ObsidianMM.Core.Storage;
using ObsidianMM.Games.Epic;
using ObsidianMM.Games.Steam;
using ObsidianMM.Infrastructure.Database;
using ObsidianMM.Infrastructure.Settings;

namespace ObsidianMM.Desktop;

public partial class App
{
    public const string SelfCheckArgument = "--self-check";

    /// <summary>CI only: <c>--screenshots &lt;absolute directory&gt;</c> writes PNG evidence and exits.</summary>
    public const string ScreenshotsArgument = "--screenshots";

    private ServiceProvider? _services;
    private string? _scratchRoot;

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
                detectors));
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

        _services = CompositionRoot.Build(new AppEnvironment(
            StoragePaths.CreateDefault(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)),
            JsonAppearanceSettingsStore.DefaultDirectory,
            [new SteamDetector(new RegistrySteamRootLocator()), new EpicDetector(EpicDetector.DefaultManifestsDirectory)]));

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
        if (_scratchRoot is not null)
        {
            CheckFixtures.TryDelete(_scratchRoot);
        }

        base.OnExit(e);
    }
}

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
