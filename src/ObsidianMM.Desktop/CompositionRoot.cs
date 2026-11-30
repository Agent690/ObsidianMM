using Microsoft.Extensions.DependencyInjection;
using ObsidianMM.Core.Appearance;
using ObsidianMM.Core.Archives;
using ObsidianMM.Core.Games;
using ObsidianMM.Core.Storage;
using ObsidianMM.Core.Tasks;
using ObsidianMM.Desktop.Themes;
using ObsidianMM.Desktop.ViewModels;
using ObsidianMM.Games;
using ObsidianMM.Infrastructure.Archives;
using ObsidianMM.Infrastructure.Database;
using ObsidianMM.Infrastructure.Games;
using ObsidianMM.Infrastructure.Settings;
using ObsidianMM.Infrastructure.Storage;

namespace ObsidianMM.Desktop;

/// <summary>How the app is composed for this run.</summary>
/// <param name="Paths">State and library folders.</param>
/// <param name="SettingsDirectory">Folder for appearance.json.</param>
/// <param name="Detectors">Game detectors. Empty for CI checks so nothing on the runner is scanned.</param>
/// <param name="Scanner">Malware scanner for staged archives. A no-op scanner for CI checks.</param>
internal sealed record AppEnvironment(StoragePaths Paths, string SettingsDirectory, IReadOnlyList<IGameDetector> Detectors, IMalwareScanner Scanner);

/// <summary>
/// The single place where services are wired together.
/// </summary>
internal static class CompositionRoot
{
    public static ServiceProvider Build(AppEnvironment environment)
    {
        ArgumentNullException.ThrowIfNull(environment);
        var services = new ServiceCollection();

        services.AddSingleton(environment.Paths);
        services.AddSingleton<IAppearanceSettingsStore>(_ => new JsonAppearanceSettingsStore(environment.SettingsDirectory));
        services.AddSingleton<IThemeApplier, ThemeService>();

        services.AddSingleton(_ => new ObsidianDatabase(environment.Paths.DatabasePath, environment.Paths.DatabaseBackupsDirectory));
        services.AddSingleton<IContentLibrary>(sp => new FileContentLibrary(sp.GetRequiredService<StoragePaths>()));
        services.AddSingleton<ITaskQueue>(sp => new SqliteTaskQueue(sp.GetRequiredService<ObsidianDatabase>()));
        services.AddSingleton<IGameRepository>(sp => new SqliteGameRepository(sp.GetRequiredService<ObsidianDatabase>()));
        services.AddSingleton(_ => new GameScanner(environment.Detectors));
        services.AddSingleton<IFolderPicker, WpfFolderPicker>();
        services.AddSingleton<IFilePicker, WpfFilePicker>();
        services.AddSingleton(environment.Scanner);
        services.AddSingleton<IArchiveStager>(sp => new ArchiveStager(sp.GetRequiredService<StoragePaths>(), sp.GetRequiredService<IMalwareScanner>()));

        services.AddSingleton<TaskCenterViewModel>();
        services.AddSingleton<AppearanceViewModel>();
        services.AddSingleton(sp => new GamesViewModel(
            sp.GetRequiredService<IGameRepository>(),
            sp.GetRequiredService<GameScanner>(),
            sp.GetRequiredService<IFolderPicker>()));
        services.AddSingleton<MyModsViewModel>();
        services.AddSingleton<ShellViewModel>();
        services.AddTransient<MainWindow>();

        return services.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateOnBuild = true,
            ValidateScopes = true,
        });
    }

    /// <summary>Runs migrations, cleanup and task reconciliation before any view model touches storage.</summary>
    public static StorageStartupReport InitializeStorage(IServiceProvider services)
    {
        var report = StorageBootstrapper.Initialize(
            services.GetRequiredService<StoragePaths>(),
            services.GetRequiredService<ObsidianDatabase>(),
            services.GetRequiredService<IContentLibrary>(),
            services.GetRequiredService<ITaskQueue>());

        // Staging folders left by a crash are only ever temporary copies; remove the ones this app created.
        services.GetRequiredService<IArchiveStager>().ReconcileAbandoned();
        return report;
    }
}
