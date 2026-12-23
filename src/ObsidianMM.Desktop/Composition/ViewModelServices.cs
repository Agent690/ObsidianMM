using Microsoft.Extensions.DependencyInjection;
using ObsidianMM.Core.Deployment;
using ObsidianMM.Core.Diagnostics;
using ObsidianMM.Core.Downloads;
using ObsidianMM.Core.Games;
using ObsidianMM.Core.Installation;
using ObsidianMM.Core.Profiles;
using ObsidianMM.Deployment;
using ObsidianMM.Desktop;
using ObsidianMM.Desktop.Platform;
using ObsidianMM.Desktop.ViewModels;
using ObsidianMM.Games;
using ObsidianMM.Providers.GitHub;
using ObsidianMM.Providers.Nexus;

namespace ObsidianMM.Desktop.Composition;

/// <summary>Page view models, the shell and the main window.</summary>
internal static class ViewModelServices
{
    public static IServiceCollection AddViewModels(this IServiceCollection services, AppEnvironment environment)
    {
        services.AddSingleton(sp => new DownloadsViewModel(
            sp.GetRequiredService<IDownloadQueue>(),
            sp.GetRequiredService<IWatchedFolderStore>(),
            sp.GetRequiredService<IDownloadFolderScanner>(),
            sp.GetRequiredService<IFolderPicker>(),
            action => System.Windows.Application.Current?.Dispatcher.BeginInvoke(action)));
        services.AddSingleton(sp => new NexusViewModel(
            sp.GetRequiredService<INexus>(),
            sp.GetRequiredService<IDownloadQueue>(),
            environment.ManageProtocol ? new WindowsNxmProtocolRegistration(Environment.ProcessPath ?? "ObsidianMM.exe") : null,
            sp.GetRequiredService<IUrlOpener>()));
        services.AddSingleton<TaskCenterViewModel>();
        services.AddSingleton<AppearanceViewModel>();
        services.AddSingleton(sp => new GamesViewModel(
            sp.GetRequiredService<IGameRepository>(),
            sp.GetRequiredService<GameScanner>(),
            sp.GetRequiredService<IFolderPicker>(),
            activeStore: sp.GetRequiredService<IActiveGameStore>(),
            shell: sp.GetRequiredService<IShellActions>()));
        services.AddSingleton<IActiveGame>(sp => sp.GetRequiredService<GamesViewModel>());
        services.AddSingleton<MyModsViewModel>();
        services.AddSingleton(sp => new BackupsViewModel(
            sp.GetRequiredService<IActiveGame>(), sp.GetRequiredService<ISaveBackups>(), sp.GetRequiredService<MyModsViewModel>().Context));
        services.AddSingleton(sp =>
        {
            var diagnostics = new DiagnosticsViewModel(
                sp.GetRequiredService<IActiveGame>(),
                sp.GetRequiredService<MyModsViewModel>(),
                sp.GetRequiredService<IModDoctor>(),
                sp.GetRequiredService<IGameRunningProbe>(),
                sp.GetRequiredService<IShellActions>(),
                sp.GetRequiredService<IStorageManager>(),
                sp.GetRequiredService<IAppLog>(),
                sp.GetRequiredService<ISaveFilePicker>(),
                GameProfiles.Find,
                sp.GetRequiredService<ISaveBackups>(),
                sp.GetRequiredService<StartupStatus>().DiagnosticsText,
                id => sp.GetRequiredService<DeploymentCoordinator>().Recover(id),
                sp.GetRequiredService<IGameBuildReader>());
            diagnostics.LaunchBackupCreated += (_, _) => sp.GetRequiredService<BackupsViewModel>().Refresh();
            return diagnostics;
        });
        services.AddSingleton(sp => new ProfilesViewModel(
            sp.GetRequiredService<IActiveGame>(),
            sp.GetRequiredService<IProfileStore>(),
            sp.GetRequiredService<IModRelationStore>(),
            sp.GetRequiredService<IProfileTransfer>(),
            sp.GetRequiredService<IModLifecycle>(),
            sp.GetRequiredService<IModRepository>(),
            sp.GetRequiredService<MyModsViewModel>(),
            sp.GetRequiredService<IFilePicker>(),
            sp.GetRequiredService<ISaveFilePicker>()));
        services.AddSingleton(sp => new FrameworksViewModel(
            sp.GetRequiredService<IActiveGame>(),
            sp.GetRequiredService<IModRepository>(),
            sp.GetRequiredService<MyModsViewModel>(),
            GameProfiles.Find,
            sp.GetRequiredService<IUrlOpener>(),
            sp.GetRequiredService<IFrameworkReleases>()));
        services.AddSingleton(sp =>
        {
            var shell = ActivatorUtilities.CreateInstance<ShellViewModel>(sp);
            var status = sp.GetRequiredService<StartupStatus>();
            shell.DiagnosticsText = status.DiagnosticsText;
            shell.DiagnosticsNeedAttention = status.NeedsAttention;
            return shell;
        });
        services.AddTransient<MainWindow>();
        return services;
    }
}
